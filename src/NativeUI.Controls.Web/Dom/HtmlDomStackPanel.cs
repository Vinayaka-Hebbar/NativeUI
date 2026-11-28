using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;
using NativeUI.Layout;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="StackPanel"/> with a flexbox element.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(StackPanel), "div")]
[HtmlAttribute(nameof(StackPanel.Orientation), "data-orientation", Formatter = typeof(OrientationFormatter))]
[CssProperty(nameof(StackPanel.Orientation), "flex-direction", Formatter = typeof(FlexDirectionFormatter))]
[CssProperty(nameof(StackPanel.Spacing), "gap", Formatter = typeof(PositivePixelFormatter))]
public sealed partial class HtmlDomStackPanel : HtmlDomView
{
    private readonly StackPanel _panel;

    internal HtmlDomStackPanel(StackPanel panel, JSObject? element)
        : base(panel, element)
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
        if (_panel is RadioGroup)
        {
            SetAttribute("role", "radiogroup");
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (ReferenceEquals(args.Property, StackPanel.OrientationProperty) ||
            ReferenceEquals(args.Property, StackPanel.HorizontalAlignmentProperty) ||
            ReferenceEquals(args.Property, RadioGroup.RequiredProperty))
        {
            UpdateStack();
        }
    }

    private void UpdateStack()
    {
        bool isHorizontal = _panel.Orientation == Orientation.Horizontal;
        if (_panel is RadioGroup group)
        {
            SetAttribute("aria-orientation", isHorizontal ? "horizontal" : "vertical");
            SetAttribute("aria-required", group.Required ? "true" : null);
        }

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
