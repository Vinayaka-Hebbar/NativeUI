using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Styling;

namespace NativeUI.Controls.Web;

/// <summary>
/// Represents a single CSS property-value declaration.
/// </summary>
internal readonly record struct CssDeclaration(string Property, string? Value);

/// <summary>
/// Converts specified style values to browser CSS declarations for inline styles and generated stylesheets.
/// </summary>
internal static class StyleCssDeclarations
{
    private static readonly FrozenDictionary<BindableProperty, Func<IStyle, CssDeclaration>> s_formatters =
        new Dictionary<BindableProperty, Func<IStyle, CssDeclaration>>
        {
            [Style.ColorProperty] = static s => new("color", FormatColor(s.Color)),
            [Style.BackgroundColorProperty] = static s => new("background-color", FormatColor(s.BackgroundColor)),
            [Style.FontSizeProperty] = static s => new("font-size", FormatLength(s.FontSize)),
            [Style.FontWeightProperty] = static s => new("font-weight", FormatFontWeight(s.FontWeight)),
            [Style.FontFamilyProperty] = static s => new("font-family", s.FontFamily),
            [Style.TextAlignProperty] = static s => new("text-align", FormatTextAlign(s.TextAlign)),
            [Style.LineHeightProperty] = static s => new("line-height", FormatLineHeight(s.LineHeight)),
            [Style.WhiteSpaceProperty] = static s => new("white-space", FormatWhiteSpace(s.WhiteSpace)),
            [Style.TextOverflowProperty] = static s => new("text-overflow", FormatTextOverflow(s.TextOverflow)),
            [Style.AlignItemsProperty] = static s => new("align-items", FormatAlignItems(s.AlignItems)),
            [Style.JustifyContentProperty] = static s => new("justify-content", FormatJustifyContent(s.JustifyContent)),
            [Style.PaddingProperty] = static s => new("padding", FormatThickness(s.Padding)),
            [Style.MarginProperty] = static s => new("margin", FormatThickness(s.Margin)),
            [Style.GapProperty] = static s => new("gap", FormatLength(s.Gap)),
            [Style.BorderRadiusProperty] = static s => new("border-radius", FormatCornerRadius(s.BorderRadius)),
            [Style.BorderWidthProperty] = static s => new("border-width", FormatLength(s.BorderWidth)),
            [Style.BorderColorProperty] = static s => new("border-color", FormatColor(s.BorderColor)),
            [Style.OutlineWidthProperty] = static s => new("outline-width", FormatLength(s.OutlineWidth)),
            [Style.OutlineColorProperty] = static s => new("outline-color", FormatColor(s.OutlineColor)),
            [Style.OutlineOffsetProperty] = static s => new("outline-offset", FormatLength(s.OutlineOffset)),
            [Style.BoxShadowsProperty] = static s => new("box-shadow", FormatBoxShadows(s.BoxShadows)),
            [Style.OpacityProperty] = static s => new("opacity", FormatOpacity(s.Opacity)),
            [Style.WidthProperty] = static s => new("width", FormatWidth(s.Width)),
            [Style.HeightProperty] = static s => new("height", FormatHeight(s.Height)),
            [Style.MinWidthProperty] = static s => new("min-width", FormatWidth(s.MinWidth)),
            [Style.MaxWidthProperty] = static s => new("max-width", FormatWidth(s.MaxWidth)),
            [Style.MinHeightProperty] = static s => new("min-height", FormatHeight(s.MinHeight)),
            [Style.MaxHeightProperty] = static s => new("max-height", FormatHeight(s.MaxHeight)),
            [Style.CursorProperty] = static s => new("cursor", FormatCursor(s.Cursor)),
            [Style.OverflowXProperty] = static s => new("overflow-x", FormatOverflow(s.OverflowX)),
            [Style.OverflowYProperty] = static s => new("overflow-y", FormatOverflow(s.OverflowY)),
            [Style.ScrollbarThumbColorProperty] = static s => new("scrollbar-color", FormatScrollbarColor(s)),
            [Style.ScrollbarTrackColorProperty] = static s => new("scrollbar-color", FormatScrollbarColor(s)),
            [Style.ScrollbarWidthProperty] = static s => new("scrollbar-width", FormatScrollbarWidth(s.ScrollbarWidth)),
            [Style.TransformProperty] = static s => new("transform", FormatTransform(s.Transform)),
            [Style.ZIndexProperty] = static s => new("z-index", FormatZIndex(s.ZIndex)),
            [Style.PositionProperty] = static s => new("position", FormatPosition(s.Position)),
            [Style.AnchorNameProperty] = static s => new("anchor-name", s.AnchorName),
            [Style.PositionAnchorProperty] = static s => new("position-anchor", s.PositionAnchor),
            [Style.PositionAreaProperty] = static s => new("position-area", FormatPositionArea(s.PositionArea)),
            [Style.PositionTryFallbacksProperty] = static s => new("position-try-fallbacks", FormatPositionTryFallbacks(s.PositionTryFallbacks)),
            [Style.TopProperty] = static s => new("top", FormatInset(s.Top)),
            [Style.RightProperty] = static s => new("right", FormatInset(s.Right)),
            [Style.BottomProperty] = static s => new("bottom", FormatInset(s.Bottom)),
            [Style.LeftProperty] = static s => new("left", FormatInset(s.Left))
        }.ToFrozenDictionary();


    /// <summary>
    /// Returns every supported CSS property with its value, or a null value when <paramref name="style"/> leaves it unspecified.
    /// </summary>
    public static CssDeclaration[] Get(IStyle? style)
    {
        return
        [
            new("color", FormatColor(style?.Color)),
            new("background-color", FormatColor(style?.BackgroundColor)),
            new("font-size", FormatLength(style?.FontSize)),
            new("font-weight", FormatFontWeight(style?.FontWeight)),
            new("font-family", style?.FontFamily),
            new("text-align", FormatTextAlign(style?.TextAlign)),
            new("line-height", FormatLineHeight(style?.LineHeight)),
            new("white-space", FormatWhiteSpace(style?.WhiteSpace)),
            new("text-overflow", FormatTextOverflow(style?.TextOverflow)),
            new("align-items", FormatAlignItems(style?.AlignItems)),
            new("justify-content", FormatJustifyContent(style?.JustifyContent)),
            new("padding", FormatThickness(style?.Padding)),
            new("margin", FormatThickness(style?.Margin)),
            new("gap", FormatLength(style?.Gap)),
            new("border-radius", FormatCornerRadius(style?.BorderRadius)),
            new("border-width", FormatLength(style?.BorderWidth)),
            new("border-color", FormatColor(style?.BorderColor)),
            new("outline-width", FormatLength(style?.OutlineWidth)),
            new("outline-color", FormatColor(style?.OutlineColor)),
            new("outline-offset", FormatLength(style?.OutlineOffset)),
            new("box-shadow", FormatBoxShadows(style?.BoxShadows)),
            new("opacity", FormatOpacity(style?.Opacity)),
            new("width", FormatWidth(style?.Width)),
            new("height", FormatHeight(style?.Height)),
            new("min-width", FormatWidth(style?.MinWidth)),
            new("max-width", FormatWidth(style?.MaxWidth)),
            new("min-height", FormatHeight(style?.MinHeight)),
            new("max-height", FormatHeight(style?.MaxHeight)),
            new("cursor", FormatCursor(style?.Cursor)),
            new("overflow-x", FormatOverflow(style?.OverflowX)),
            new("overflow-y", FormatOverflow(style?.OverflowY)),
            new("scrollbar-color", FormatScrollbarColor(style)),
            new("scrollbar-width", FormatScrollbarWidth(style?.ScrollbarWidth)),
            new("transform", FormatTransform(style?.Transform)),
            new("z-index", FormatZIndex(style?.ZIndex)),
            new("position", FormatPosition(style?.Position)),
            new("anchor-name", style?.AnchorName),
            new("position-anchor", style?.PositionAnchor),
            new("position-area", FormatPositionArea(style?.PositionArea)),
            new("position-try-fallbacks", FormatPositionTryFallbacks(style?.PositionTryFallbacks)),
            new("top", FormatInset(style?.Top)),
            new("right", FormatInset(style?.Right)),
            new("bottom", FormatInset(style?.Bottom)),
            new("left", FormatInset(style?.Left))
        ];
    }

    /// <summary>
    /// Formats the CSS declaration for a single changed <see cref="Style"/> property without allocating an array.
    /// </summary>
    public static bool TryGetDeclaration(IStyle style, BindableProperty property, out CssDeclaration declaration)
    {
        if (!s_formatters.TryGetValue(property, out Func<IStyle, CssDeclaration>? formatter))
        {
            declaration = default;
            return false;
        }

        declaration = formatter(style);
        return true;
    }

    private static string? FormatFontWeight(FontWeight? weight)
    {
        return weight is FontWeight value ? ((int)value).ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string? FormatWhiteSpace(WhiteSpace? whiteSpace)
    {
        return whiteSpace switch
        {
            WhiteSpace.NoWrap => "nowrap",
            WhiteSpace.Pre => "pre",
            WhiteSpace.Normal => "normal",
            _ => null
        };
    }

    private static string? FormatTextOverflow(TextOverflow? textOverflow)
    {
        return textOverflow switch
        {
            TextOverflow.Ellipsis => "ellipsis",
            TextOverflow.Clip => "clip",
            _ => null
        };
    }

    private static string? FormatOpacity(double? opacity)
    {
        return opacity is double value ? Math.Clamp(value, 0, 1).ToString("R", CultureInfo.InvariantCulture) : null;
    }

    private static string? FormatZIndex(int? zIndex)
    {
        return zIndex?.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Formats the CSS property, which requires both colors. An unspecified track is transparent.
    /// </summary>
    private static string? FormatScrollbarColor(IStyle? style)
    {
        string? thumb = FormatColor(style?.ScrollbarThumbColor);
        return thumb is null ? null : $"{thumb} {FormatColor(style?.ScrollbarTrackColor) ?? "transparent"}";
    }

    private static string? FormatScrollbarWidth(ScrollbarWidth? width)
    {
        return width switch
        {
            ScrollbarWidth.Auto => "auto",
            ScrollbarWidth.Thin => "thin",
            ScrollbarWidth.None => "none",
            _ => null
        };
    }

    private static string? FormatOverflow(Overflow? overflow)
    {
        return overflow switch
        {
            Overflow.Visible => "visible",
            Overflow.Hidden => "hidden",
            Overflow.Auto => "auto",
            Overflow.Scroll => "scroll",
            _ => null
        };
    }

    private static string? FormatCursor(Cursor? cursor)
    {
        return cursor switch
        {
            Cursor.Pointer => "pointer",
            Cursor.IBeam => "text",
            Cursor.NotAllowed => "not-allowed",
            Cursor.Crosshair => "crosshair",
            Cursor.ColumnResize => "col-resize",
            Cursor.RowResize => "row-resize",
            Cursor.Wait => "wait",
            Cursor.Arrow or Cursor.Default => "default",
            Cursor.Auto => "auto",
            _ => null
        };
    }

    private static string? FormatPosition(Position? position)
    {
        return position switch
        {
            Position.Relative => "relative",
            Position.Absolute => "absolute",
            Position.Fixed => "fixed",
            Position.Sticky => "sticky",
            Position.Static => "static",
            _ => null
        };
    }

    private static string? FormatColor(ThemeValue<Color>? value)
    {
        if (value is not ThemeValue<Color> color)
        {
            return null;
        }

        if (color.IsThemeKey)
        {
            return color.HasValue
                ? $"var({color.Key}, {color.Value.ToCssString()})"
                : $"var({color.Key})";
        }

        return color.Value.ToCssString();
    }

    private static string? FormatWidth(WidthValue? value)
    {
        return value switch
        {
            null => null,
            { IsAuto: true } => "auto",
            { IsFitContent: true } => "fit-content",
            { IsPercent: true } percent => percent.Value.ToString("R", CultureInfo.InvariantCulture) + "%",
            { } pixels => FormatLength(pixels.Value)
        };
    }

    private static string? FormatInset(InsetValue? value)
    {
        return value switch
        {
            null => null,
            { IsAuto: true } => "auto",
            { IsAnchor: true } anchor => "anchor(" + (anchor.AnchorName is string name ? name + " " : "") + FormatAnchorSide(anchor.AnchorSide) + ")",
            { IsPercent: true } percent => percent.Value.ToString("R", CultureInfo.InvariantCulture) + "%",
            { } pixels => FormatLength(pixels.Value)
        };
    }

    private static string FormatAnchorSide(AnchorSide side)
    {
        return side switch
        {
            AnchorSide.SelfStart => "self-start",
            AnchorSide.SelfEnd => "self-end",
            _ => side.ToString().ToLowerInvariant()
        };
    }

    internal static string? FormatPositionArea(PositionArea? area)
    {
        return area is PositionArea value
            ? value.IsNone ? "none" : FormatPositionTrack(value.Block, true) + " " + FormatPositionTrack(value.Inline, false)
            : null;
    }

    private static string FormatPositionTrack(PositionAreaTrack track, bool block)
    {
        return track switch
        {
            PositionAreaTrack.Start => block ? "top" : "left",
            PositionAreaTrack.End => block ? "bottom" : "right",
            PositionAreaTrack.SpanStart => block ? "span-top" : "span-left",
            PositionAreaTrack.SpanEnd => block ? "span-bottom" : "span-right",
            PositionAreaTrack.Center => "center",
            PositionAreaTrack.SpanAll => "span-all",
            _ => throw new ArgumentOutOfRangeException(nameof(track))
        };
    }

    internal static string? FormatPositionTryFallbacks(ImmutableArray<PositionTryTactic>? fallbacks)
    {
        if (fallbacks is not ImmutableArray<PositionTryTactic> values)
        {
            return null;
        }

        if (values.IsDefaultOrEmpty)
        {
            return "none";
        }

        return string.Join(", ", values.Select(value => string.Join(" ", new[]
        {
            value.HasFlag(PositionTryTactic.FlipBlock) ? "flip-block" : null,
            value.HasFlag(PositionTryTactic.FlipInline) ? "flip-inline" : null,
            value.HasFlag(PositionTryTactic.FlipStart) ? "flip-start" : null,
            value.HasFlag(PositionTryTactic.FlipX) ? "flip-x" : null,
            value.HasFlag(PositionTryTactic.FlipY) ? "flip-y" : null
        }.Where(static keyword => keyword is not null))));
    }

    private static string? FormatHeight(HeightValue? value)
    {
        return value switch
        {
            null => null,
            { IsAuto: true } => "auto",
            { IsPercent: true } percent => percent.Value.ToString("R", CultureInfo.InvariantCulture) + "%",
            { } pixels => FormatLength(pixels.Value)
        };
    }

    private static string? FormatTransform(StyleTransform? value)
    {
        if (value is not StyleTransform transform)
        {
            return null;
        }

        if (transform.Rotation != 0)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"translate(calc({transform.TranslateX:R}px + {transform.TranslateXPercent:R}%), calc({transform.TranslateY:R}px + {transform.TranslateYPercent:R}%)) rotate({transform.Rotation:R}deg) scale({transform.ScaleX:R}, {transform.ScaleY:R})");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"translate(calc({transform.TranslateX:R}px + {transform.TranslateXPercent:R}%), calc({transform.TranslateY:R}px + {transform.TranslateYPercent:R}%)) scale({transform.ScaleX:R}, {transform.ScaleY:R})");
    }

    private static string? FormatLength(double? value)
    {
        return value is double length ? length.ToString("R", CultureInfo.InvariantCulture) + "px" : null;
    }

    internal static string? FormatThickness(ThicknessValue? value)
    {
        if (value is not ThicknessValue thickness)
        {
            return null;
        }

        return string.Join(
            ' ',
            FormatEdge(thickness.Top),
            FormatEdge(thickness.Right),
            FormatEdge(thickness.Bottom),
            FormatEdge(thickness.Left));
    }

    private static string FormatEdge(EdgeValue edge)
    {
        return FormatLengthOrPercent(edge.Value, edge.IsPercent);
    }

    /// <summary>
    /// Formats uniform corners as one length and other corners as four lengths from top-left.
    /// </summary>
    private static string? FormatCornerRadius(CornerRadiusValue? value)
    {
        if (value is not CornerRadiusValue radius)
        {
            return null;
        }

        if (radius.IsUniform)
        {
            return FormatRadius(radius.TopLeft);
        }

        return string.Join(
            ' ',
            FormatRadius(radius.TopLeft),
            FormatRadius(radius.TopRight),
            FormatRadius(radius.BottomRight),
            FormatRadius(radius.BottomLeft));
    }

    private static string FormatRadius(RadiusValue radius)
    {
        return FormatLengthOrPercent(radius.Value, radius.IsPercent);
    }

    private static string FormatLengthOrPercent(double value, bool isPercent)
    {
        return value.ToString("R", CultureInfo.InvariantCulture) + (isPercent ? "%" : "px");
    }

    /// <summary>
    /// Formats each shadow as its offsets, blur, spread, optional color, and optional <c>inset</c>, or <c>none</c> for an
    /// empty list. A shadow without a color uses <c>currentColor</c>.
    /// </summary>
    private static string? FormatBoxShadows(ImmutableArray<BoxShadow>? value)
    {
        if (value is not ImmutableArray<BoxShadow> shadows)
        {
            return null;
        }

        if (shadows.IsDefaultOrEmpty)
        {
            return "none";
        }

        List<string> parts = [];
        foreach (BoxShadow shadow in shadows)
        {
            string color = shadow.Color?.ToCssString() ?? "currentColor";
            string inset = shadow.IsInset ? " inset" : string.Empty;
            parts.Add(string.Create(CultureInfo.InvariantCulture,
                $"{shadow.OffsetX:R}px {shadow.OffsetY:R}px {shadow.BlurRadius:R}px {shadow.SpreadRadius:R}px {color}{inset}"));
        }

        return string.Join(", ", parts);
    }

    private static string? FormatLineHeight(LineHeight? value)
    {
        return value switch
        {
            null => null,
            { IsNormal: true } => "normal",
            { IsMultiple: true } multiple => multiple.Value.ToString("R", CultureInfo.InvariantCulture),
            { } pixels => FormatLength(pixels.Value)
        };
    }

    private static string? FormatAlignItems(Alignment? value)
    {
        return value switch
        {
            Alignment.Start => "flex-start",
            Alignment.Center => "center",
            Alignment.End => "flex-end",
            _ => null
        };
    }

    private static string? FormatJustifyContent(JustifyContent? value)
    {
        return value switch
        {
            JustifyContent.Start => "flex-start",
            JustifyContent.Center => "center",
            JustifyContent.End => "flex-end",
            JustifyContent.SpaceBetween => "space-between",
            JustifyContent.SpaceAround => "space-around",
            JustifyContent.SpaceEvenly => "space-evenly",
            _ => null
        };
    }

    private static string? FormatTextAlign(TextAlign? value)
    {
        return value switch
        {
            TextAlign.Left => "left",
            TextAlign.Center => "center",
            TextAlign.Right => "right",
            _ => null
        };
    }
}
