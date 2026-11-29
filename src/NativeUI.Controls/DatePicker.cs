using System.Globalization;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using Path = NativeUI.Controls.Shapes.Path;

namespace NativeUI.Controls;

/// <summary>
/// Combines a culture-formatted text field with a <see cref="Popover"/> hosting a <see cref="Calendar"/>.
/// </summary>
public class DatePicker : Control, IFormControl
{
    private Input _input = null!;
    private Button _trigger = null!;
    private Popover _popover = null!;
    private Calendar _calendar = null!;
    private DateOnly? _initialDate;
    private bool _syncing;

    /// <summary>
    /// Identifies the <see cref="SelectedDate"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DateOnly?> SelectedDateProperty =
        BindableProperty.Create<DatePicker, DateOnly?>(
            nameof(SelectedDate),
            defaultValue: null,
            propertyChanged: static (owner, _, value) => owner.OnSelectedDateChanged(value));

    /// <summary>
    /// Identifies the <see cref="MinDate"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DateOnly?> MinDateProperty =
        BindableProperty.Create<DatePicker, DateOnly?>(
            nameof(MinDate),
            defaultValue: null,
            propertyChanged: static (owner, _, value) => owner.OnMinDateChanged(value));

    /// <summary>
    /// Identifies the <see cref="MaxDate"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DateOnly?> MaxDateProperty =
        BindableProperty.Create<DatePicker, DateOnly?>(
            nameof(MaxDate),
            defaultValue: null,
            propertyChanged: static (owner, _, value) => owner.OnMaxDateChanged(value));

    /// <summary>
    /// Identifies the <see cref="Format"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string?> FormatProperty =
        BindableProperty.Create<DatePicker, string?>(
            nameof(Format),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.SyncInputText());

    /// <summary>
    /// Identifies the <see cref="Placeholder"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string?> PlaceholderProperty =
        BindableProperty.Create<DatePicker, string?>(
            nameof(Placeholder),
            defaultValue: null,
            propertyChanged: static (owner, _, value) => owner.OnPlaceholderChanged(value));

    /// <summary>
    /// Identifies the <see cref="IsDropDownOpen"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<bool> IsDropDownOpenProperty =
        BindableProperty.Create<DatePicker, bool>(
            nameof(IsDropDownOpen),
            defaultValue: false,
            propertyChanged: static (owner, _, isOpen) => owner.OnIsDropDownOpenChanged(isOpen));

    /// <summary>
    /// Identifies the <see cref="Required"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<bool> RequiredProperty =
        BindableProperty.Create<DatePicker, bool>(
            nameof(Required),
            defaultValue: false,
            propertyChanged: static (owner, _, _) => owner.CheckValidity());

    /// <summary>
    /// Identifies the <see cref="RequiredErrorMessage"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<string> RequiredErrorMessageProperty =
        BindableProperty.Create<DatePicker, string>(
            nameof(RequiredErrorMessage),
            defaultValue: "Select a date.",
            propertyChanged: static (owner, _, _) => owner.CheckValidity());

    static DatePicker()
    {
        FocusableProperty.OverrideMetadata<DatePicker>(false);
        WidthProperty.OverrideMetadata<DatePicker>(WidthValue.FitContent);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DatePicker"/> class.
    /// </summary>
    public DatePicker()
    {
        ValidityState.Update(this, this);
    }

    /// <inheritdoc />
    public override string TagName => "datepicker";

    /// <summary>
    /// Occurs after <see cref="SelectedDate"/> changes.
    /// </summary>
    public event EventHandler? SelectedDateChanged;

    /// <summary>
    /// Gets or sets the selected date.
    /// </summary>
    public DateOnly? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    /// <summary>
    /// Gets or sets the earliest selectable date.
    /// </summary>
    public DateOnly? MinDate
    {
        get => GetValue(MinDateProperty);
        set => SetValue(MinDateProperty, value);
    }

    /// <summary>
    /// Gets or sets the latest selectable date.
    /// </summary>
    public DateOnly? MaxDate
    {
        get => GetValue(MaxDateProperty);
        set => SetValue(MaxDateProperty, value);
    }

    /// <summary>
    /// Gets or sets the date format string, or <see langword="null"/> to use the current culture short date pattern.
    /// </summary>
    public string? Format
    {
        get => GetValue(FormatProperty);
        set => SetValue(FormatProperty, value);
    }

    /// <summary>
    /// Gets or sets the placeholder text shown in the input field.
    /// </summary>
    public string? Placeholder
    {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the calendar drop-down is open.
    /// </summary>
    public bool IsDropDownOpen
    {
        get => GetValue(IsDropDownOpenProperty);
        set => SetValue(IsDropDownOpenProperty, value);
    }

    /// <summary>
    /// Gets or sets whether a date selection is required.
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
    public bool WillValidate => IsEffectivelyEnabled;

    /// <inheritdoc />
    public ValidityState Validity => new()
    {
        ValueMissing = Required && SelectedDate is null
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

    internal Input InputPart => _input;

    internal Button TriggerPart => _trigger;

    internal Calendar CalendarPart => _calendar;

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
            _input.Focus();
        }

        return valid;
    }

    /// <inheritdoc />
    public void CaptureInitialValue()
    {
        _initialDate = SelectedDate;
    }

    /// <inheritdoc />
    public void Reset()
    {
        ValidityState.ResetInteraction(this);
        SelectedDate = _initialDate;
        CheckValidity();
    }

    /// <inheritdoc />
    public override string? GetAttribute(string name)
    {
        if (string.Equals(name, "data-open", StringComparison.Ordinal))
        {
            return IsDropDownOpen ? string.Empty : null;
        }

        if (string.Equals(name, "data-closed", StringComparison.Ordinal))
        {
            return IsDropDownOpen ? null : string.Empty;
        }

        return base.GetAttribute(name);
    }

    /// <inheritdoc />
    protected override void BuildTemplate()
    {
        StackPanel fieldRow = DefinePart("field", new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 0,
            Width = WidthValue.FitContent,
            Style = new Style { AlignItems = Alignment.Center }
        });
        _input = DefinePart("input", new Input());
        _input.PropertyChanged += OnInputPropertyChanged;

        Path icon = new()
        {
            Data = Icons.Calendar,
            Fill = null,
            Stroke = SvgCurrentColorBrush.Instance,
            StrokeThickness = 1.4,
            Stretch = Stretch.None,
            Width = 16,
            Height = 16
        };
        _trigger = DefinePart("trigger", new Button());
        _trigger.Children.Add(icon);
        _trigger.Click += OnTriggerClick;

        fieldRow.Children.Add(_trigger);
        fieldRow.Children.Add(_input);

        _calendar = DefinePart("calendar", new Calendar());
        _calendar.SelectedDatesChanged += OnCalendarSelectedDatesChanged;

        _popover = DefinePart("popup", new Popover
        {
            Content = _calendar,
            Align = Alignment.Start,
            SideOffset = 4
        });
        Children.Add(fieldRow);
        Children.Add(_popover);
        _popover.Target = fieldRow;
        _popover.Opened += (_, _) => SetDropDownOpen(true);
        _popover.Closed += (_, _) => SetDropDownOpen(false);
    }

    /// <inheritdoc />
    protected override void OnEffectiveEnabledChanged(bool isEnabled)
    {
        base.OnEffectiveEnabledChanged(isEnabled);
        if (!isEnabled && IsDropDownOpen)
        {
            IsDropDownOpen = false;
        }

        ValidityState.Update(this, this);
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(DataContextChangedEventArgs args)
    {
        base.OnDataContextChanged(args);
        CaptureInitialValue();
    }

    private void OnTriggerClick(object? sender, EventArgs args)
    {
        if (!IsEffectivelyEnabled)
        {
            return;
        }

        IsDropDownOpen = !IsDropDownOpen;
    }

    private void OnInputPropertyChanged(object? sender, BindablePropertyChangedEventArgs args)
    {
        if (_syncing || !ReferenceEquals(args.Property, Input.ValueProperty))
        {
            return;
        }

        string text = _input.Value ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            _syncing = true;
            try
            {
                SelectedDate = null;
            }
            finally
            {
                _syncing = false;
            }

            return;
        }

        if (TryParseDate(text, out DateOnly parsed) && IsWithinBounds(parsed))
        {
            _syncing = true;
            try
            {
                SelectedDate = parsed;
            }
            finally
            {
                _syncing = false;
            }
        }
    }

    private void OnCalendarSelectedDatesChanged(object? sender, EventArgs args)
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        try
        {
            SelectedDate = _calendar.SelectedDate;
            SyncInputText();
        }
        finally
        {
            _syncing = false;
        }

        IsDropDownOpen = false;
    }

    private void OnSelectedDateChanged(DateOnly? value)
    {
        CheckValidity();
        if (!_syncing)
        {
            SyncInputText();
        }

        bool wasSyncing = _syncing;
        _syncing = true;
        try
        {
            _calendar.SelectedDate = value;
        }
        finally
        {
            _syncing = wasSyncing;
        }

        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnMinDateChanged(DateOnly? value)
    {
        _calendar.MinDate = value;
        if (SelectedDate is DateOnly current && value is DateOnly min && current < min)
        {
            SelectedDate = min;
        }
    }

    private void OnMaxDateChanged(DateOnly? value)
    {
        _calendar.MaxDate = value;
        if (SelectedDate is DateOnly current && value is DateOnly max && current > max)
        {
            SelectedDate = max;
        }
    }

    private void OnPlaceholderChanged(string? value)
    {
        _input.Placeholder = value;
    }

    private void OnIsDropDownOpenChanged(bool isOpen)
    {
        _popover.IsOpen = isOpen;
        InvalidateStyle();
    }

    private void SetDropDownOpen(bool isOpen)
    {
        if (IsDropDownOpen != isOpen)
        {
            IsDropDownOpen = isOpen;
        }
    }

    private void SyncInputText()
    {
        _syncing = true;
        try
        {
            if (SelectedDate is DateOnly date)
            {
                CultureInfo culture = CultureInfo.CurrentCulture;
                string format = string.IsNullOrEmpty(Format) ? culture.DateTimeFormat.ShortDatePattern : Format;
                _input.Value = date.ToString(format, culture);
            }
            else
            {
                _input.Value = string.Empty;
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private bool TryParseDate(string text, out DateOnly parsed)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        if (!string.IsNullOrEmpty(Format))
        {
            return DateOnly.TryParseExact(text, Format, culture, DateTimeStyles.None, out parsed);
        }

        return DateOnly.TryParse(text, culture, DateTimeStyles.None, out parsed);
    }

    private bool IsWithinBounds(DateOnly date)
    {
        if (MinDate is DateOnly min && date < min)
        {
            return false;
        }

        if (MaxDate is DateOnly max && date > max)
        {
            return false;
        }

        return true;
    }
}
