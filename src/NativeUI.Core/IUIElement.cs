using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Styling;

namespace NativeUI.Core;

/// <summary>
/// Provides the element properties required to compute styles without depending on control implementations.
/// </summary>
public interface IUIElement
{
    /// <summary>
    /// Gets the canonical NativeUI element type name, such as <c>text</c> or <c>view</c>, available to style resolvers.
    /// </summary>
    string TagName { get; }

    /// <summary>
    /// Gets the style class names applied to the element.
    /// </summary>
    IReadOnlyList<string> Classes { get; }

    /// <summary>
    /// Gets the element's <see cref="StyleClass"/> value.
    /// </summary>
    StyleClass Class => StyleClass.Empty;

    /// <summary>
    /// Gets the identifier of the enclosing view's stylesheet.
    /// </summary>
    string? StyleSheetId { get; }

    /// <summary>
    /// Gets the parent element supplying inherited style properties, or null for a root element.
    /// </summary>
    IUIElement? Parent { get; }

    /// <summary>
    /// Gets the name that <c>::part()</c> selectors use for this element within its <see cref="TemplatedParent"/>'s
    /// template, or <see langword="null"/> when the element is not a template part.
    /// </summary>
    string? PartName { get; }

    /// <summary>
    /// Gets the control whose template created this element, or <see langword="null"/> when the element is not a template part.
    /// </summary>
    IUIElement? TemplatedParent { get; }

    /// <summary>
    /// Returns the value of the attribute <paramref name="name"/> that attribute selectors such as
    /// <c>[data-sort="ascending"]</c> match, or <see langword="null"/> when the element has no such attribute.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    string? GetAttribute(string name);

    /// <summary>
    /// Gets the specified inline style applied after matching CSS declarations.
    /// </summary>
    IStyle? Style { get; }

    /// <summary>
    /// Gets the element's cursor: its inline value, or the default for its control type, or <see langword="null"/> to
    /// inherit the cursor of the parent. Stylesheets override a default.
    /// </summary>
    Cursor? Cursor { get; }

    /// <summary>
    /// Gets the element's width: its inline value, or the default for its control type. Stylesheets override a default.
    /// </summary>
    WidthValue? Width { get; }

    /// <summary>
    /// Gets the element's height: its inline value, or the default for its control type. Stylesheets override a default.
    /// </summary>
    HeightValue? Height { get; }

    /// <summary>
    /// Gets the element's horizontal overflow: its inline value, or the default for its control type. Stylesheets override a default.
    /// </summary>
    Overflow? OverflowX { get; }

    /// <summary>
    /// Gets the element's vertical overflow: its inline value, or the default for its control type. Stylesheets override a default.
    /// </summary>
    Overflow? OverflowY { get; }

    /// <summary>
    /// Gets the element's CSS positioning scheme: its inline value, or the default for its control type. Stylesheets override a default.
    /// </summary>
    Position? Position { get; }

    /// <summary>
    /// Gets the inset from the top edge of the containing block, in logical pixels or as a percentage of its size.
    /// </summary>
    InsetValue? Top { get; }

    /// <summary>
    /// Gets the inset from the right edge of the containing block, in logical pixels or as a percentage of its size.
    /// </summary>
    InsetValue? Right { get; }

    /// <summary>
    /// Gets the inset from the bottom edge of the containing block, in logical pixels or as a percentage of its size.
    /// </summary>
    InsetValue? Bottom { get; }

    /// <summary>
    /// Gets the inset from the left edge of the containing block, in logical pixels or as a percentage of its size.
    /// </summary>
    InsetValue? Left { get; }

    /// <summary>
    /// Gets the most recently computed style snapshot.
    /// </summary>
    ComputedStyle ComputedStyle { get; }

    /// <summary>
    /// Gets the most recently computed snapshot of the element's selected-text colors.
    /// </summary>
    SelectionStyle SelectionStyle { get; }

    /// <summary>
    /// Gets the element's current interaction states.
    /// </summary>
    ElementStates States { get; }

    /// <summary>
    /// Gets the specified font size in logical pixels from scoped stylesheets or inline styles, or null if unspecified.
    /// </summary>
    double? FontSize { get; }
}
