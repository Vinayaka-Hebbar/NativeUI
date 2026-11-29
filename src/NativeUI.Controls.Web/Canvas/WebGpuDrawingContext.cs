using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Graphics;
using NativeUI.Graphics3D;
using NativeUI.Layout;
using NativeUI.Media;

namespace NativeUI.Controls.Web;

/// <summary>
/// Implements <see cref="ISceneDrawingContext"/> on Web by forwarding scene draws to <see cref="WebGpuSceneRenderer"/>.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebGpuDrawingContext : DrawingContext, ISceneDrawingContext
{
    private readonly WebGpuSceneRenderer _sceneRenderer;
    private readonly JSObject _canvasContext;
    private readonly int _pixelWidth;
    private readonly int _pixelHeight;

    public WebGpuDrawingContext(WebGpuSceneRenderer sceneRenderer, JSObject canvasContext, int pixelWidth, int pixelHeight)
    {
        _sceneRenderer = sceneRenderer;
        _canvasContext = canvasContext;
        _pixelWidth = pixelWidth;
        _pixelHeight = pixelHeight;
    }

    public void DrawScene(Scene3D scene, PerspectiveCamera camera, Rect bounds)
    {
        _sceneRenderer.Render(_canvasContext, scene, camera, bounds, _pixelWidth, _pixelHeight);
    }

    public override void Save()
    {
    }

    public override void SaveLayer(Rect bounds, double opacity)
    {
    }

    public override void Restore()
    {
    }

    public override void Translate(double dx, double dy)
    {
    }

    public override void Scale(float sx, float sy)
    {
    }

    public override void Clear(Color color)
    {
    }

    public override void ClipRect(Rect rect)
    {
    }

    public override void ClipRoundedRectangle(Rect rect, double radius)
    {
    }

    public override void ClipRegion(IReadOnlyList<Rect> rects, ClipMode mode)
    {
    }

    public override void DrawRectangle(Rect rect, Paint paint)
    {
    }

    public override void DrawRoundedRectangle(Rect rect, double radius, Paint paint)
    {
    }

    public override void FillLinearGradient(Rect rect, Point start, Point end, IReadOnlyList<GradientStop> stops)
    {
    }

    public override void FillPolygon(IReadOnlyList<Point> points, Paint paint)
    {
    }

    public override void StrokeRoundedRectangle(Rect rect, double radius, double thickness, Paint paint)
    {
    }

    public override void DrawTextLayout(ITextLayout layout, Point origin, Paint paint, IReadOnlyList<TextRun>? textRuns = null)
    {
    }
}
