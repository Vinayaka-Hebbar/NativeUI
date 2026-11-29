using System.Globalization;
using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using Path = NativeUI.Controls.Shapes.Path;

namespace NativeUI.Controls;

/// <summary>
/// Presents a monthly calendar grid for selecting single dates, multiple dates, or date ranges.
/// </summary>
public class Calendar : Control
{
    private const int Columns = 7;
    private const int WeekRows = 6;
    private const int TotalDayCells = Columns * WeekRows;

    private readonly Text[] _weekdayLabels = new Text[Columns];
    private readonly CalendarDayCell[] _dayCells = new CalendarDayCell[TotalDayCells];
    private Text _header = null!;
    private Button _previousButton = null!;
    private Button _nextButton = null!;
    private Grid _grid = null!;
    private DateOnly? _rangeAnchor;
    private bool _syncingSelection;

    /// <summary>
    /// Identifies the <see cref="SelectedDate"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DateOnly?> SelectedDateProperty =
        BindableProperty.Create<Calendar, DateOnly?>(
            nameof(SelectedDate),
            defaultValue: null,
            propertyChanged: static (owner, _, value) => owner.OnSelectedDateChanged(value));

    /// <summary>
    /// Identifies the <see cref="SelectedDates"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<IReadOnlyList<DateOnly>> SelectedDatesProperty =
        BindableProperty.Create<Calendar, IReadOnlyList<DateOnly>>(
            nameof(SelectedDates),
            defaultValue: [],
            propertyChanged: static (owner, _, value) => owner.OnSelectedDatesChanged(value));

    /// <summary>
    /// Identifies the <see cref="SelectionMode"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<CalendarSelectionMode> SelectionModeProperty =
        BindableProperty.Create<Calendar, CalendarSelectionMode>(
            nameof(SelectionMode),
            defaultValue: CalendarSelectionMode.Single,
            propertyChanged: static (owner, _, _) => owner.OnSelectionModeChanged());

    /// <summary>
    /// Identifies the <see cref="DisplayMonth"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DateOnly> DisplayMonthProperty =
        BindableProperty.Create<Calendar, DateOnly>(
            nameof(DisplayMonth),
            defaultValue: GetCurrentMonth(),
            propertyChanged: static (owner, _, _) => owner.UpdateCalendarGrid());

    /// <summary>
    /// Identifies the <see cref="MinDate"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DateOnly?> MinDateProperty =
        BindableProperty.Create<Calendar, DateOnly?>(
            nameof(MinDate),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.UpdateCalendarGrid());

    /// <summary>
    /// Identifies the <see cref="MaxDate"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DateOnly?> MaxDateProperty =
        BindableProperty.Create<Calendar, DateOnly?>(
            nameof(MaxDate),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.UpdateCalendarGrid());

    /// <summary>
    /// Identifies the <see cref="FirstDayOfWeek"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<DayOfWeek?> FirstDayOfWeekProperty =
        BindableProperty.Create<Calendar, DayOfWeek?>(
            nameof(FirstDayOfWeek),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.UpdateCalendarGrid());

    /// <summary>
    /// Identifies the <see cref="IsDateDisabled"/> bindable property.
    /// </summary>
    public static readonly BindableProperty<Func<DateOnly, bool>?> IsDateDisabledProperty =
        BindableProperty.Create<Calendar, Func<DateOnly, bool>?>(
            nameof(IsDateDisabled),
            defaultValue: null,
            propertyChanged: static (owner, _, _) => owner.UpdateCalendarGrid());

    static Calendar()
    {
        FocusableProperty.OverrideMetadata<Calendar>(false);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Calendar"/> class.
    /// </summary>
    public Calendar()
    {
        KeyDown += OnCalendarKeyDown;
        UpdateCalendarGrid();
    }

    /// <inheritdoc />
    public override string TagName => "calendar";

    /// <summary>
    /// Occurs after <see cref="SelectedDate"/> or <see cref="SelectedDates"/> changes.
    /// </summary>
    public event EventHandler? SelectedDatesChanged;

    /// <summary>
    /// Gets or sets the primary selected date.
    /// </summary>
    public DateOnly? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    /// <summary>
    /// Gets or sets the selected dates.
    /// </summary>
    public IReadOnlyList<DateOnly> SelectedDates
    {
        get => GetValue(SelectedDatesProperty);
        set => SetValue(SelectedDatesProperty, value);
    }

    /// <summary>
    /// Gets or sets how dates are selected.
    /// </summary>
    public CalendarSelectionMode SelectionMode
    {
        get => GetValue(SelectionModeProperty);
        set => SetValue(SelectionModeProperty, value);
    }

    /// <summary>
    /// Gets or sets the first day of the month currently displayed.
    /// </summary>
    public DateOnly DisplayMonth
    {
        get => GetValue(DisplayMonthProperty);
        set => SetValue(DisplayMonthProperty, new DateOnly(value.Year, value.Month, 1));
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
    /// Gets or sets the first day of the week shown in the grid, or <see langword="null"/> to use the current culture.
    /// </summary>
    public DayOfWeek? FirstDayOfWeek
    {
        get => GetValue(FirstDayOfWeekProperty);
        set => SetValue(FirstDayOfWeekProperty, value);
    }

    /// <summary>
    /// Gets or sets a predicate that determines whether a date is disabled.
    /// </summary>
    public Func<DateOnly, bool>? IsDateDisabled
    {
        get => GetValue(IsDateDisabledProperty);
        set => SetValue(IsDateDisabledProperty, value);
    }

    internal Grid GridPart => _grid;

    internal IReadOnlyList<CalendarDayCell> DayCells => _dayCells;

    internal event EventHandler? GridUpdated;

    /// <summary>
    /// Moves <see cref="DisplayMonth"/> by <paramref name="months"/>.
    /// </summary>
    public void MoveMonth(int months)
    {
        DisplayMonth = DisplayMonth.AddMonths(months);
    }

    /// <inheritdoc />
    protected override void BuildTemplate()
    {
        StackPanel root = new() { Orientation = Orientation.Vertical, Spacing = 8 };

        Grid headerBar = new()
        {
            Columns = [GridLength.Auto, GridLength.Star(), GridLength.Auto],
            Rows = [GridLength.Auto]
        };

        _previousButton = DefinePart("previous", new Button());
        _previousButton.Children.Add(new Path
        {
            Data = Icons.ChevronLeft,
            Fill = SvgCurrentColorBrush.Instance,
            Stretch = Stretch.None,
            Width = 16,
            Height = 16
        });
        _previousButton.Click += (_, _) => MoveMonth(-1);
        Grid.SetColumn(_previousButton, 0);

        _header = DefinePart("header", new Text
        {
            IsTextSelectionEnabled = false,
            Style = new Style { TextAlign = TextAlign.Center }
        });
        Grid.SetColumn(_header, 1);

        _nextButton = DefinePart("next", new Button());
        _nextButton.Children.Add(new Path
        {
            Data = Icons.ChevronRight,
            Fill = SvgCurrentColorBrush.Instance,
            Stretch = Stretch.None,
            Width = 16,
            Height = 16
        });
        _nextButton.Click += (_, _) => MoveMonth(1);
        Grid.SetColumn(_nextButton, 2);

        headerBar.Children.Add(_previousButton);
        headerBar.Children.Add(_header);
        headerBar.Children.Add(_nextButton);

        GridLength[] colDefs = new GridLength[Columns];
        for (int c = 0; c < Columns; c++)
        {
            colDefs[c] = GridLength.Star();
        }

        GridLength[] rowDefs = new GridLength[WeekRows + 1];
        for (int r = 0; r < rowDefs.Length; r++)
        {
            rowDefs[r] = GridLength.Auto;
        }

        _grid = DefinePart("grid", new Grid
        {
            Columns = colDefs,
            Rows = rowDefs
        });

        for (int c = 0; c < Columns; c++)
        {
            Text weekday = new()
            {
                IsTextSelectionEnabled = false,
                Style = new Style { TextAlign = TextAlign.Center }
            };
            Grid.SetRow(weekday, 0);
            Grid.SetColumn(weekday, c);
            _weekdayLabels[c] = weekday;
            _grid.Children.Add(weekday);
        }

        for (int index = 0; index < TotalDayCells; index++)
        {
            int row = (index / Columns) + 1;
            int col = index % Columns;
            CalendarDayCell cell = DefinePart("day", new CalendarDayCell(this));
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            _dayCells[index] = cell;
            _grid.Children.Add(cell);
        }

        root.Children.Add(headerBar);
        root.Children.Add(_grid);
        Children.Add(root);
    }

    internal override string? GetTemplateChildAttribute(UIElement child, string name)
    {
        if (child is CalendarDayCell cell)
        {
            if (string.Equals(name, "data-today", StringComparison.Ordinal))
            {
                return cell.IsToday ? string.Empty : null;
            }

            if (string.Equals(name, "data-outside-month", StringComparison.Ordinal))
            {
                return cell.IsOutsideMonth ? string.Empty : null;
            }
        }

        return base.GetTemplateChildAttribute(child, name);
    }

    internal void SelectDay(DateOnly date)
    {
        if (IsDisabled(date))
        {
            return;
        }

        switch (SelectionMode)
        {
            case CalendarSelectionMode.Single:
                _rangeAnchor = null;
                _syncingSelection = true;
                try
                {
                    SelectedDate = date;
                    SelectedDates = [date];
                }
                finally
                {
                    _syncingSelection = false;
                }

                NotifySelectionChanged();
                break;

            case CalendarSelectionMode.Multiple:
                _rangeAnchor = null;
                List<DateOnly> next = [.. SelectedDates];
                int existingIndex = next.IndexOf(date);
                if (existingIndex >= 0)
                {
                    next.RemoveAt(existingIndex);
                }
                else
                {
                    next.Add(date);
                }

                _syncingSelection = true;
                try
                {
                    SelectedDates = next;
                    SelectedDate = next.Count > 0 ? next[^1] : null;
                }
                finally
                {
                    _syncingSelection = false;
                }

                NotifySelectionChanged();
                break;

            case CalendarSelectionMode.Range:
                List<DateOnly> range = [];
                if (_rangeAnchor is not DateOnly anchor || SelectedDates.Count > 1)
                {
                    _rangeAnchor = date;
                    range.Add(date);
                }
                else
                {
                    DateOnly start = anchor <= date ? anchor : date;
                    DateOnly end = anchor <= date ? date : anchor;
                    for (DateOnly current = start; current <= end; current = current.AddDays(1))
                    {
                        if (!IsDisabled(current))
                        {
                            range.Add(current);
                        }
                    }

                    _rangeAnchor = null;
                }

                _syncingSelection = true;
                try
                {
                    SelectedDates = range;
                    SelectedDate = range.Count > 0 ? range[0] : null;
                }
                finally
                {
                    _syncingSelection = false;
                }

                NotifySelectionChanged();
                break;
        }
    }

    private void OnSelectedDateChanged(DateOnly? value)
    {
        if (_syncingSelection)
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            SelectedDates = value is DateOnly date ? [date] : [];
            if (value is DateOnly selected)
            {
                DisplayMonth = new DateOnly(selected.Year, selected.Month, 1);
            }
        }
        finally
        {
            _syncingSelection = false;
        }

        NotifySelectionChanged();
    }

    private void OnSelectedDatesChanged(IReadOnlyList<DateOnly> value)
    {
        if (_syncingSelection)
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            SelectedDate = value.Count > 0 ? value[0] : null;
        }
        finally
        {
            _syncingSelection = false;
        }

        NotifySelectionChanged();
    }

    private void OnSelectionModeChanged()
    {
        _rangeAnchor = null;
        if (SelectionMode == CalendarSelectionMode.Single && SelectedDates.Count > 1)
        {
            DateOnly? first = SelectedDates[0];
            _syncingSelection = true;
            try
            {
                SelectedDate = first;
                SelectedDates = first is DateOnly date ? [date] : [];
            }
            finally
            {
                _syncingSelection = false;
            }

            NotifySelectionChanged();
        }
    }

    private void NotifySelectionChanged()
    {
        UpdateDayCellStates();
        SelectedDatesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateCalendarGrid()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        DateOnly monthStart = DisplayMonth;
        _header.Value = monthStart.ToString("MMMM yyyy", culture);

        DayOfWeek firstDay = FirstDayOfWeek ?? culture.DateTimeFormat.FirstDayOfWeek;
        string[] dayNames = culture.DateTimeFormat.AbbreviatedDayNames;
        for (int c = 0; c < Columns; c++)
        {
            int dayIndex = ((int)firstDay + c) % Columns;
            _weekdayLabels[c].Value = dayNames[dayIndex];
        }

        int leadingDays = ((int)monthStart.DayOfWeek - (int)firstDay + Columns) % Columns;
        DateOnly gridStart = monthStart.AddDays(-leadingDays);
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);

        for (int i = 0; i < TotalDayCells; i++)
        {
            DateOnly date = gridStart.AddDays(i);
            bool outside = date.Month != monthStart.Month || date.Year != monthStart.Year;
            bool isToday = date == today;
            bool disabled = IsDisabled(date);
            bool selected = IsSelected(date);
            _dayCells[i].Update(date, isToday, outside, disabled, selected);
        }

        GridUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateDayCellStates()
    {
        for (int i = 0; i < _dayCells.Length; i++)
        {
            CalendarDayCell cell = _dayCells[i];
            cell.UpdateSelection(IsSelected(cell.Date));
        }
    }

    private bool IsSelected(DateOnly date)
    {
        IReadOnlyList<DateOnly> selected = SelectedDates;
        for (int i = 0; i < selected.Count; i++)
        {
            if (selected[i] == date)
            {
                return true;
            }
        }

        return SelectedDate == date;
    }

    private bool IsDisabled(DateOnly date)
    {
        if (MinDate is DateOnly min && date < min)
        {
            return true;
        }

        if (MaxDate is DateOnly max && date > max)
        {
            return true;
        }

        return IsDateDisabled?.Invoke(date) == true;
    }

    private void OnCalendarKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Handled || args.Source is not CalendarDayCell cell)
        {
            return;
        }

        DateOnly current = cell.Date;
        DateOnly? targetDate = args.Key switch
        {
            Key.ArrowLeft => current.AddDays(-1),
            Key.ArrowRight => current.AddDays(1),
            Key.ArrowUp => current.AddDays(-Columns),
            Key.ArrowDown => current.AddDays(Columns),
            Key.PageUp => current.AddMonths(-1),
            Key.PageDown => current.AddMonths(1),
            Key.Home => new DateOnly(DisplayMonth.Year, DisplayMonth.Month, 1),
            Key.End => new DateOnly(DisplayMonth.Year, DisplayMonth.Month, DateTime.DaysInMonth(DisplayMonth.Year, DisplayMonth.Month)),
            _ => null
        };

        if (targetDate is not DateOnly next)
        {
            return;
        }

        if (next.Month != DisplayMonth.Month || next.Year != DisplayMonth.Year)
        {
            DisplayMonth = new DateOnly(next.Year, next.Month, 1);
        }

        FocusDate(next);
        args.Handled = true;
    }

    private void FocusDate(DateOnly date)
    {
        for (int i = 0; i < _dayCells.Length; i++)
        {
            if (_dayCells[i].Date == date && _dayCells[i].IsEnabled)
            {
                _dayCells[i].Focus(FocusState.Keyboard);
                return;
            }
        }
    }

    private static DateOnly GetCurrentMonth()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        return new DateOnly(today.Year, today.Month, 1);
    }

    internal sealed class CalendarDayCell : View
    {
        private readonly Calendar _owner;
        private readonly Text _label;

        public CalendarDayCell(Calendar owner)
        {
            _owner = owner;
            Focusable = true;
            _label = new Text
            {
                IsTextSelectionEnabled = false,
                Style = new Style { TextAlign = TextAlign.Center }
            };
            Children.Add(_label);

            PointerPressed += OnCellPointerPressed;
            KeyDown += OnCellKeyDown;
        }

        public DateOnly Date { get; private set; }

        public bool IsToday { get; private set; }

        public bool IsOutsideMonth { get; private set; }

        public bool IsSelected { get; private set; }

        public void Update(DateOnly date, bool isToday, bool isOutsideMonth, bool isDisabled, bool isSelected)
        {
            Date = date;
            IsToday = isToday;
            IsOutsideMonth = isOutsideMonth;
            _label.Value = date.Day.ToString(CultureInfo.CurrentCulture);
            IsEnabled = !isDisabled;
            UpdateSelection(isSelected);
            InvalidateStyle();
        }

        public void UpdateSelection(bool isSelected)
        {
            IsSelected = isSelected;
            SetState(ElementStates.Selected, isSelected);
            InvalidateStyle();
        }

        private void OnCellPointerPressed(object? sender, PointerEventArgs args)
        {
            if (args.Handled || !IsEnabled)
            {
                return;
            }

            Focus(FocusState.Pointer);
            _owner.SelectDay(Date);
            args.Handled = true;
        }

        private void OnCellKeyDown(object? sender, KeyEventArgs args)
        {
            if (args.Handled || !IsEnabled)
            {
                return;
            }

            if (args.Key is Key.Enter or Key.Space)
            {
                _owner.SelectDay(Date);
                args.Handled = true;
            }
        }
    }
}
