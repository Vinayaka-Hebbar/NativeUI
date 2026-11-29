using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes an <see cref="Input"/> with a native HTML <c>&lt;input type="text"&gt;</c> element.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(Input), "input", IsVoid = true)]
[HtmlAttribute(nameof(Input.Value), "value")]
[HtmlAttribute(nameof(Input.Placeholder), "placeholder")]
public sealed class HtmlDomInput : HtmlDomElement
{
    private readonly Input _input;
    private JSObject? _events;
    private Label? _label;

    internal HtmlDomInput(Input input, JSObject? element)
        : base(input, element, "input")
    {
        _input = input;
    }

    /// <summary>
    /// Applies an edit reported by the browser.
    /// </summary>
    internal void OnBrowserInput(string value)
    {
        if (!IsDisposed && _input.IsEffectivelyEnabled && !_input.IsReadOnly)
        {
            ValidityState.MarkUserInteraction(_input);
            _input.Value = value;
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

        SetAttribute("type", "text");
        UpdateValue();
        UpdatePlaceholder();
        UpdateReadOnly();
        UpdateConstraints();
        UpdateEnabledState();
        HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        HtmlValidation.UpdateValidation(this, _input);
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
        if (ReferenceEquals(args.Property, Input.ValueProperty))
        {
            UpdateValue();
        }
        else if (ReferenceEquals(args.Property, Input.PlaceholderProperty))
        {
            UpdatePlaceholder();
        }
        else if (ReferenceEquals(args.Property, Input.RequiredProperty))
        {
            UpdateConstraints();
        }
        else if (ReferenceEquals(args.Property, Input.IsReadOnlyProperty))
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
            HtmlValidation.UpdateValidation(this, _input);
        }
    }

    private void OnLabelPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (ReferenceEquals(args.Property, UIElement.IdProperty))
        {
            HtmlLabeledBy.UpdateLabeledBy(this, ref _label, OnLabelPropertyChanged);
        }
    }

    /// <summary>
    /// Writes only a differing value, because assigning the DOM property moves the caret and cancels IME composition.
    /// </summary>
    private void UpdateValue()
    {
        string value = _input.Value ?? string.Empty;
        if (Element is JSObject element && DomInterop.GetValue(element) != value)
        {
            DomInterop.SetValue(element, value);
        }
    }

    private void UpdateConstraints()
    {
        SetAttribute("required", _input.Required ? string.Empty : null);
        SetAttribute("aria-required", _input.Required ? "true" : null);
    }

    private void UpdatePlaceholder()
    {
        SetAttribute("placeholder", _input.Placeholder);
    }

    private void UpdateReadOnly()
    {
        SetAttribute("readonly", _input.IsReadOnly ? "readonly" : null);
    }

    private void UpdateEnabledState()
    {
        SetAttribute("disabled", _input.IsEffectivelyEnabled ? null : "disabled");
    }
}
