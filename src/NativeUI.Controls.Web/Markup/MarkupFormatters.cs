using System.Globalization;
using System.Runtime.Versioning;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web;

internal static class NonEmptyStringFormatter
{
    public static string? Format(string? value) => string.IsNullOrEmpty(value) ? null : value;

    public static string? Format(NativeUI.Styling.StyleClass value)
    {
        string text = value.ToString();
        return string.IsNullOrEmpty(text) ? null : text;
    }
}

internal static class InvariantDoubleFormatter
{
    public static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}

internal static class PositivePixelFormatter
{
    public static string? Format(double value) =>
        value > 0 ? value.ToString("R", CultureInfo.InvariantCulture) + "px" : null;
}

internal static class OrientationFormatter
{
    public static string Format(Orientation value) =>
        value == Orientation.Horizontal ? "horizontal" : "vertical";
}

internal static class FlexDirectionFormatter
{
    public static string Format(Orientation value) =>
        value == Orientation.Horizontal ? "row" : "column";
}

[SupportedOSPlatform("browser")]
internal static class GridTrackFormatter
{
    public static string Format(IReadOnlyList<GridLength> tracks) =>
        HtmlDomGrid.FormatTracks(tracks);
}

internal static class ButtonTypeFormatter
{
    public static string Format(ButtonType value) => value switch
    {
        ButtonType.Submit => "submit",
        ButtonType.Reset => "reset",
        _ => "button"
    };
}

internal static class CheckedAriaFormatter
{
    public static string Format(bool? value) => value switch
    {
        true => "true",
        false => "false",
        null => "mixed"
    };
}

internal static class ThicknessFormatter
{
    public static string Format(Thickness value)
    {
        return $"{value.Top.ToString("R", CultureInfo.InvariantCulture)}px {value.Right.ToString("R", CultureInfo.InvariantCulture)}px {value.Bottom.ToString("R", CultureInfo.InvariantCulture)}px {value.Left.ToString("R", CultureInfo.InvariantCulture)}px";
    }
}
