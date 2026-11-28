using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace NativeUI.Controls.Web;

/// <summary>
/// Holds the shared WebGPU device and scene pipeline for the current browser page, and handles device loss.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebGpuDevice : IDisposable
{
    private static Task<WebGpuDevice?>? s_sharedTask;
    private static WebGpuDevice? s_shared;

    private WebGpuScenePipeline? _scenePipeline;
    private bool _disposed;

    private WebGpuDevice(JSObject device, string preferredFormat)
    {
        Device = device;
        PreferredFormat = preferredFormat;
        WebGpuInterop.OnDeviceLost(device, OnGpuDeviceLost);
    }

    public static event Action? SharedDeviceLost;

    public JSObject Device { get; }

    public string PreferredFormat { get; }

    public WebGpuScenePipeline ScenePipeline => _scenePipeline ??= new WebGpuScenePipeline(Device, PreferredFormat);

    public static Task<WebGpuDevice?> GetSharedAsync()
    {
        if (s_shared is { _disposed: false })
        {
            return Task.FromResult<WebGpuDevice?>(s_shared);
        }

        return s_sharedTask ??= RequestSharedAsync();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _scenePipeline?.Dispose();
        _scenePipeline = null;
        Device.Dispose();
    }

    private static async Task<WebGpuDevice?> RequestSharedAsync()
    {
        JSObject? device = await WebGpuInterop.RequestDevice().ConfigureAwait(false);
        if (device is null)
        {
            return null;
        }

        string format = WebGpuInterop.GetPreferredCanvasFormat();
        WebGpuDevice created = new(device, format);
        s_shared = created;
        return created;
    }

    private void OnGpuDeviceLost(string _)
    {
        if (ReferenceEquals(s_shared, this))
        {
            s_shared = null;
            s_sharedTask = null;
        }

        Dispose();
        SharedDeviceLost?.Invoke();
    }
}
