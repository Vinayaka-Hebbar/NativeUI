using System.Text;

namespace NativeUI.Css.Compiler;

/// <summary>
/// Generates the browser CSS of a stylesheet from its source text, leaving all text outside the edited selectors and
/// color-scheme blocks unchanged. NativeUI type names become the HTML elements created on Web, pseudo-classes that
/// browsers apply only to native form controls become the ARIA attributes that Web sets, <c>::part()</c> becomes a
/// descendant carrying <c>data-nui-part</c>, and rules in a color-scheme block match only under a <c>native-ui</c> root
/// with that theme.
/// </summary>
/// <remarks>
/// The rules of a view stylesheet match only the element carrying the view scope attribute with the view's scope, and
/// its descendants. <c>:root</c> rules and <c>@keyframes</c> rules are not scoped, so their
/// custom properties and animation names are global, as on desktop. <c>:where</c> keeps every added condition at zero
/// specificity.
/// </remarks>
public sealed class BrowserCssEmitter : CssSyntaxVisitor
{
    /// <summary>
    /// The attribute that carries the view scope on the element of a view. It equals
    /// <c>StyleSheetCss.ViewScopeAttribute</c> in <c>NativeUI.Controls.Web</c>.
    /// </summary>
    public const string ViewScopeAttribute = "data-nui-view-scope";

    private readonly string _rawCss;
    private readonly string? _viewScope;
    private readonly List<BrowserCssEdit> _edits = [];
    private CssParsedColorScheme _currentColorScheme = CssParsedColorScheme.Any;

    private BrowserCssEmitter(string rawCss, string? viewScope)
    {
        _rawCss = rawCss;
        _viewScope = viewScope;
    }

    /// <summary>
    /// Returns the browser CSS of <paramref name="stylesheet"/>. When <paramref name="viewScope"/> is not null, the rules
    /// match only the element of the view with that scope, created by <see cref="ViewScope.Create"/>, and its descendants.
    /// </summary>
    public static string Emit(CssStylesheetNode stylesheet, string? viewScope)
    {
        ArgumentNullException.ThrowIfNull(stylesheet);

        BrowserCssEmitter emitter = new(stylesheet.RawCss, viewScope);
        stylesheet.Accept(emitter);
        return ApplyEdits(stylesheet.RawCss, emitter._edits);
    }

    /// <inheritdoc />
    public override void VisitMediaRule(CssMediaRuleNode node)
    {
        if (!node.IsSupportedQuery)
        {
            return;
        }

        if (node.ColorScheme != CssParsedColorScheme.Any)
        {
            RemoveMediaBlockDelimiters(node);
        }

        CssParsedColorScheme previous = _currentColorScheme;
        _currentColorScheme = node.ColorScheme;
        base.VisitMediaRule(node);
        _currentColorScheme = previous;
    }

    /// <inheritdoc />
    public override void VisitKeyframesRule(CssKeyframesRuleNode node)
    {
    }

    /// <inheritdoc />
    public override void VisitStyleRule(CssStyleRuleNode node)
    {
        foreach (CssSelectorNode selector in node.Selectors)
        {
            if (selector.IsValid)
            {
                AddSelectorEdits(selector);
            }
        }
    }

    /// <summary>
    /// Applies edits in source order, leaving all other source text unchanged. An insertion precedes a replacement at the same position.
    /// </summary>
    private static string ApplyEdits(string rawCss, IReadOnlyList<BrowserCssEdit> edits)
    {
        StringBuilder browserCss = new(rawCss.Length);
        int position = 0;
        foreach (BrowserCssEdit edit in edits.OrderBy(static e => e.Start).ThenBy(static e => e.Length))
        {
            browserCss.Append(rawCss, position, edit.Start - position).Append(edit.Replacement);
            position = edit.Start + edit.Length;
        }

        return browserCss.Append(rawCss, position, rawCss.Length - position).ToString();
    }

    /// <summary>
    /// Removes a color-scheme block's <c>@media</c> wrapper. A media query reports only the operating system preference;
    /// <see cref="AddSelectorEdits"/> gates the block's rules on the root's effective theme instead.
    /// </summary>
    private void RemoveMediaBlockDelimiters(CssMediaRuleNode node)
    {
        int start = node.Span.StartPos;
        if (node.Rules.Count == 0)
        {
            _edits.Add(new BrowserCssEdit(start, node.Span.Length, string.Empty));
            return;
        }

        _edits.Add(new BrowserCssEdit(start, node.Rules[0].Span.StartPos - start, string.Empty));
        _edits.Add(new BrowserCssEdit(start + node.Span.Length - 1, 1, string.Empty));
    }

    private void AddSelectorEdits(CssSelectorNode selector)
    {
        if (_currentColorScheme != CssParsedColorScheme.Any)
        {
            string themedRoot = _currentColorScheme == CssParsedColorScheme.Dark
                ? "native-ui[data-theme=\"dark\"]"
                : "native-ui[data-theme=\"light\"]";
            _edits.Add(selector.IsRoot
                ? new BrowserCssEdit(selector.Span.StartPos, selector.Span.Length, themedRoot)
                : new BrowserCssEdit(selector.Span.StartPos, 0, $":where({themedRoot}) "));
        }

        foreach (CssSourceSpan span in selector.TypeSelectorSpans)
        {
            string? htmlTag = GetHtmlTag(_rawCss.Substring(span.StartPos, span.Length));
            if (htmlTag is not null)
            {
                _edits.Add(new BrowserCssEdit(span.StartPos, span.Length, htmlTag));
            }
        }

        if (selector.PseudoClasses is not null)
        {
            foreach (CssPseudoClassNode pseudoClass in selector.PseudoClasses)
            {
                string? browserSelector = GetBrowserPseudoClass(pseudoClass.State);
                if (browserSelector is not null)
                {
                    _edits.Add(new BrowserCssEdit(pseudoClass.Span.StartPos, pseudoClass.Span.Length, browserSelector));
                }
            }
        }

        if (selector.Part is CssPartSelectorNode part)
        {
            _edits.Add(new BrowserCssEdit(part.Span.StartPos, part.Span.Length, GetBrowserPart(part.Name)));
        }

        if (_viewScope is not null && !selector.IsRoot)
        {
            _edits.Add(new BrowserCssEdit(GetFirstCompoundEnd(selector.Span), 0, GetViewScopeCondition(_viewScope)));
        }
    }

    /// <summary>
    /// Returns the position after the first compound of the selector in <paramref name="span"/>: the first whitespace or
    /// pseudo-element outside brackets, parentheses, and quoted strings, or the end of the selector.
    /// </summary>
    private int GetFirstCompoundEnd(CssSourceSpan span)
    {
        int end = span.StartPos + span.Length;
        int depth = 0;
        char quote = '\0';
        for (int position = span.StartPos; position < end; position++)
        {
            char current = _rawCss[position];
            if (quote != '\0')
            {
                if (current == '\\')
                {
                    position++;
                }
                else if (current == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            switch (current)
            {
                case '"' or '\'':
                    quote = current;
                    break;
                case '(' or '[':
                    depth++;
                    break;
                case ')' or ']':
                    depth--;
                    break;
                case ':' when depth == 0 && position + 1 < end && _rawCss[position + 1] == ':':
                    return position;
                default:
                    if (depth == 0 && char.IsWhiteSpace(current))
                    {
                        return position;
                    }

                    break;
            }
        }

        return end;
    }

    /// <summary>
    /// Returns the condition appended to the first compound of a view stylesheet selector: the element is the element of
    /// the view with <paramref name="viewScope"/>, or one of its descendants.
    /// </summary>
    private static string GetViewScopeCondition(string viewScope)
    {
        string escaped = viewScope.Replace("\\", "\\\\").Replace("\"", "\\\"");
        string scope = $"[{ViewScopeAttribute}=\"{escaped}\"]";
        return $":where({scope}, {scope} *)";
    }

    private static string? GetHtmlTag(string typeName)
    {
        return typeName.ToLowerInvariant() switch
        {
            "label" => "label",
            "form" => "form",
            "fieldset" => "fieldset",
            "legend" => "legend",
            "text" or "run" or "span" => "span",
            "hyperlink" => "a",
            "linebreak" => "br",
            "view" or "radiogroup" => "div",
            "button" => "button",
            "input" => "input",
            "splitview" => "nui-splitview",
            "navigationview" => "nav",
            "navigationviewitem" => "nui-navitem",
            "navigationviewitemheader" => "nui-navitem-header",
            "navigationviewitemseparator" => "hr",
            "switch" => "nui-switch",
            "tabcontrol" => "nui-tabcontrol",
            "tabitem" => "nui-tabitem",
            "radiogroupitem" => "nui-radiogroupitem",
            "radiobutton" => ":is(nui-radiobutton, nui-radiogroupitem)",
            "checkbox" => "nui-checkbox",
            "toggle" => "nui-toggle",
            "togglegroup" => "nui-togglegroup",
            "list" => "nui-list",
            "virtualizedlist" => "nui-virtualizedlist",
            "listitem" => "nui-listitem",
            "table" => "nui-table",
            "virtualizedtable" => "nui-virtualizedtable",
            "tablerow" => "nui-tablerow",
            "tablecell" => "nui-tablecell",
            "separator" => ":is(nui-separator, nui-menuseparator)",
            "menuseparator" => "nui-menuseparator",
            "menugroup" => "nui-menugroup",
            "badge" => "nui-badge",
            "avatar" => "nui-avatar",
            "breadcrumb" => "nui-breadcrumb",
            "breadcrumbitem" => "nui-breadcrumbitem",
            "buttongroup" => "nui-buttongroup",
            "dropdownmenu" => ":is(nui-dropdownmenu, nui-contextmenu)",
            "contextmenu" => "nui-contextmenu",
            "menuitem" => "nui-menuitem",
            "select" => "nui-select",
            "popover" => "nui-popover",
            "sheet" => "nui-sheet",
            "tooltip" => "nui-tooltip",
            "accordion" => "nui-accordion",
            "accordionitem" => "nui-accordionitem",
            "calendar" => "nui-calendar",
            "datepicker" => "nui-datepicker",
            "richtextblock" => "nui-richtextblock",
            "codeblock" => "code",
            _ => null
        };
    }

    /// <summary>
    /// Returns the browser selector for a pseudo-class whose state Web exposes through ARIA or data attributes, or null when
    /// browsers match the pseudo-class natively. <c>:disabled</c> also matches elements that are not form controls.
    /// </summary>
    private static string? GetBrowserPseudoClass(string state)
    {
        return state switch
        {
            "Valid" => "[data-valid]",
            "UserInvalid" => "[data-user-invalid]",
            "Invalid" => "[aria-invalid=\"true\"]",
            "Disabled" => ":is(:disabled, [aria-disabled=\"true\"])",
            "Checked" => "[aria-checked=\"true\"]",
            "Unchecked" => "[aria-checked=\"false\"]",
            "Indeterminate" => "[aria-checked=\"mixed\"]",
            "On" => "[aria-pressed=\"true\"]",
            "Off" => "[aria-pressed=\"false\"]",
            "Selected" => ":is([aria-selected=\"true\"], [aria-current=\"page\"], [data-selected])",
            "PopoverOpen" => "[data-open]",
            "Open" => "[data-open]",
            _ => null
        };
    }

    /// <summary>
    /// Returns the browser selector for <c>::part(name)</c>: a descendant of the subject whose <c>data-nui-part</c> is
    /// <paramref name="name"/>. <c>:is(*, div)</c> matches any element and has the specificity of one type selector, which
    /// equals the specificity of <c>::part()</c>.
    /// </summary>
    private static string GetBrowserPart(string name)
    {
        return $" :is(*, div):where([data-nui-part=\"{name}\"])";
    }

    private readonly record struct BrowserCssEdit(int Start, int Length, string Replacement);
}
