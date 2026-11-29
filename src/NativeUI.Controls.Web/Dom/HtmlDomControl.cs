using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="Control"/> that has no equivalent HTML element with an autonomous custom element. The
/// element exposes the control's ARIA role and disabled state. <see cref="HtmlDomElement"/> writes its <c>tabindex</c>.
/// </summary>
[SupportedOSPlatform("browser")]
public abstract class HtmlDomControl : HtmlDomView
{
    private Label? _label;

    internal HtmlDomControl(Control control, JSObject? element, string tagName)
        : base(control, element, tagName)
    {
    }

    /// <summary>
    /// Gets the ARIA role of the element.
    /// </summary>
    protected abstract string Role { get; }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        SetAttribute("role", Role);
        UpdateEnabledState();
        HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        if (Source is IFormControl control)
        {
            HtmlValidation.UpdateValidation(this, control);
        }
    }

    /// <inheritdoc />
    protected override void OnDisposing()
    {
        HtmlLabeledBy.ClearLabeledBy(ref _label, OnLabelPropertyChanged);
        base.OnDisposing();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (ReferenceEquals(args.Property, UIElement.IsEffectivelyEnabledProperty))
        {
            UpdateEnabledState();
        }
        else if (ReferenceEquals(args.Property, Label.LabeledByProperty))
        {
            HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        }
        else if (Source is IFormControl control && HtmlValidation.IsValidationProperty(args.Property))
        {
            HtmlValidation.UpdateValidation(this, control);
        }
    }

    private void OnLabelPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (ReferenceEquals(args.Property, UIElement.IdProperty))
        {
            HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        }
    }

    private void UpdateEnabledState()
    {
        SetAttribute("aria-disabled", Source.IsEffectivelyEnabled ? null : "true");
    }
}
