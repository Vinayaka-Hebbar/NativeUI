using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace NativeUI.Controls.Web;

/// <summary>
/// Forwards individual WebGPU API calls to <c>nativeui-webgpu.js</c> for <see cref="Viewport3D"/>.
/// </summary>
[SupportedOSPlatform("browser")]
internal static partial class WebGpuInterop
{
    public const int BufferUsageVertex = 0x0020;
    public const int BufferUsageIndex = 0x0010;
    public const int BufferUsageUniform = 0x0040;
    public const int BufferUsageStorage = 0x0080;
    public const int BufferUsageCopyDst = 0x0008;

    public const int TextureUsageTextureBinding = 0x04;
    public const int TextureUsageRenderAttachment = 0x10;

    public const int BlendReplace = 0;
    public const int BlendPremultipliedOver = 1;
    public const int BlendAdditive = 2;

    [JSImport("requestDevice", "nativeui-webgpu")]
    public static partial Task<JSObject?> RequestDevice();

    [JSImport("onDeviceLost", "nativeui-webgpu")]
    public static partial void OnDeviceLost(JSObject device, [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> callback);

    [JSImport("getPreferredCanvasFormat", "nativeui-webgpu")]
    public static partial string GetPreferredCanvasFormat();

    [JSImport("getDevicePixelRatio", "nativeui-webgpu")]
    public static partial double GetDevicePixelRatio();

    [JSImport("configureCanvas", "nativeui-webgpu")]
    public static partial JSObject? ConfigureCanvas(JSObject canvas, JSObject device, string format, int pixelWidth, int pixelHeight);

    [JSImport("getCurrentTextureView", "nativeui-webgpu")]
    public static partial JSObject GetCurrentTextureView(JSObject context);

    [JSImport("createShaderModule", "nativeui-webgpu")]
    public static partial JSObject CreateShaderModule(JSObject device, string code);

    [JSImport("createSampler", "nativeui-webgpu")]
    public static partial JSObject CreateSampler(JSObject device);

    [JSImport("createBuffer", "nativeui-webgpu")]
    public static partial JSObject CreateBuffer(JSObject device, int size, int usage);

    /// <summary>
    /// Copies <paramref name="data"/> into <paramref name="device"/>'s queue for <paramref name="buffer"/> at <paramref name="offset"/>.
    /// </summary>
    public static void WriteBuffer(JSObject device, JSObject buffer, int offset, ReadOnlySpan<byte> data)
    {
        WriteBufferCore(device, buffer, offset, MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(data), data.Length));
    }

    [JSImport("writeBuffer", "nativeui-webgpu")]
    private static partial void WriteBufferCore(JSObject device, JSObject buffer, int offset, [JSMarshalAs<JSType.MemoryView>] Span<byte> data);

    [JSImport("destroyBuffer", "nativeui-webgpu")]
    public static partial void DestroyBuffer(JSObject buffer);

    [JSImport("createTexture", "nativeui-webgpu")]
    public static partial JSObject CreateTexture(JSObject device, int width, int height, string format, int usage, int sampleCount);

    [JSImport("createTextureView", "nativeui-webgpu")]
    public static partial JSObject CreateTextureView(JSObject texture);

    [JSImport("destroyTexture", "nativeui-webgpu")]
    public static partial void DestroyTexture(JSObject texture);

    [JSImport("createRenderPipeline", "nativeui-webgpu")]
    public static partial JSObject CreateRenderPipeline(
        JSObject device,
        JSObject module,
        string vertexEntry,
        string fragmentEntry,
        string colorFormat,
        string? depthFormat,
        int sampleCount,
        int blendMode,
        bool hasVertexBuffer,
        bool cullBack);

    [JSImport("createSkyBindGroup", "nativeui-webgpu")]
    public static partial JSObject CreateSkyBindGroup(JSObject device, JSObject pipeline, JSObject frameBuffer);

    [JSImport("createMeshBindGroup", "nativeui-webgpu")]
    public static partial JSObject CreateMeshBindGroup(JSObject device, JSObject pipeline, JSObject frameBuffer, JSObject lightBuffer);

    [JSImport("createInstanceBindGroup", "nativeui-webgpu")]
    public static partial JSObject CreateInstanceBindGroup(JSObject device, JSObject pipeline, JSObject instanceBuffer);

    [JSImport("createPostBindGroup", "nativeui-webgpu")]
    public static partial JSObject CreatePostBindGroup(
        JSObject device,
        JSObject pipeline,
        JSObject sampler,
        JSObject? postBuffer,
        JSObject? texelBuffer,
        JSObject? sceneView,
        JSObject? glowView,
        JSObject? shaftsView);

    [JSImport("createCommandEncoder", "nativeui-webgpu")]
    public static partial JSObject CreateCommandEncoder(JSObject device);

    [JSImport("beginRenderPass", "nativeui-webgpu")]
    public static partial JSObject BeginRenderPass(
        JSObject encoder,
        JSObject colorView,
        JSObject? resolveView,
        JSObject? depthView,
        bool loadClear);

    [JSImport("setPipeline", "nativeui-webgpu")]
    public static partial void SetPipeline(JSObject pass, JSObject pipeline);

    [JSImport("setBindGroup", "nativeui-webgpu")]
    public static partial void SetBindGroup(JSObject pass, int index, JSObject bindGroup);

    [JSImport("setVertexBuffer", "nativeui-webgpu")]
    public static partial void SetVertexBuffer(JSObject pass, int slot, JSObject buffer);

    [JSImport("setIndexBuffer", "nativeui-webgpu")]
    public static partial void SetIndexBuffer(JSObject pass, JSObject buffer);

    [JSImport("draw", "nativeui-webgpu")]
    public static partial void Draw(JSObject pass, int vertexCount);

    [JSImport("drawIndexed", "nativeui-webgpu")]
    public static partial void DrawIndexed(JSObject pass, int indexCount, int instanceCount, int firstIndex, int firstInstance);

    [JSImport("endPass", "nativeui-webgpu")]
    public static partial void EndPass(JSObject pass);

    [JSImport("submit", "nativeui-webgpu")]
    public static partial void Submit(JSObject device, JSObject encoder);
}
