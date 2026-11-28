using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Layout;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="Grid"/> with a CSS grid element.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(Grid), "div")]
[CssProperty(nameof(Grid.Rows), "grid-template-rows", Formatter = typeof(GridTrackFormatter))]
[CssProperty(nameof(Grid.Columns), "grid-template-columns", Formatter = typeof(GridTrackFormatter))]
[CssProperty(nameof(Grid.RowSpacing), "row-gap", CssUnit.Pixel)]
[CssProperty(nameof(Grid.ColumnSpacing), "column-gap", CssUnit.Pixel)]
public sealed partial class HtmlDomGrid : HtmlDomView
{
    internal HtmlDomGrid(Grid grid, JSObject? element)
        : base(grid, element)
    {
    }

    /// <inheritdoc />
    protected override string? VisibleDisplay => "grid";

    /// <inheritdoc />
    internal override void ApplyAttachedProperties(HtmlDomElement child)
    {
        UIElement source = child.Source;
        child.SetStyleProperty("grid-row", FormatGridLine(Grid.GetRow(source), Grid.GetRowSpan(source)));
        child.SetStyleProperty("grid-column", FormatGridLine(Grid.GetColumn(source), Grid.GetColumnSpan(source)));
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        SetStyleProperty("align-items", "start");
        base.Initialize();
    }

    private static string FormatGridLine(int start, int span)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{start + 1} / span {span}");
    }

    /// <summary>
    /// Formats grid tracks for <c>grid-template-columns</c> or <c>grid-template-rows</c>.
    /// </summary>
    internal static string FormatTracks(IReadOnlyList<GridLength> tracks)
    {
        return tracks.Count == 0 ? "minmax(0, 1fr)" : string.Join(' ', tracks.Select(FormatTrack));
    }

    private static string FormatTrack(GridLength track)
    {
        string value = track.Value.ToString("R", CultureInfo.InvariantCulture);
        if (track.IsAuto)
        {
            return "auto";
        }

        return track.IsStar ? $"minmax(0, {value}fr)" : value + "px";
    }
}
