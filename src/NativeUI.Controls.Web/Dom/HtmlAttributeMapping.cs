using System.Globalization;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web;

/// <summary>
/// Maps shared <see cref="UIElement"/> attributes and layout styles onto an <see cref="IHtmlWriter"/>.
/// </summary>
internal static class HtmlAttributeMapping
{
    public static void WriteElement(UIElement element, IHtmlWriter writer)
    {
        WriteCommon(element, writer);
        WriteControl(element, writer);
        if (!element.IsVisible)
        {
            writer.SetStyleProperty("display", "none");
        }
    }

    public static void WriteCommon(UIElement element, IHtmlWriter writer)
    {
        string className = element.Class.ToString();
        writer.SetAttribute("class", string.IsNullOrEmpty(className) ? null : className);
        writer.SetAttribute(StyleSheetCss.PartAttribute, string.IsNullOrEmpty(element.PartName) ? null : element.PartName);
        writer.SetAttribute("disabled", element.IsEnabled ? null : string.Empty);

        if (element.Style is Style inlineStyle)
        {
            foreach ((string property, string? value) in StyleCssDeclarations.Get(inlineStyle))
            {
                writer.SetStyleProperty(property, value);
            }
        }

        if (element.Parent is Grid)
        {
            WriteGridPlacement(writer, "grid-row", Grid.GetRow(element), Grid.GetRowSpan(element), alwaysWrite: true);
            WriteGridPlacement(writer, "grid-column", Grid.GetColumn(element), Grid.GetColumnSpan(element), alwaysWrite: true);
        }
    }

    private static void WriteGridPlacement(IHtmlWriter writer, string property, int index, int span, bool alwaysWrite = false)
    {
        if (!alwaysWrite && index <= 0 && span <= 1)
        {
            return;
        }

        if (span > 1)
        {
            writer.SetStyleProperty(property, string.Create(CultureInfo.InvariantCulture, $"{index + 1} / span {span}"));
            return;
        }

        writer.SetStyleProperty(property, (index + 1).ToString(CultureInfo.InvariantCulture));
    }

    public static void WriteControl(UIElement element, IHtmlWriter writer)
    {
        switch (element)
        {
            case StackPanel panel:
                writer.SetStyleProperty("display", "flex");
                writer.SetStyleProperty("flex-direction", panel.Orientation == Orientation.Horizontal ? "row" : "column");
                writer.SetStyleProperty("gap", panel.Spacing > 0 ? panel.Spacing.ToString("R", CultureInfo.InvariantCulture) + "px" : null);
                break;

            case Grid grid:
                writer.SetStyleProperty("display", "grid");
                writer.SetStyleProperty("grid-template-rows", FormatGridTracks(grid.Rows));
                writer.SetStyleProperty("grid-template-columns", FormatGridTracks(grid.Columns));
                writer.SetStyleProperty("row-gap", grid.RowSpacing > 0 ? grid.RowSpacing.ToString("R", CultureInfo.InvariantCulture) + "px" : null);
                writer.SetStyleProperty("column-gap", grid.ColumnSpacing > 0 ? grid.ColumnSpacing.ToString("R", CultureInfo.InvariantCulture) + "px" : null);
                break;

            case SplitView splitView:
                writer.SetAttribute("data-open", splitView.GetAttribute("data-open"));
                writer.SetAttribute("data-closed", splitView.GetAttribute("data-closed"));
                writer.SetAttribute("data-side", splitView.GetAttribute("data-side"));
                writer.SetAttribute("data-display-mode", splitView.GetAttribute("data-display-mode"));
                break;

            case ScrollView:
                writer.SetAttribute(StyleSheetCss.ScrollViewAttribute, string.Empty);
                break;

            case Button:
                writer.SetAttribute("type", "button");
                break;

            case CheckBox checkBox:
                WriteCheckedControl(writer, "checkbox", checkBox.IsChecked);
                break;

            case RadioButton radioButton:
                WriteCheckedControl(writer, "radio", radioButton.IsChecked);
                break;

            case Switch toggleSwitch:
                WriteCheckedControl(writer, "switch", toggleSwitch.IsChecked);
                break;

            case Toggle toggle:
                writer.SetAttribute("aria-pressed", toggle.IsPressed ? "true" : "false");
                writer.SetAttribute("data-pressed", toggle.IsPressed ? string.Empty : null);
                break;

            case ProgressBar progressBar:
                writer.SetAttribute(StyleSheetCss.ProgressBarAttribute, string.Empty);
                writer.SetAttribute("role", "progressbar");
                writer.SetAttribute("aria-valuemin", "0");
                writer.SetAttribute("aria-valuemax", progressBar.Maximum.ToString("R", CultureInfo.InvariantCulture));
                if (!progressBar.IsIndeterminate)
                {
                    writer.SetAttribute("aria-valuenow", progressBar.Value.ToString("R", CultureInfo.InvariantCulture));
                }

                break;

            case Input input:
                writer.SetAttribute("type", "text");
                writer.SetAttribute("value", string.IsNullOrEmpty(input.Value) ? null : input.Value);
                writer.SetAttribute("placeholder", string.IsNullOrEmpty(input.Placeholder) ? null : input.Placeholder);
                writer.SetAttribute("readonly", input.IsReadOnly ? string.Empty : null);
                break;

            case Image image:
                if (image.Source is BitmapImage bitmap && !string.IsNullOrEmpty(bitmap.Uri))
                {
                    writer.SetAttribute("src", bitmap.Uri);
                }

                if (image.IsDecorative)
                {
                    writer.SetAttribute("alt", string.Empty);
                }
                else if (!string.IsNullOrEmpty(image.AltText))
                {
                    writer.SetAttribute("alt", image.AltText);
                }

                break;

            case NavigationViewItem navItem:
                writer.SetAttribute("aria-current", navItem.IsSelected ? "page" : null);
                writer.SetAttribute("data-selected", navItem.IsSelected ? string.Empty : null);
                break;

            case ListItem listItem:
                writer.SetAttribute("aria-selected", listItem.IsSelected ? "true" : "false");
                writer.SetAttribute("data-selected", listItem.IsSelected ? string.Empty : null);
                break;

            case TabItem tabItem:
                writer.SetAttribute("role", "tab");
                writer.SetAttribute("aria-selected", tabItem.IsSelected ? "true" : "false");
                writer.SetAttribute("data-selected", tabItem.IsSelected ? string.Empty : null);
                break;

            case TableRow tableRow:
                writer.SetStyleProperty("display", "grid");
                writer.SetStyleProperty("grid-template-columns", FormatGridTracks(tableRow.ColumnWidths));
                writer.SetAttribute("data-selected", tableRow.IsSelected ? string.Empty : null);
                break;

            case Separator:
                writer.SetAttribute("role", "separator");
                break;

            case Dialog dialog:
                writer.SetAttribute("open", dialog.IsOpen ? string.Empty : null);
                break;

            case Portal portal:
                writer.SetAttribute(StyleSheetCss.PortalAttribute, string.Empty);
                writer.SetAttribute("data-open", portal.IsOpen ? string.Empty : null);
                writer.SetAttribute("data-closed", !portal.IsOpen ? string.Empty : null);
                writer.SetAttribute("data-side", portal.GetAttribute("data-side"));
                writer.SetAttribute("data-align", portal.GetAttribute("data-align"));
                if (portal.IsOpen && portal.AnchorPoint is null && portal.Anchor is not null)
                {
                    writer.SetStyleProperty("inset", "auto");
                    writer.SetStyleProperty("position-anchor", portal.ComputedStyle.PositionAnchor ?? "auto");
                    writer.SetStyleProperty("position-area", StyleCssDeclarations.FormatPositionArea(portal.GetPositionArea()));
                    writer.SetStyleProperty("position-try-fallbacks", StyleCssDeclarations.FormatPositionTryFallbacks(portal.GetPositionTryFallbacks()));
                    writer.SetStyleProperty("margin", StyleCssDeclarations.FormatThickness(portal.GetPositionMargin()));
                }
                else
                {
                    writer.SetStyleProperty("position-area", null);
                    writer.SetStyleProperty("position-anchor", null);
                    writer.SetStyleProperty("position-try-fallbacks", null);
                }

                break;
        }
    }

    private static void WriteCheckedControl(IHtmlWriter writer, string role, bool? isChecked)
    {
        writer.SetAttribute("role", role);
        string ariaChecked = isChecked switch
        {
            true => "true",
            false => "false",
            null => "mixed"
        };
        writer.SetAttribute("aria-checked", ariaChecked);
        writer.SetAttribute("data-checked", isChecked == true ? string.Empty : null);
    }

    private static string? FormatGridTracks(IReadOnlyList<GridLength> tracks)
    {
        if (tracks.Count == 0)
        {
            return null;
        }

        string[] parts = new string[tracks.Count];
        for (int i = 0; i < tracks.Count; i++)
        {
            GridLength track = tracks[i];
            if (track.IsAuto)
            {
                parts[i] = "auto";
            }
            else if (track.IsStar)
            {
                parts[i] = track.Value.ToString("R", CultureInfo.InvariantCulture) + "fr";
            }
            else
            {
                parts[i] = track.Value.ToString("R", CultureInfo.InvariantCulture) + "px";
            }
        }

        return string.Join(' ', parts);
    }
}
