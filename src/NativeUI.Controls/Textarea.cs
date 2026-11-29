using NativeUI.Core;
using NativeUI.Layout;

namespace NativeUI.Controls;

/// <summary>
/// A multi-line text field edited by a platform control: <c>NSTextView</c> on macOS and <c>&lt;textarea&gt;</c> on Web,
/// which own the caret, selection, scrolling, IME, and clipboard.
/// </summary>
public class Textarea : UIElement, IFormControl, ITextSource, ITextInput
{
    private const string LineMeasureText = "Mg";
    private string _initialValue = string.Empty;

    static Textarea()
    {
        FocusableProperty.OverrideMetadata<Textarea>(true);
    }

    /// <summary>
    /// Initializes a multi-line text input with its initial validity state.
    /// </summary>
    public Textarea()
    {
        ValidityState.Update(this, this);
    }

    /// <summary>
    /// Identifies the <see cref="Value"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string> ValueProperty =
        BindableProperty.Create<Textarea, string>(
            nameof(Value),
            defaultValue: string.Empty,
            propertyChanged: static (owner, _, _) => owner.CheckValidity());

    /// <summary>
    /// Identifies the <see cref="Placeholder"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string?> PlaceholderProperty =
        BindableProperty.Create<Textarea, string?>(
            nameof(Placeholder),
            defaultValue: null);

    /// <summary>
    /// Identifies the <see cref="IsReadOnly"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<bool> IsReadOnlyProperty =
        BindableProperty.Create<Textarea, bool>(
            nameof(IsReadOnly),
            defaultValue: false,
            propertyChanged: static (owner, _, _) => owner.CheckValidity());

    /// <summary>
    /// Identifies the <see cref="Rows"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<int> RowsProperty =
        BindableProperty.Create<Textarea, int>(
            nameof(Rows),
            defaultValue: 3,
            propertyChanged: static (owner, _, _) => owner.InvalidateMeasure());

    /// <summary>
    /// Identifies the <see cref="AcceptsTab"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<bool> AcceptsTabProperty =
        BindableProperty.Create<Textarea, bool>(
            nameof(AcceptsTab),
            defaultValue: false);

    /// <summary>
    /// Identifies the <see cref="TextWrapping"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<TextWrapping> TextWrappingProperty =
        BindableProperty.Create<Textarea, TextWrapping>(
            nameof(TextWrapping),
            defaultValue: TextWrapping.Wrap);

    /// <summary>
    /// Identifies the required-value constraint.
    /// </summary>
    public static readonly BindableProperty<bool> RequiredProperty =
        BindableProperty.Create<Textarea, bool>(
            nameof(Required),
            propertyChanged: static (owner, _, _) => owner.CheckValidity());

    /// <summary>
    /// Identifies the localizable required-value error message.
    /// </summary>
    public static readonly BindableProperty<string> RequiredErrorMessageProperty =
        BindableProperty.Create<Textarea, string>(
            nameof(RequiredErrorMessage),
            defaultValue: "A value is required.",
            propertyChanged: static (owner, _, _) => owner.CheckValidity());

    /// <inheritdoc />
    public override string TagName => "textarea";

    /// <inheritdoc />
    internal override bool AcceptsTextInput => true;

    /// <summary>
    /// Gets or sets the text in the field.
    /// </summary>
    public string Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>
    /// Gets or sets the hint shown while <see cref="Value"/> is empty.
    /// </summary>
    public string? Placeholder
    {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the user can select and copy text without editing it.
    /// </summary>
    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>
    /// Gets or sets the preferred visible number of text lines.
    /// </summary>
    public int Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, Math.Max(1, value));
    }

    /// <summary>
    /// Gets or sets whether pressing Tab inserts a tab character instead of moving focus.
    /// </summary>
    public bool AcceptsTab
    {
        get => GetValue(AcceptsTabProperty);
        set => SetValue(AcceptsTabProperty, value);
    }

    /// <summary>
    /// Gets or sets how lines wrap at the right edge of the control.
    /// </summary>
    public TextWrapping TextWrapping
    {
        get => GetValue(TextWrappingProperty);
        set => SetValue(TextWrappingProperty, value);
    }

    /// <summary>
    /// Gets or sets whether a nonempty value is required.
    /// </summary>
    public bool Required
    {
        get => GetValue(RequiredProperty);
        set => SetValue(RequiredProperty, value);
    }

    /// <summary>
    /// Gets or sets the application-localizable required error message.
    /// </summary>
    public string RequiredErrorMessage
    {
        get => GetValue(RequiredErrorMessageProperty);
        set => SetValue(RequiredErrorMessageProperty, value);
    }

    /// <inheritdoc />
    public bool WillValidate => IsEffectivelyEnabled && !IsReadOnly;

    /// <inheritdoc />
    public ValidityState Validity => new()
    {
        ValueMissing = Required && !IsReadOnly && string.IsNullOrEmpty(Value)
    };

    /// <inheritdoc />
    public string ValidationMessage
    {
        get
        {
            if (!WillValidate)
            {
                return string.Empty;
            }

            ValidationError? error = Validation.GetErrors(this).FirstOrDefault();
            if (error is not null)
            {
                return error.ErrorMessage;
            }

            return Validity.ValueMissing ? RequiredErrorMessage : string.Empty;
        }
    }

    /// <inheritdoc />
    public bool CheckValidity()
    {
        ValidateBindings();
        ValidityState.Update(this, this);
        return ValidityState.IsEffectivelyValid(this, this);
    }

    /// <inheritdoc />
    public bool ReportValidity()
    {
        ValidityState.MarkUserInteraction(this);
        bool valid = CheckValidity();
        if (!valid)
        {
            Focus();
        }

        return valid;
    }

    /// <inheritdoc />
    public void CaptureInitialValue() => _initialValue = Value;

    /// <inheritdoc />
    public void Reset()
    {
        ValidityState.ResetInteraction(this);
        Value = _initialValue;
        CheckValidity();
    }

    /// <inheritdoc />
    protected override void OnEffectiveEnabledChanged(bool isEnabled)
    {
        base.OnEffectiveEnabledChanged(isEnabled);
        ValidityState.Update(this, this);
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(DataContextChangedEventArgs args)
    {
        base.OnDataContextChanged(args);
        CaptureInitialValue();
    }

    string? ITextSource.Text => string.Join('\n', Enumerable.Repeat(LineMeasureText, Math.Max(1, Rows)));
}
