using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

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
        IncrementalValueProvider<string?> viewsDir = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) =>
                provider.GlobalOptions.TryGetValue("build_property.NativeUIViewsDirectory", out string? dir) &&
                !string.IsNullOrWhiteSpace(dir)
                    ? dir
                    : null);

        IncrementalValueProvider<ImmutableArray<AdditionalText>> xamlFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Collect();

        var combined = viewsDir.Combine(xamlFiles).Combine(context.CompilationProvider);

        context.RegisterSourceOutput(combined, static (spc, data) =>
        {
            string? outputDir = data.Left.Left;
            if (string.IsNullOrWhiteSpace(outputDir))
            {
                return;
            }

            GenerateViews(spc, outputDir!, data.Left.Right, data.Right);
        });
    }

    private static void GenerateViews(SourceProductionContext spc, string outputDir, ImmutableArray<AdditionalText> files, Compilation compilation)
    {
        Directory.CreateDirectory(outputDir);
        foreach (string existing in Directory.GetFiles(outputDir, "*.g.cs"))
        {
            File.Delete(existing);
        }

        MarkupCatalog markup = ServerViewMetadata.BuildMarkupCatalog(compilation);
        Dictionary<string, ModelSpec> models = new(StringComparer.Ordinal);
        Dictionary<string, EnumSpec> enums = new(StringComparer.Ordinal);
        bool hasServerAssembly = compilation.GetTypeByMetadataName("NativeUI.Controls.Web.Server.IPage") is not null;

        ServerViewEmitter.WriteBaseViewAndWriter(outputDir, hasServerAssembly);

        foreach (AdditionalText file in files)
        {
            string? text = file.GetText()?.ToString();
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

            ViewBuildContext buildContext = new(spc, compilation, xClass!, routeTemplate is not null, markup, models, enums);
            string code = ServerViewEmitter.EmitViewClass(xClass!, routeTemplate, hasServerAssembly, root, dataTypeSymbol, buildContext);
            File.WriteAllText(Path.Combine(outputDir, xClass!.Replace('.', '_') + ".View.g.cs"), code, Encoding.UTF8);
        }

        ServerViewEmitter.EmitModelsAndEnums(outputDir, models.Values, enums.Values);

        List<string> cssChunks = CollectAssemblyCss(compilation);
        File.WriteAllText(Path.Combine(outputDir, "nativeui.css"), string.Join(Environment.NewLine, cssChunks), Encoding.UTF8);
    }

    private static List<string> CollectAssemblyCss(Compilation compilation)
    {
        List<string> result = [];
        CollectFromAssembly(compilation.Assembly, result);
        foreach (IAssemblySymbol asm in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            CollectFromAssembly(asm, result);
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
}
