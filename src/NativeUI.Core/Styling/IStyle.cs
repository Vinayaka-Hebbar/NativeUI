using System.Collections.Immutable;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Styling;

/// <summary>
/// Provides specified style values to the cascade. A null property leaves the lower-priority value in effect.
/// </summary>
public interface IStyle
{
    /// <summary>Gets the specified foreground color or theme token.</summary>
    ThemeValue<Color>? Color { get; }

    /// <summary>Gets the specified background color or theme token.</summary>
    ThemeValue<Color>? BackgroundColor { get; }

    /// <summary>Gets the specified font size in logical pixels.</summary>
    double? FontSize { get; }

    /// <summary>Gets the specified font weight.</summary>
    FontWeight? FontWeight { get; }

    /// <summary>Gets the specified font family name.</summary>
    string? FontFamily { get; }

    /// <summary>Gets the specified horizontal text alignment.</summary>
    TextAlign? TextAlign { get; }

    /// <summary>Gets the specified line breaking of text.</summary>
    WhiteSpace? WhiteSpace { get; }

    /// <summary>Gets the specified display of a line of text that does not fit its width.</summary>
    TextOverflow? TextOverflow { get; }

    /// <summary>Gets the specified alignment of the children of a horizontal stack on the vertical axis.</summary>
    Alignment? AlignItems { get; }

    /// <summary>Gets the specified distribution of children along the main axis.</summary>
    JustifyContent? JustifyContent { get; }

    /// <summary>Gets the specified inner box spacing.</summary>
    ThicknessValue? Padding { get; }

    /// <summary>Gets the specified outer box spacing.</summary>
    ThicknessValue? Margin { get; }

    /// <summary>Gets the specified spacing between adjacent children of a stack container.</summary>
    double? Gap { get; }

    /// <summary>Gets the specified radii of the four corners.</summary>
    CornerRadiusValue? BorderRadius { get; }

    /// <summary>Gets the specified border width on all four edges.</summary>
    double? BorderWidth { get; }

    /// <summary>Gets the specified border color or theme token.</summary>
    ThemeValue<Color>? BorderColor { get; }

    /// <summary>Gets the specified outline width on all four edges.</summary>
    double? OutlineWidth => null;

    /// <summary>Gets the specified outline color or theme token.</summary>
    ThemeValue<Color>? OutlineColor => null;

    /// <summary>Gets the specified distance between the border edge and the outline.</summary>
    double? OutlineOffset => null;

    /// <summary>Gets the specified element opacity.</summary>
    double? Opacity { get; }

    /// <summary>Gets the specified width.</summary>
    WidthValue? Width { get; }

    /// <summary>Gets the specified height.</summary>
    HeightValue? Height { get; }

    /// <summary>Gets the specified shadows of the box from top to bottom.</summary>
    ImmutableArray<BoxShadow>? BoxShadows => null;

    /// <summary>Gets the specified height of a line of text.</summary>
    LineHeight? LineHeight => null;

    /// <summary>Gets the specified smallest width, in logical pixels or as a percentage of the containing width.</summary>
    WidthValue? MinWidth => null;

    /// <summary>Gets the specified largest width, in logical pixels or as a percentage of the containing width.</summary>
    WidthValue? MaxWidth => null;

    /// <summary>Gets the specified smallest height, in logical pixels or as a percentage of the containing height.</summary>
    HeightValue? MinHeight => null;

    /// <summary>Gets the specified largest height, in logical pixels or as a percentage of the containing height.</summary>
    HeightValue? MaxHeight => null;

    /// <summary>Gets the specified pointer cursor appearance.</summary>
    Cursor? Cursor { get; }

    /// <summary>Gets the specified horizontal overflow behavior.</summary>
    Overflow? OverflowX { get; }

    /// <summary>Gets the specified vertical overflow behavior.</summary>
    Overflow? OverflowY { get; }

    /// <summary>Gets the specified scrollbar thumb color.</summary>
    ThemeValue<Color>? ScrollbarThumbColor { get; }

    /// <summary>Gets the specified scrollbar track color, which applies only with <see cref="ScrollbarThumbColor"/>.</summary>
    ThemeValue<Color>? ScrollbarTrackColor { get; }

    /// <summary>Gets the specified scrollbar thickness.</summary>
    ScrollbarWidth? ScrollbarWidth { get; }

    /// <summary>Gets the specified positioning scheme.</summary>
    Position? Position { get; }

    /// <summary>Gets the specified top inset.</summary>
    InsetValue? Top { get; }

    /// <summary>Gets the specified right inset.</summary>
    InsetValue? Right { get; }

    /// <summary>Gets the specified bottom inset.</summary>
    InsetValue? Bottom { get; }

    /// <summary>Gets the specified left inset.</summary>
    InsetValue? Left { get; }

    /// <summary>Gets the CSS anchor name; "none" explicitly removes the name.</summary>
    string? AnchorName => null;

    /// <summary>Gets the default anchor name; "auto" uses an implicit anchor.</summary>
    string? PositionAnchor => null;

    /// <summary>Gets the region around the default anchor.</summary>
    PositionArea? PositionArea => null;

    /// <summary>Gets the ordered fallback transformation groups.</summary>
    ImmutableArray<PositionTryTactic>? PositionTryFallbacks => null;

    /// <summary>Gets the specified transform.</summary>
    StyleTransform? Transform { get; }

    /// <summary>Gets the specified paint order of a positioned element among its positioned siblings.</summary>
    int? ZIndex { get; }
}
