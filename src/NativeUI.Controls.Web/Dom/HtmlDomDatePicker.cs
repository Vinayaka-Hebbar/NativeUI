using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="DatePicker"/> control with <c>data-open</c>, <c>data-closed</c>, and WAI-ARIA attributes.
/// </summary>
[SupportedOSPlatform("browser")]
public sealed class HtmlDomDatePicker : HtmlDomView
{
    private readonly DatePicker _picker;

    internal HtmlDomDatePicker(DatePicker picker, JSObject? element, string tagName)
        : base(picker, element, tagName)
    {
        _picker = picker;
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        UpdateAttributes();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (ReferenceEquals(args.Property, DatePicker.IsDropDownOpenProperty) ||
            ReferenceEquals(args.Property, DatePicker.RequiredProperty) ||
            ReferenceEquals(args.Property, UIElement.IsEffectivelyEnabledProperty))
        {
            UpdateAttributes();
        }
    }

    private void UpdateAttributes()
    {
        SetAttribute("data-open", _picker.GetAttribute("data-open"));
        SetAttribute("data-closed", _picker.GetAttribute("data-closed"));
        SetAttribute("aria-required", _picker.Required ? "true" : null);

        if (_picker.TriggerPart.Handler is HtmlDomElement trigger)
        {
            trigger.SetAttribute("aria-haspopup", "dialog");
            trigger.SetAttribute("aria-expanded", _picker.IsDropDownOpen ? "true" : "false");
        }
    }
}
