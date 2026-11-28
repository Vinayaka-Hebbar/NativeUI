using System.Numerics;
using NativeUI.Controls;
using NativeUI.Graphics3D;
using NativeUI.Media;

namespace NativeUI.Sample;

/// <summary>
/// A self-animating 3D cube viewport that renders with WebGPU on Web and Metal on macOS.
/// </summary>
public partial class CubeView : Viewport3D
{
    private readonly Mesh _cube;

    /// <summary>
    /// Initializes a new instance of the <see cref="CubeView"/> class.
    /// </summary>
    public CubeView()
    {
        _cube = new Mesh
        {
            Geometry = new BoxGeometry { Width = 1, Height = 1, Depth = 1 },
            Material = new StandardMaterial { Color = Color.FromRgbBytes(0, 112, 243) }
        };

        Scene3D scene = new();
        scene.Items.Add(new GradientSky());
        scene.Items.Add(new DirectionalLight
        {
            Color = Color.FromRgbBytes(255, 255, 255),
            Direction = new Vector3(0.5f, 1.0f, -0.7f)
        });
        scene.Items.Add(_cube);

        Scene = scene;
        Camera = new PerspectiveCamera
        {
            Position = new Vector3(0, 2, -5),
            Fov = 60
        };

        Rendering += OnRendering;
    }

    /// <summary>
    /// Gets or sets the rotation speed in degrees per second multiplier.
    /// </summary>
    public double Speed { get; set; } = 1.0;

    private void OnRendering(object? sender, RenderingEventArgs args)
    {
        float angle = (float)(args.TotalTime.TotalSeconds * 45.0 * Speed);
        _cube.Rotation = new Vector3(angle / 2, angle, 0);
    }
}
