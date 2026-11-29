using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NativeUI.Css.Compiler;

/// <summary>
/// Represents a validated CSS declaration with a Roslyn <see cref="ExpressionSyntax"/> ready for syntax tree emission.
/// </summary>
public sealed record ValidatedCssDeclaration(
    string PropertyName,
    ExpressionSyntax ValueExpression,
    ParsedCssColor? ColorLiteral = null);

/// <summary>
/// Represents a validated CSS rule ready for Roslyn syntax emission.
/// </summary>
public sealed record ValidatedCssRule(
    string Selector,
    string? ElementType,
    IReadOnlyList<string> Classes,
    bool IsRoot,
    CssParsedColorScheme ColorScheme,
    IReadOnlyList<ValidatedCssDeclaration> Declarations,
    IReadOnlyList<string>? RequiredStates = null,
    IReadOnlyList<CssCompoundSelectorNode>? Ancestors = null,
    CssParsedPseudoElement PseudoElement = CssParsedPseudoElement.None,
    IReadOnlyList<CssAttributeSelectorNode>? Attributes = null,
    string? PartName = null,
    IReadOnlyList<string>? PartStates = null);

/// <summary>
/// Represents one validated keyframe of a <c>@keyframes</c> rule.
/// </summary>
public sealed record ValidatedCssKeyframe(double Offset, IReadOnlyList<ValidatedCssDeclaration> Declarations);

/// <summary>
/// Represents a validated <c>@keyframes</c> rule ready for Roslyn syntax emission.
/// </summary>
public sealed record ValidatedCssKeyframes(string Name, IReadOnlyList<ValidatedCssKeyframe> Frames);

/// <summary>
/// Represents the output of <see cref="CssValidator"/> for a CSS file.
/// </summary>
public sealed record ValidatedCssStylesheet(
    string Id,
    string FilePath,
    string RawCss,
    IReadOnlyList<ValidatedCssRule> Rules,
    IReadOnlySet<string> DefinedClasses,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<ValidatedCssKeyframes>? Keyframes = null);

/// <summary>
/// AST visitor (<see cref="CssSyntaxVisitor"/>) that traverses a <see cref="CssStylesheetNode"/>,
/// validates selectors, media queries, property names, and <see cref="CssValueSyntaxNode"/> values,
/// and builds Roslyn <see cref="ExpressionSyntax"/> nodes for <see cref="CssEmitter"/>.
/// </summary>
public sealed class CssValidator : CssSyntaxVisitor
{
    private static readonly HashSet<string> s_supportedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "color",
        "background-color",
        "background",
        "font-size",
        "font-weight",
        "font-family",
        "text-align",
        "line-height",
        "align-items",
        "justify-content",
        "white-space",
        "text-overflow",
        "padding",
        "padding-top",
        "padding-right",
        "padding-bottom",
        "padding-left",
        "margin",
        "margin-top",
        "margin-right",
        "margin-bottom",
        "margin-left",
        "gap",
        "border-radius",
        "border-top-left-radius",
        "border-top-right-radius",
        "border-bottom-right-radius",
        "border-bottom-left-radius",
        "border",
        "border-top",
        "border-right",
        "border-bottom",
        "border-left",
        "border-width",
        "border-color",
        "outline",
        "outline-width",
        "outline-color",
        "outline-style",
        "outline-offset",
        "box-shadow",
        "opacity",
        "width",
        "height",
        "min-width",
        "max-width",
        "min-height",
        "max-height",
        "cursor",
        "overflow",
        "overflow-x",
        "overflow-y",
        "scrollbar-color",
        "scrollbar-width",
        "position",
        "anchor-name",
        "position-anchor",
        "position-area",
        "position-try-fallbacks",
        "top",
        "right",
        "bottom",
        "left",
        "transform",
        "z-index",
        "transition",
        "animation"
    };

    private readonly string _filePath;
    private readonly List<Diagnostic> _diagnostics = [];
    private readonly List<ValidatedCssRule> _rules = [];
    private readonly List<ValidatedCssKeyframes> _keyframes = [];
    private readonly HashSet<string> _definedClasses = new(StringComparer.Ordinal);
    private CssParsedColorScheme _currentColorScheme = CssParsedColorScheme.Any;

    private CssValidator(string filePath)
    {
        _filePath = filePath;
    }

    /// <summary>
    /// Validates the given <paramref name="stylesheet"/> AST using the visitor pattern.
    /// </summary>
    public static ValidatedCssStylesheet Validate(CssStylesheetNode stylesheet, string? stylesheetId = null)
    {
        ArgumentNullException.ThrowIfNull(stylesheet);

        CssValidator validator = new(stylesheet.FilePath);
        stylesheet.Accept(validator);

        string id = stylesheetId ?? DeriveStylesheetId(stylesheet.FilePath);
        return new ValidatedCssStylesheet(
            id,
            stylesheet.FilePath,
            stylesheet.RawCss,
            validator._rules,
            validator._definedClasses,
            validator._diagnostics,
            validator._keyframes);
    }

    /// <summary>
    /// Derives the canonical stylesheet identifier from its file path.
    /// </summary>
    public static string DeriveStylesheetId(string filePath)
    {
        string fileName = Path.GetFileName(filePath);
        if (fileName.EndsWith(".xaml.css", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^9];
        }

        if (fileName.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^4];
        }

        return fileName;
    }

    /// <inheritdoc />
    public override void VisitStylesheet(CssStylesheetNode node)
    {
        foreach ((string message, CssSourceSpan span) in node.SyntaxErrors)
        {
            _diagnostics.Add(Diagnostic.Create(
                CssDiagnostics.SyntaxError,
                CssDiagnostics.CreateLocation(_filePath, span),
                message));
        }

        base.VisitStylesheet(node);
    }

    /// <inheritdoc />
    public override void VisitMediaRule(CssMediaRuleNode node)
    {
        if (!node.IsSupportedQuery)
        {
            _diagnostics.Add(Diagnostic.Create(
                CssDiagnostics.SyntaxError,
                CssDiagnostics.CreateLocation(_filePath, node.QuerySpan),
                $"Unsupported @media query '({node.FeatureName}: {node.FeatureValue})'."));
            return;
        }

        CssParsedColorScheme previous = _currentColorScheme;
        _currentColorScheme = node.ColorScheme;
        base.VisitMediaRule(node);
        _currentColorScheme = previous;
    }

    /// <inheritdoc />
    public override void VisitKeyframesRule(CssKeyframesRuleNode node)
    {
        List<ValidatedCssKeyframe> frames = [];
        foreach (CssKeyframeNode frame in node.Frames)
        {
            List<ValidatedCssDeclaration> declarations = [];
            foreach (CssDeclarationNode declaration in frame.Declarations)
            {
                if (!CssValueSyntaxBuilder.IsAnimatableProperty(declaration.PropertyName.ToLowerInvariant()))
                {
                    _diagnostics.Add(Diagnostic.Create(
                        CssDiagnostics.SyntaxError,
                        CssDiagnostics.CreateLocation(_filePath, declaration.PropertySpan),
                        $"The CSS property '{declaration.PropertyName}' cannot be animated in @keyframes."));
                }
                else if (TryValidateDeclaration(declaration, out ValidatedCssDeclaration? validated) && validated is not null)
                {
                    declarations.Add(validated);
                }
            }

            foreach (double offset in frame.Offsets)
            {
                frames.Add(new ValidatedCssKeyframe(offset, declarations));
            }
        }

        _keyframes.Add(new ValidatedCssKeyframes(node.Name, frames));
    }

    /// <inheritdoc />
    public override void VisitStyleRule(CssStyleRuleNode node)
    {
        List<ValidatedCssDeclaration> validDecls = [];
        foreach (CssDeclarationNode decl in node.Declarations)
        {
            if (TryValidateDeclaration(decl, out ValidatedCssDeclaration? validated) && validated is not null)
            {
                validDecls.Add(validated);
            }
        }

        foreach (CssSelectorNode selector in node.Selectors)
        {
            selector.Accept(this);
            if (!selector.IsValid)
            {
                continue;
            }

            if (selector.PseudoElement == CssParsedPseudoElement.Selection)
            {
                ValidateSelectionDeclarations(node.Declarations);
            }

            foreach (string cls in selector.Classes)
            {
                _definedClasses.Add(cls);
            }

            foreach (CssCompoundSelectorNode ancestor in selector.Ancestors)
            {
                _definedClasses.UnionWith(ancestor.Classes);
            }

            _rules.Add(new ValidatedCssRule(
                selector.RawText,
                selector.ElementType,
                selector.Classes,
                selector.IsRoot,
                _currentColorScheme,
                validDecls,
                selector.RequiredStates,
                selector.Ancestors,
                selector.PseudoElement,
                selector.Attributes,
                selector.Part?.Name,
                selector.Part?.States));
        }
    }

    /// <inheritdoc />
    public override void VisitSelector(CssSelectorNode node)
    {
        if (!node.IsValid)
        {
            _diagnostics.Add(Diagnostic.Create(
                CssDiagnostics.InvalidSelector,
                CssDiagnostics.CreateLocation(_filePath, node.Span),
                node.RawText));
        }
    }

    private void ValidateSelectionDeclarations(IReadOnlyList<CssDeclarationNode> declarations)
    {
        foreach (CssDeclarationNode decl in declarations)
        {
            string propName = decl.PropertyName.ToLowerInvariant();
            if (propName is not ("color" or "background-color"))
            {
                _diagnostics.Add(Diagnostic.Create(
                    CssDiagnostics.UnsupportedSelectionProperty,
                    CssDiagnostics.CreateLocation(_filePath, decl.PropertySpan),
                    decl.PropertyName));
            }
        }
    }

    private bool TryValidateDeclaration(CssDeclarationNode decl, out ValidatedCssDeclaration? validated)
    {
        validated = null;
        string propName = decl.PropertyName.StartsWith("--", StringComparison.Ordinal)
            ? decl.PropertyName
            : decl.PropertyName.ToLowerInvariant();

        if (!propName.StartsWith("--", StringComparison.Ordinal) &&
            !s_supportedProperties.Contains(propName))
        {
            _diagnostics.Add(Diagnostic.Create(
                CssDiagnostics.UnsupportedProperty,
                CssDiagnostics.CreateLocation(_filePath, decl.PropertySpan),
                decl.PropertyName));
            return false;
        }

        if (!CssValueSyntaxBuilder.TryBuildValueExpression(
            propName,
            decl.Value,
            out ExpressionSyntax? valueExpr,
            out ParsedCssColor? colorLiteral) || valueExpr is null)
        {
            _diagnostics.Add(Diagnostic.Create(
                CssDiagnostics.InvalidPropertyValue,
                CssDiagnostics.CreateLocation(_filePath, decl.Value.Span),
                CssValueSyntaxBuilder.FormatValueSummary(decl.Value),
                decl.PropertyName));
            return false;
        }

        validated = new ValidatedCssDeclaration(propName, valueExpr, colorLiteral);
        return true;
    }
}
