using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="Textarea"/> with a native HTML <c>&lt;textarea&gt;</c> element.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(Textarea), "textarea")]
[HtmlAttribute(nameof(Textarea.Value), "value")]
[HtmlAttribute(nameof(Textarea.Placeholder), "placeholder")]
[HtmlAttribute(nameof(Textarea.Rows), "rows")]
public sealed class HtmlDomTextarea : HtmlDomElement
{
    private readonly Textarea _textarea;
    private JSObject? _events;
    private Label? _label;

    internal HtmlDomTextarea(Textarea textarea, JSObject? element)
        : base(textarea, element, "textarea")
    {
        _textarea = textarea;
    }

    internal void OnBrowserInput(string value)
    {
        if (!IsDisposed && _textarea.IsEffectivelyEnabled && !_textarea.IsReadOnly)
        {
            ValidityState.MarkUserInteraction(_textarea);
            _textarea.Value = value;
        }
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        if (Element is JSObject element)
        {
            _events = DomInterop.ObserveInput(element, OnBrowserInput);
        }

        UpdateValue();
        UpdatePlaceholder();
        UpdateRows();
        UpdateWrapping();
        UpdateReadOnly();
        UpdateConstraints();
        UpdateEnabledState();
        HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        HtmlValidation.UpdateValidation(this, _textarea);
    }

    /// <inheritdoc />
    protected override void OnDisposing()
    {
        HtmlLabeledBy.ClearLabeledBy(ref _label, OnLabelPropertyChanged);
        using JSObject? events = _events;
        _events = null;
        if (events is not null)
        {
            DomInterop.UnobserveInput(events);
        }

        base.OnDisposing();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(BindablePropertyChangedEventArgs args)
    {
        base.OnPropertyChanged(args);
        if (ReferenceEquals(args.Property, Textarea.ValueProperty))
        {
            UpdateValue();
        }
        else if (ReferenceEquals(args.Property, Textarea.PlaceholderProperty))
        {
            UpdatePlaceholder();
        }
        else if (ReferenceEquals(args.Property, Textarea.RowsProperty))
        {
            UpdateRows();
        }
        else if (ReferenceEquals(args.Property, Textarea.TextWrappingProperty))
        {
            UpdateWrapping();
        }
        else if (ReferenceEquals(args.Property, Textarea.RequiredProperty))
        {
            UpdateConstraints();
        }
        else if (ReferenceEquals(args.Property, Textarea.IsReadOnlyProperty))
        {
            UpdateReadOnly();
        }
        else if (ReferenceEquals(args.Property, UIElement.IsEffectivelyEnabledProperty))
        {
            UpdateEnabledState();
        }
        else if (ReferenceEquals(args.Property, Label.LabeledByProperty))
        {
            HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        }
        else if (HtmlValidation.IsValidationProperty(args.Property))
        {
            HtmlValidation.UpdateValidation(this, _textarea);
        }
    }

    private void OnLabelPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (ReferenceEquals(args.Property, UIElement.IdProperty))
        {
            HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        }
    }

    private void UpdateValue()
    {
        string value = _textarea.Value ?? string.Empty;
        if (Element is JSObject element && DomInterop.GetValue(element) != value)
        {
            DomInterop.SetValue(element, value);
        }
    }

    private void UpdatePlaceholder()
    {
        SetAttribute("placeholder", _textarea.Placeholder);
    }

    private void UpdateRows()
    {
        SetAttribute("rows", Math.Max(1, _textarea.Rows).ToString(CultureInfo.InvariantCulture));
    }

    private void UpdateWrapping()
    {
        SetAttribute("wrap", _textarea.TextWrapping == TextWrapping.NoWrap ? "off" : "soft");
    }

    private void UpdateConstraints()
    {
        SetAttribute("required", _textarea.Required ? string.Empty : null);
        SetAttribute("aria-required", _textarea.Required ? "true" : null);
    }

    private void UpdateReadOnly()
    {
        SetAttribute("readonly", _textarea.IsReadOnly ? "readonly" : null);
    }

    private void UpdateEnabledState()
    {
        SetAttribute("disabled", _textarea.IsEffectivelyEnabled ? null : "disabled");
    }
}
