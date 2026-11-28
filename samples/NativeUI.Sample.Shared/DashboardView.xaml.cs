using NativeUI.Controls;

namespace NativeUI.Sample;

/// <summary>
/// Prerendered dashboard page combining data-bound sales rows, a tooltip, and a rotating WebGPU <see cref="CubeView"/>.
/// </summary>
[Route("/dashboard")]
public partial class DashboardView
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardView"/> class.
    /// </summary>
    public DashboardView()
    {
        InitializeComponent();
        DataContext = new DashboardViewModel();
    }
}
