using CommunityToolkit.Mvvm.ComponentModel;

namespace NativeUI.Sample;

/// <summary>
/// Represents a single monthly sales data point for <see cref="DashboardView"/>.
/// </summary>
public sealed class SalesPoint
{
    /// <summary>
    /// Gets or sets the month label.
    /// </summary>
    public string Month { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the formatted sales total.
    /// </summary>
    public string Total { get; set; } = string.Empty;
}

/// <summary>
/// View model for the prerendered <see cref="DashboardView"/> sample.
/// </summary>
public sealed partial class DashboardViewModel : ObservableObject
{
    private string _heading = "Sales Dashboard";
    private List<SalesPoint> _points = [];

    /// <summary>
    /// Gets or sets the dashboard heading.
    /// </summary>
    public string Heading
    {
        get => _heading;
        set => SetProperty(ref _heading, value);
    }

    /// <summary>
    /// Gets or sets the monthly sales points.
    /// </summary>
    public List<SalesPoint> Points
    {
        get => _points;
        set => SetProperty(ref _points, value);
    }
}
