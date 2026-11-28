using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Graphics3D;

namespace NativeUI.Controls.Web;

/// <summary>
/// Holds the WebGPU shader module, render pipelines, sampler, and unit-box geometry for 3D scene rendering.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebGpuScenePipeline : IDisposable
{
    public const int SampleCount = 4;
    public const string HdrFormat = "rgba16float";
    public const string DepthFormat = "depth24plus";

    private const string ShaderResourceName = "NativeUI.Controls.Web.Shaders.Scene.wgsl";

    private bool _disposed;

    public WebGpuScenePipeline(JSObject device, string preferredFormat)
    {
        ShaderModule = WebGpuInterop.CreateShaderModule(device, ReadShaderSource());
        Sampler = WebGpuInterop.CreateSampler(device);

        SkyPipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "skyVertex", "skyFragment", preferredFormat, DepthFormat, SampleCount,
            WebGpuInterop.BlendReplace, hasVertexBuffer: false, cullBack: false);
        MeshPipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "meshVertex", "meshFragment", preferredFormat, DepthFormat, SampleCount,
            WebGpuInterop.BlendPremultipliedOver, hasVertexBuffer: true, cullBack: true);

        HdrSkyPipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "skyVertex", "skyFragmentHdr", HdrFormat, DepthFormat, SampleCount,
            WebGpuInterop.BlendReplace, hasVertexBuffer: false, cullBack: false);
        HdrMeshPipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "meshVertex", "meshFragmentHdr", HdrFormat, DepthFormat, SampleCount,
            WebGpuInterop.BlendPremultipliedOver, hasVertexBuffer: true, cullBack: true);

        GlowThresholdPipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "postVertex", "glowThreshold", HdrFormat, null, 1,
            WebGpuInterop.BlendReplace, hasVertexBuffer: false, cullBack: false);
        GlowDownsamplePipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "postVertex", "glowDownsample", HdrFormat, null, 1,
            WebGpuInterop.BlendReplace, hasVertexBuffer: false, cullBack: false);
        GlowUpsamplePipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "postVertex", "glowUpsample", HdrFormat, null, 1,
            WebGpuInterop.BlendAdditive, hasVertexBuffer: false, cullBack: false);
        LightShaftsPipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "postVertex", "lightShafts", HdrFormat, null, 1,
            WebGpuInterop.BlendReplace, hasVertexBuffer: false, cullBack: false);
        CompositePipeline = WebGpuInterop.CreateRenderPipeline(
            device, ShaderModule, "postVertex", "composite", preferredFormat, null, 1,
            WebGpuInterop.BlendReplace, hasVertexBuffer: false, cullBack: false);

        ReadOnlySpan<byte> boxVertices = MemoryMarshal.AsBytes(SceneBuffers.BoxVertices);
        BoxVertexBuffer = WebGpuInterop.CreateBuffer(
            device, boxVertices.Length, WebGpuInterop.BufferUsageVertex | WebGpuInterop.BufferUsageCopyDst);
        WebGpuInterop.WriteBuffer(device, BoxVertexBuffer, 0, boxVertices);

        ReadOnlySpan<byte> boxIndices = MemoryMarshal.AsBytes(SceneBuffers.BoxIndices);
        BoxIndexBuffer = WebGpuInterop.CreateBuffer(
            device, boxIndices.Length, WebGpuInterop.BufferUsageIndex | WebGpuInterop.BufferUsageCopyDst);
        WebGpuInterop.WriteBuffer(device, BoxIndexBuffer, 0, boxIndices);
    }

    public JSObject ShaderModule { get; }
    public JSObject Sampler { get; }
    public JSObject SkyPipeline { get; }
    public JSObject MeshPipeline { get; }
    public JSObject HdrSkyPipeline { get; }
    public JSObject HdrMeshPipeline { get; }
    public JSObject GlowThresholdPipeline { get; }
    public JSObject GlowDownsamplePipeline { get; }
    public JSObject GlowUpsamplePipeline { get; }
    public JSObject LightShaftsPipeline { get; }
    public JSObject CompositePipeline { get; }
    public JSObject BoxVertexBuffer { get; }
    public JSObject BoxIndexBuffer { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        WebGpuInterop.DestroyBuffer(BoxVertexBuffer);
        WebGpuInterop.DestroyBuffer(BoxIndexBuffer);
        BoxVertexBuffer.Dispose();
        BoxIndexBuffer.Dispose();
        SkyPipeline.Dispose();
        MeshPipeline.Dispose();
        HdrSkyPipeline.Dispose();
        HdrMeshPipeline.Dispose();
        GlowThresholdPipeline.Dispose();
        GlowDownsamplePipeline.Dispose();
        GlowUpsamplePipeline.Dispose();
        LightShaftsPipeline.Dispose();
        CompositePipeline.Dispose();
        Sampler.Dispose();
        ShaderModule.Dispose();
    }

    private static string ReadShaderSource()
    {
        using Stream stream = typeof(WebGpuScenePipeline).Assembly.GetManifestResourceStream(ShaderResourceName)
            ?? throw new InvalidOperationException($"Missing embedded shader '{ShaderResourceName}'.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
