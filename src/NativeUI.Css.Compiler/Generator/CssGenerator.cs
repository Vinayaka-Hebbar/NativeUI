using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace NativeUI.Css.Compiler;

/// <summary>
/// Incremental Roslyn source generator that orchestrates <see cref="CssParser"/>, <see cref="CssValidator"/>,
/// and <see cref="CssEmitter"/> for <c>.xaml.css</c> files paired with a <c>.xaml</c> view in <c>AdditionalFiles</c>.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class CssGenerator : IIncrementalGenerator
{
    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<ImmutableHashSet<string>> xamlPathsProvider = context
            .AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, _) => NormalizePath(file.Path))
            .Collect()
            .Select(static (paths, _) => paths.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase));

        IncrementalValuesProvider<CssInput> cssInputs = context
            .AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".xaml.css", StringComparison.OrdinalIgnoreCase))
            .Combine(xamlPathsProvider)
            .Where(static pair =>
            {
                // Only process .xaml.css files that have a paired .xaml file in the project.
                string pairedXamlPath = NormalizePath(pair.Left.Path[..^4]);
                return pair.Right.Contains(pairedXamlPath);
            })
            .Select(static (pair, _) => pair.Left)
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Combine(context.CompilationProvider)
            .Select(static (tuple, cancellationToken) =>
            {
                AdditionalText file = tuple.Left.Left;
                AnalyzerConfigOptions options = tuple.Left.Right.GetOptions(file);
                Compilation compilation = tuple.Right;

                string fallbackNs = tuple.Left.Right.GlobalOptions.TryGetValue("build_property.RootNamespace", out string? rootNs) &&
                                    !string.IsNullOrWhiteSpace(rootNs)
                    ? rootNs
                    : (!string.IsNullOrWhiteSpace(compilation.AssemblyName) ? compilation.AssemblyName! : "NativeUI");

                string viewClassName = DeriveViewClassName(file.Path);
                (string? detectedNs, Accessibility viewAccess) = InspectViewDeclaration(compilation, viewClassName);

                string targetNs = options.TryGetValue("build_metadata.AdditionalFiles.TargetNamespace", out string? itemNs) &&
                                  !string.IsNullOrWhiteSpace(itemNs)
                    ? itemNs
                    : (detectedNs ?? fallbackNs);

                tuple.Left.Right.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out string? projectDir);
                tuple.Left.Right.GlobalOptions.TryGetValue("build_property.IntermediateOutputPath", out string? intermediateDir);
                string? cssOutDir = !string.IsNullOrWhiteSpace(projectDir) && !string.IsNullOrWhiteSpace(intermediateDir)
                    ? Path.GetFullPath(Path.Combine(projectDir, intermediateDir, "css"))
                    : null;

                // The views compilation of a server build writes a temporary assembly and supplies the project's
                // assembly name, so both compilations produce the same view scope.
                string assemblyName = tuple.Left.Right.GlobalOptions.TryGetValue("build_property.AssemblyName", out string? projectAssemblyName) &&
                                      !string.IsNullOrWhiteSpace(projectAssemblyName)
                    ? projectAssemblyName
                    : compilation.AssemblyName ?? string.Empty;
                string viewTypeName = $"{detectedNs ?? fallbackNs}.{viewClassName}";
                string viewScope = ViewScope.Create(assemblyName, viewTypeName);

                SourceText? sourceText = file.GetText(cancellationToken);
                return new CssInput
                {
                    FilePath = file.Path,
                    Content = sourceText?.ToString() ?? string.Empty,
                    TargetNamespace = targetNs,
                    ViewAccessibility = viewAccess,
                    CssOutDir = cssOutDir,
                    ViewScope = viewScope
                };
            });

        context.RegisterSourceOutput(cssInputs, static (productionContext, item) =>
        {
            CssStylesheetNode ast = CssParser.Parse(item.FilePath, item.Content);
            ValidatedCssStylesheet validated = CssValidator.Validate(ast);

            foreach (Diagnostic diagnostic in validated.Diagnostics)
            {
                productionContext.ReportDiagnostic(diagnostic);
            }

            if (validated.Diagnostics.Any(static d => d.Severity == DiagnosticSeverity.Error))
            {
                return;
            }

            string browserCss = BrowserCssEmitter.Emit(ast, item.ViewScope);
            string? generatedCssPath = null;
            if (!string.IsNullOrWhiteSpace(item.CssOutDir) && !string.IsNullOrWhiteSpace(browserCss))
            {
                Directory.CreateDirectory(item.CssOutDir);
                generatedCssPath = Path.Combine(item.CssOutDir, $"{validated.Id}.{item.ViewScope}.xaml.g.css");
                File.WriteAllText(generatedCssPath, browserCss, Encoding.UTF8);
            }

            string generatedCSharp = CssEmitter.Emit(validated, browserCss, item.TargetNamespace, item.ViewAccessibility, generatedCssPath, item.ViewScope);
            productionContext.AddSource(
                $"{validated.Id}.{item.ViewScope}.Css.g.cs",
                SourceText.From(generatedCSharp, Encoding.UTF8));
        });
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }

    private static string DeriveViewClassName(string filePath)
    {
        string name = Path.GetFileName(filePath);
        if (name.EndsWith(".xaml.css", StringComparison.OrdinalIgnoreCase))
        {
            return name[..^9];
        }

        return Path.GetFileNameWithoutExtension(name);
    }

    private static (string? Namespace, Accessibility Accessibility) InspectViewDeclaration(
        Compilation compilation,
        string viewClassName)
    {
        foreach (SyntaxTree tree in compilation.SyntaxTrees)
        {
            SyntaxNode root = tree.GetRoot();
            foreach (ClassDeclarationSyntax classDecl in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (!string.Equals(classDecl.Identifier.Text, viewClassName, StringComparison.Ordinal))
                {
                    continue;
                }

                Accessibility access = classDecl.Modifiers.Any(static m => m.IsKind(SyntaxKind.InternalKeyword))
                    ? Accessibility.Internal
                    : Accessibility.Public;

                BaseNamespaceDeclarationSyntax? nsSyntax = classDecl.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();
                string? ns = nsSyntax?.Name.ToString();
                return (ns, access);
            }
        }

        return (null, Accessibility.Public);
    }

    /// <summary>
    /// A view stylesheet and the values its generated output depends on. Value equality lets the incremental pipeline
    /// skip a stylesheet whose inputs did not change.
    /// </summary>
    private sealed record CssInput
    {
        /// <summary>
        /// Gets the path of the <c>.xaml.css</c> file.
        /// </summary>
        public required string FilePath { get; init; }

        /// <summary>
        /// Gets the CSS source text.
        /// </summary>
        public required string Content { get; init; }

        /// <summary>
        /// Gets the namespace of the generated stylesheet class.
        /// </summary>
        public required string TargetNamespace { get; init; }

        /// <summary>
        /// Gets the accessibility of the generated stylesheet class, which matches the view.
        /// </summary>
        public required Accessibility ViewAccessibility { get; init; }

        /// <summary>
        /// Gets the directory that receives the browser CSS file, or null when none is written.
        /// </summary>
        public string? CssOutDir { get; init; }

        /// <summary>
        /// Gets the scope of the view, created by <see cref="Compiler.ViewScope.Create"/>.
        /// </summary>
        public required string ViewScope { get; init; }
    }
}
