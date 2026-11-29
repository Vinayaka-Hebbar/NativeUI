using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;
using NativeUI.Layout;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="StackPanel"/> with a flexbox element.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(StackPanel), "nui-stackpanel")]
[HtmlAttribute(nameof(StackPanel.Orientation), "data-orientation", Formatter = typeof(OrientationFormatter))]
[CssCustomProperty(nameof(StackPanel.Spacing), "--gap", Formatter = typeof(PositivePixelFormatter))]
public partial class HtmlDomStackPanel : HtmlDomView
{
    private readonly StackPanel _panel;

    internal HtmlDomStackPanel(StackPanel panel, JSObject? element)
        : base(panel, element, "nui-stackpanel")
    {
        _panel = panel;
    }

    /// <inheritdoc />
    protected override string? VisibleDisplay => "flex";

    /// <inheritdoc />
    protected override void Initialize()
    {
        UpdateStack();
        base.Initialize();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (ReferenceEquals(args.Property, StackPanel.OrientationProperty) ||
            ReferenceEquals(args.Property, StackPanel.HorizontalAlignmentProperty))
        {
            UpdateStack();
        }
    }

    private void UpdateStack()
    {
        bool isHorizontal = _panel.Orientation == Orientation.Horizontal;
        SetStyleProperty("justify-content", isHorizontal ? GetJustifyContent(_panel.HorizontalAlignment) : null);
    }

    private static string GetJustifyContent(Alignment alignment)
    {
        return alignment switch
        {
            Alignment.End => "flex-end",
            Alignment.Center => "center",
            _ => "flex-start"
        };
    }
}
