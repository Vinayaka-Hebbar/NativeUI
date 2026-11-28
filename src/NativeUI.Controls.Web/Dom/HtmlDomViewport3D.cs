using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Layout;

namespace NativeUI.Controls.Web;

/// <summary>
/// Synchronizes a <see cref="Viewport3D"/> with an HTML <c>&lt;canvas&gt;</c> element backed by WebGPU.
/// </summary>
[SupportedOSPlatform("browser")]
[HtmlElement(typeof(Viewport3D), "canvas")]
public sealed class HtmlDomViewport3D : HtmlDomElement
{
    private readonly Viewport3D _viewport3D;
    private JSObject? _resizeObserver;
    private int? _renderRequestId;

    private WebGpuDevice? _device;
    private WebGpuSceneRenderer? _renderer;
    private JSObject? _canvasContext;
    private int _configuredWidth;
    private int _configuredHeight;
    private bool _deviceRequested;

    internal HtmlDomViewport3D(Viewport3D viewport3D, JSObject? element)
        : base(viewport3D, element, "canvas")
    {
        _viewport3D = viewport3D;
    }

    /// <inheritdoc />
    protected override void Initialize()
    {
        base.Initialize();
        _viewport3D.VisualInvalidated += OnVisualInvalidated;
        WebGpuDevice.SharedDeviceLost += OnDeviceLost;

        if (Element is JSObject element)
        {
            _resizeObserver = CanvasInterop.ObserveResize(element, ScheduleRender);
            EnsureDevice();
        }
    }

    /// <inheritdoc />
    protected override void OnDisposing()
    {
        _viewport3D.VisualInvalidated -= OnVisualInvalidated;
        WebGpuDevice.SharedDeviceLost -= OnDeviceLost;

        if (_renderRequestId is int requestId)
        {
            DomInterop.CancelAnimationFrame(requestId);
            _renderRequestId = null;
        }

        if (_resizeObserver is JSObject observer)
        {
            _resizeObserver = null;
            using (observer)
            {
                CanvasInterop.UnobserveResize(observer);
            }
        }

        ReleaseGpuResources();
        base.OnDisposing();
    }

    private void EnsureDevice()
    {
        if (_deviceRequested || IsDisposed || Element is null)
        {
            return;
        }

        _deviceRequested = true;
        _ = AcquireDeviceAsync();
    }

    private async Task AcquireDeviceAsync()
    {
        WebGpuDevice? device = await WebGpuDevice.GetSharedAsync().ConfigureAwait(false);
        if (IsDisposed || device is null)
        {
            return;
        }

        _device = device;
        _renderer = new WebGpuSceneRenderer(device);
        ScheduleRender();
    }

    private void OnDeviceLost()
    {
        if (IsDisposed)
        {
            return;
        }

        ReleaseGpuResources();
        _deviceRequested = false;
        EnsureDevice();
    }

    private void ReleaseGpuResources()
    {
        _renderer?.Dispose();
        _renderer = null;
        _canvasContext?.Dispose();
        _canvasContext = null;
        _device = null;
        _configuredWidth = 0;
        _configuredHeight = 0;
    }

    private void OnVisualInvalidated(object? sender, EventArgs e)
    {
        ScheduleRender();
    }

    private void ScheduleRender()
    {
        if (IsDisposed || Element is null || _renderRequestId is not null)
        {
            return;
        }

        _renderRequestId = DomInterop.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame()
    {
        _renderRequestId = null;
        if (!IsDisposed)
        {
            Render();
        }
    }

    private void Render()
    {
        if (Element is not JSObject element || _device is null || _renderer is null)
        {
            return;
        }

        double width;
        double height;
        using (JSObject size = CanvasInterop.GetContentSize(element))
        {
            width = size.GetPropertyAsDouble("width");
            height = size.GetPropertyAsDouble("height");
        }

        if (width <= 0 || height <= 0)
        {
            return;
        }

        double dpr = Math.Max(1.0, WebGpuInterop.GetDevicePixelRatio());
        int pixelWidth = Math.Max(1, (int)Math.Ceiling(width * dpr));
        int pixelHeight = Math.Max(1, (int)Math.Ceiling(height * dpr));

        if (_canvasContext is null || _configuredWidth != pixelWidth || _configuredHeight != pixelHeight)
        {
            _canvasContext?.Dispose();
            _canvasContext = WebGpuInterop.ConfigureCanvas(element, _device.Device, _device.PreferredFormat, pixelWidth, pixelHeight);
            _configuredWidth = pixelWidth;
            _configuredHeight = pixelHeight;
        }

        if (_canvasContext is null)
        {
            return;
        }

        WebGpuDrawingContext context = new(_renderer, _canvasContext, pixelWidth, pixelHeight);
        _viewport3D.RenderCanvas(context, new Rect(0, 0, width, height));
    }
}
