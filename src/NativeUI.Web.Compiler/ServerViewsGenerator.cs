using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using NativeUI.Css.Compiler;

namespace NativeUI.Web.Compiler;

/// <summary>
/// Generates server-only view classes, minimal bound models, enums, and <c>ViewWriter</c> into
/// <c>NativeUIViewsDirectory</c> when <c>CompileViews</c> runs.
/// </summary>
[Generator]
public sealed class ServerViewsGenerator : IIncrementalGenerator
{
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<GeneratorConfig> config = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) =>
            {
                provider.GlobalOptions.TryGetValue("build_property.NativeUIViewsDirectory", out string? dir);
                provider.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out string? projectDir);
                provider.GlobalOptions.TryGetValue("build_property.IntermediateOutputPath", out string? intermediateDir);
                provider.GlobalOptions.TryGetValue("build_property.AssemblyName", out string? assemblyName);
                string? cssDir = !string.IsNullOrWhiteSpace(projectDir) && !string.IsNullOrWhiteSpace(intermediateDir)
                    ? Path.GetFullPath(Path.Combine(projectDir, intermediateDir, "css"))
                    : null;
                return new GeneratorConfig(
                    string.IsNullOrWhiteSpace(dir) ? null : dir,
                    cssDir,
                    string.IsNullOrWhiteSpace(projectDir) ? null : projectDir,
                    string.IsNullOrWhiteSpace(assemblyName) ? null : assemblyName);
            });

        IncrementalValueProvider<ImmutableArray<IAdditionalInput>> inputFiles = context.AdditionalTextsProvider
            .Where(static file =>
                file.Path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ||
                file.Path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (pair, _) =>
            {
                if (pair.Left.Path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                {
                    pair.Right.GetOptions(pair.Left).TryGetValue("build_metadata.AdditionalFiles.NativeUIResource", out string? uri);
                    return (IAdditionalInput)new SvgInput(pair.Left, string.IsNullOrWhiteSpace(uri) ? null : uri);
                }

                return new XamlInput(pair.Left);
            })
            .Collect();

        var combined = config.Combine(inputFiles).Combine(context.CompilationProvider);

        context.RegisterSourceOutput(combined, static (spc, data) =>
        {
            GeneratorConfig cfg = data.Left.Left;
            if (string.IsNullOrWhiteSpace(cfg.OutputDir))
            {
                return;
            }

            GenerateViews(spc, cfg.OutputDir!, cfg.CssDir, cfg.ProjectDir, cfg.AssemblyName, data.Left.Right, data.Right);
        });
    }

    private static void GenerateViews(
        SourceProductionContext spc,
        string outputDir,
        string? cssDir,
        string? projectDir,
        string? projectAssemblyName,
        ImmutableArray<IAdditionalInput> files,
        Compilation compilation)
    {
        // The views compilation writes a temporary assembly, so the view scope uses the project's assembly name, as the
        // CSS compiler does.
        string assemblyName = projectAssemblyName ?? compilation.AssemblyName ?? string.Empty;
        Directory.CreateDirectory(outputDir);
        foreach (string existing in Directory.GetFiles(outputDir, "*.g.cs"))
        {
            File.Delete(existing);
        }

        MarkupCatalog markup = ServerViewMetadata.BuildMarkupCatalog(compilation);
        Dictionary<string, ModelSpec> models = new(StringComparer.Ordinal);
        Dictionary<string, EnumSpec> enums = new(StringComparer.Ordinal);
        Dictionary<string, string> generatedCssClasses = new(StringComparer.Ordinal);
        Dictionary<string, string> svgResources = new(StringComparer.OrdinalIgnoreCase);
        foreach (SvgInput svgInput in files.OfType<SvgInput>())
        {
            if (string.IsNullOrWhiteSpace(svgInput.ResourceUri))
            {
                continue;
            }

            string? svgText = svgInput.File.GetText()?.ToString();
            if (!string.IsNullOrWhiteSpace(svgText))
            {
                svgResources[svgInput.ResourceUri!] = svgText!;
            }
        }

        bool hasServerAssembly = compilation.GetTypeByMetadataName("NativeUI.Controls.Web.Server.IPage") is not null;
        List<ServerViewEmitter.RoutedViewSpec> routedViews = [];

        foreach (XamlInput xamlInput in files.OfType<XamlInput>())
        {
            string? text = xamlInput.File.GetText()?.ToString();
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            XDocument doc;
            try
            {
                doc = XDocument.Parse(text, LoadOptions.None);
            }
            catch
            {
                continue;
            }

            XElement? root = doc.Root;
            string? xClass = root?.Attribute(XamlNs + "Class")?.Value;
            if (root is null || string.IsNullOrWhiteSpace(xClass))
            {
                continue;
            }

            string? xDataType = root.Attribute(XamlNs + "DataType")?.Value;
            INamedTypeSymbol? dataTypeSymbol = !string.IsNullOrWhiteSpace(xDataType)
                ? compilation.GetTypeByMetadataName(xDataType!)
                : null;
            INamedTypeSymbol? classSymbol = compilation.GetTypeByMetadataName(xClass!);
            string? routeTemplate = ServerViewMetadata.ExtractRouteTemplate(classSymbol);

            ViewBuildContext buildContext = new()
            {
                Context = spc,
                Compilation = compilation,
                ViewClassName = xClass!,
                IsRouted = routeTemplate is not null,
                Markup = markup,
                Models = models,
                Enums = enums,
                GeneratedCssClasses = generatedCssClasses,
                SvgResources = svgResources,
                ProjectDir = projectDir,
                ViewScope = File.Exists(xamlInput.File.Path + ".css") ? ViewScope.Create(assemblyName, xClass!) : null
            };
            string code = ServerViewEmitter.EmitViewClass(xClass!, routeTemplate, hasServerAssembly, root, dataTypeSymbol, buildContext);
            File.WriteAllText(Path.Combine(outputDir, xClass!.Replace('.', '_') + ".View.g.cs"), code, Encoding.UTF8);
            if (routeTemplate is not null)
            {
                routedViews.Add(new ServerViewEmitter.RoutedViewSpec(xClass!, routeTemplate));
            }
        }

        if (hasServerAssembly)
        {
            ServerViewEmitter.WritePageRegistryInitializer(outputDir, routedViews);
        }

        ServerViewEmitter.EmitModelsAndEnums(outputDir, models.Values, enums.Values);

        List<string> cssChunks = CollectAssemblyCss(compilation, cssDir);
        foreach (KeyValuePair<string, string> entry in generatedCssClasses)
        {
            cssChunks.Add($".{entry.Key} {{ {entry.Value} }}");
        }

        File.WriteAllText(Path.Combine(outputDir, "nativeui.css"), string.Join(Environment.NewLine, cssChunks), Encoding.UTF8);
    }

    private static List<string> CollectAssemblyCss(Compilation compilation, string? cssDir)
    {
        List<string> result = [];
        CollectFromAssembly(compilation.Assembly, result);
        foreach (IAssemblySymbol asm in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            CollectFromAssembly(asm, result);
        }

        if (!string.IsNullOrWhiteSpace(cssDir) && Directory.Exists(cssDir))
        {
            foreach (string file in Directory.GetFiles(cssDir, "*.xaml.g.css"))
            {
                result.Add(File.ReadAllText(file, Encoding.UTF8));
            }
        }

        return result;
    }

    private static void CollectFromAssembly(IAssemblySymbol asm, List<string> result)
    {
        foreach (AttributeData attr in asm.GetAttributes())
        {
            if (attr.AttributeClass?.Name == "CssStyleSheetAttribute" &&
                attr.ConstructorArguments.Length >= 2 &&
                attr.ConstructorArguments[1].Value is string filePath &&
                !string.IsNullOrWhiteSpace(filePath) &&
                File.Exists(filePath))
            {
                result.Add(File.ReadAllText(filePath, Encoding.UTF8));
            }
        }
    }

    private sealed record GeneratorConfig(string? OutputDir, string? CssDir, string? ProjectDir, string? AssemblyName);

    private interface IAdditionalInput
    {
        AdditionalText File { get; }
    }

    private sealed record XamlInput(AdditionalText File) : IAdditionalInput;
    private sealed record SvgInput(AdditionalText File, string? ResourceUri) : IAdditionalInput;
}
