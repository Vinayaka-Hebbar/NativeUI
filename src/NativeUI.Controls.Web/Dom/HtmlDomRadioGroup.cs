using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;
using NativeUI.Layout;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="RadioGroup"/> with a <c>radiogroup</c> element.
/// </summary>
[SupportedOSPlatform("browser")]
public sealed class HtmlDomRadioGroup : HtmlDomStackPanel
{
    private readonly RadioGroup _group;
    private Label? _label;

    internal HtmlDomRadioGroup(RadioGroup group, JSObject? element)
        : base(group, element)
    {
        _group = group;
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        SetAttribute("role", "radiogroup");
        UpdateRadioGroup();
        HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        HtmlValidation.UpdateValidation(this, _group);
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
        if (ReferenceEquals(args.Property, StackPanel.OrientationProperty) ||
            ReferenceEquals(args.Property, RadioGroup.RequiredProperty))
        {
            UpdateRadioGroup();
        }
        else if (ReferenceEquals(args.Property, Label.LabeledByProperty))
        {
            HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        }
        else if (HtmlValidation.IsValidationProperty(args.Property))
        {
            HtmlValidation.UpdateValidation(this, _group);
        }
    }

    private void OnLabelPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (ReferenceEquals(args.Property, UIElement.IdProperty))
        {
            HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        }
    }

    private void UpdateRadioGroup()
    {
        SetAttribute("aria-orientation", _group.Orientation == Orientation.Horizontal ? "horizontal" : "vertical");
        SetAttribute("aria-required", _group.Required ? "true" : null);
    }
}
