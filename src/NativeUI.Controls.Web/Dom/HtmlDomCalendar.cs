using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Core;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="Calendar"/> grid and day cells with WAI-ARIA attributes and <c>data-*</c> state flags.
/// </summary>
[SupportedOSPlatform("browser")]
public sealed class HtmlDomCalendar : HtmlDomView
{
    private readonly Calendar _calendar;

    internal HtmlDomCalendar(Calendar calendar, JSObject? element, string tagName)
        : base(calendar, element, tagName)
    {
        _calendar = calendar;
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        _calendar.GridUpdated += OnCalendarUpdated;
        _calendar.SelectedDatesChanged += OnCalendarUpdated;
        UpdateGridAttributes();
    }

    /// <inheritdoc />
    protected override void OnDisposing()
    {
        _calendar.GridUpdated -= OnCalendarUpdated;
        _calendar.SelectedDatesChanged -= OnCalendarUpdated;
        base.OnDisposing();
    }

    private void OnCalendarUpdated(object? sender, EventArgs args)
    {
        UpdateGridAttributes();
    }

    private void UpdateGridAttributes()
    {
        if (_calendar.GridPart.Handler is HtmlDomElement grid)
        {
            grid.SetAttribute("role", "grid");
            grid.SetAttribute("aria-multiselectable", _calendar.SelectionMode != CalendarSelectionMode.Single ? "true" : null);
        }

        IReadOnlyList<Calendar.CalendarDayCell> cells = _calendar.DayCells;
        for (int i = 0; i < cells.Count; i++)
        {
            Calendar.CalendarDayCell cell = cells[i];
            if (cell.Handler is HtmlDomElement domCell)
            {
                domCell.SetAttribute("role", "gridcell");
                domCell.SetAttribute("aria-selected", cell.IsSelected ? "true" : "false");
                domCell.SetAttribute("aria-disabled", cell.IsEnabled ? null : "true");
                domCell.SetAttribute("data-today", cell.IsToday ? string.Empty : null);
                domCell.SetAttribute("data-outside-month", cell.IsOutsideMonth ? string.Empty : null);
            }
        }
    }
}
