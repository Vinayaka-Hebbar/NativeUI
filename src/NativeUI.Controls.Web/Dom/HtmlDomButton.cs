using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="Button"/> with a native HTML <c>&lt;button&gt;</c> element.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(Button), "button")]
[HtmlContent(nameof(Button.Text))]
[HtmlAttribute(nameof(Button.Type), "type", Formatter = typeof(ButtonTypeFormatter))]
[HtmlAttribute(nameof(UIElement.IsEffectivelyEnabled), "disabled", When = false, Value = "disabled")]
[HtmlAttribute(nameof(UIElement.IsEffectivelyEnabled), "aria-disabled", When = false, Value = "true")]
public sealed partial class HtmlDomButton : HtmlDomView
{
    private readonly Button _button;

    internal HtmlDomButton(Button button, JSObject? element)
        : base(button, element, "button")
    {
        _button = button;
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        UpdateText();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (ReferenceEquals(args.Property, Button.TextProperty))
        {
            UpdateText();
        }
    }

    private void UpdateText()
    {
        SetAttribute("aria-label", _button.Children.Count > 0 ? _button.Text : null);
        if (_button.Children.Count == 0)
        {
            SetTextContent(_button.Text ?? string.Empty);
        }
    }
}
