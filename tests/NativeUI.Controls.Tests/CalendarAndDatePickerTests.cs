using System.Globalization;
using NativeUI.Controls.MacOS;
using NativeUI.Core;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class CalendarAndDatePickerTests
{
    public static void VerifyCalendarSelectionModesAndBounds()
    {
        using Calendar calendar = new()
        {
            DisplayMonth = new DateOnly(2026, 11, 1),
            MinDate = new DateOnly(2026, 11, 5),
            MaxDate = new DateOnly(2026, 11, 25),
            IsDateDisabled = static date => date.Day == 10
        };

        int changes = 0;
        calendar.SelectedDatesChanged += (_, _) => changes++;

        calendar.SelectDay(new DateOnly(2026, 11, 3));
        Assert.True(calendar.SelectedDate is null);

        calendar.SelectDay(new DateOnly(2026, 11, 10));
        Assert.True(calendar.SelectedDate is null);

        calendar.SelectDay(new DateOnly(2026, 11, 12));
        Assert.Equal(new DateOnly(2026, 11, 12), calendar.SelectedDate!.Value);
        Assert.Equal(1, changes);

        calendar.SelectionMode = CalendarSelectionMode.Multiple;
        calendar.SelectDay(new DateOnly(2026, 11, 15));
        Assert.Equal(2, calendar.SelectedDates.Count);

        calendar.SelectionMode = CalendarSelectionMode.Range;
        calendar.SelectDay(new DateOnly(2026, 11, 8));
        calendar.SelectDay(new DateOnly(2026, 11, 12));
        Assert.Equal(4, calendar.SelectedDates.Count);
        Assert.False(calendar.SelectedDates.Contains(new DateOnly(2026, 11, 10)));
    }

    public static void VerifyCalendarKeyboardNavigation()
    {
        using Calendar calendar = new()
        {
            DisplayMonth = new DateOnly(2026, 11, 1)
        };
        using Window window = new() { Content = calendar, Width = 320, Height = 320 };

        Calendar.CalendarDayCell dayOne = FindCell(calendar, new DateOnly(2026, 11, 1));
        Assert.True(dayOne.Focus(FocusState.Keyboard));

        dayOne.RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.ArrowRight));
        Assert.True(FindCell(calendar, new DateOnly(2026, 11, 2)).IsFocused);

        FindCell(calendar, new DateOnly(2026, 11, 2)).RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.Enter));
        Assert.Equal(new DateOnly(2026, 11, 2), calendar.SelectedDate!.Value);

        FindCell(calendar, new DateOnly(2026, 11, 2)).RaiseEvent(UIElement.KeyDownEvent, new KeyEventArgs(Key.PageDown));
        Assert.Equal(new DateOnly(2026, 12, 1), calendar.DisplayMonth);
    }

    public static void VerifyDatePickerParsingPopupAndValidation()
    {
        using View root = new();
        using Window window = new() { Content = root, Width = 400, Height = 400 };
        DatePicker picker = new()
        {
            Format = "yyyy-MM-dd",
            MinDate = new DateOnly(2026, 1, 1),
            MaxDate = new DateOnly(2026, 12, 31),
            Required = true
        };
        root.Children.Add(picker);

        Assert.False(picker.CheckValidity());
        Assert.True(picker.Validity.ValueMissing);
        Assert.Equal(string.Empty, picker.GetAttribute("data-closed") ?? string.Empty);

        int changes = 0;
        picker.SelectedDateChanged += (_, _) => changes++;

        picker.InputPart.Value = "2026-11-29";
        Assert.Equal(new DateOnly(2026, 11, 29), picker.SelectedDate!.Value);
        Assert.True(picker.CheckValidity());
        Assert.Equal(1, changes);

        picker.IsDropDownOpen = true;
        Assert.Equal(string.Empty, picker.GetAttribute("data-open") ?? string.Empty);

        picker.CalendarPart.SelectDay(new DateOnly(2026, 11, 20));
        Assert.Equal(new DateOnly(2026, 11, 20), picker.SelectedDate!.Value);
        Assert.Equal("2026-11-20", picker.InputPart.Value);
        Assert.False(picker.IsDropDownOpen);

        picker.CaptureInitialValue();
        picker.SelectedDate = new DateOnly(2026, 11, 25);
        picker.Reset();
        Assert.Equal(new DateOnly(2026, 11, 20), picker.SelectedDate!.Value);
    }

    private static Calendar.CalendarDayCell FindCell(Calendar calendar, DateOnly date)
    {
        IReadOnlyList<Calendar.CalendarDayCell> cells = calendar.DayCells;
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i].Date == date)
            {
                return cells[i];
            }
        }

        throw new InvalidOperationException($"Cell for {date} was not found.");
    }
}
