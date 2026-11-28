using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NativeUI.Graphics3D;
using NativeUI.Layout;

namespace NativeUI.Controls.Web;

/// <summary>
/// Renders <see cref="Scene3D"/> instances for one <see cref="Viewport3D"/> using WebGPU, caching geometry,
/// instanced meshes, and HDR/MSAA render targets across frames.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebGpuSceneRenderer : IDisposable
{
    private const int GlowLevelCount = 6;

    private readonly WebGpuDevice _device;
    private readonly SceneBuffers _buffers = new();
    private readonly Dictionary<MeshGeometry3D, GeometryBuffers> _geometries = [];
    private readonly Dictionary<InstancedMesh, VersionedBuffer> _instances = [];

    private JSObject? _frameBuffer;
    private JSObject? _lightBuffer;
    private int _lightBufferCapacity;
    private JSObject? _frameInstanceBuffer;
    private int _frameInstanceCapacity;
    private JSObject? _postBuffer;
    private JSObject? _texelBuffer;

    private RenderTarget? _target;
    private bool _disposed;

    public WebGpuSceneRenderer(WebGpuDevice device)
    {
        _device = device;
        _frameBuffer = WebGpuInterop.CreateBuffer(
            device.Device,
            Unsafe.SizeOf<SceneFrame>(),
            WebGpuInterop.BufferUsageUniform | WebGpuInterop.BufferUsageCopyDst);
        _postBuffer = WebGpuInterop.CreateBuffer(
            device.Device,
            Unsafe.SizeOf<PostProcessFrame>(),
            WebGpuInterop.BufferUsageUniform | WebGpuInterop.BufferUsageCopyDst);
        _texelBuffer = WebGpuInterop.CreateBuffer(
            device.Device,
            16,
            WebGpuInterop.BufferUsageUniform | WebGpuInterop.BufferUsageCopyDst);
    }

    public void Render(JSObject canvasContext, Scene3D scene, PerspectiveCamera camera, Rect bounds, int pixelWidth, int pixelHeight)
    {
        if (_disposed || pixelWidth <= 0 || pixelHeight <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        MarkUnused(_geometries);
        MarkUnused(_instances);

        _buffers.Update(scene, camera, bounds.Width / bounds.Height);
        PostProcessFrame? post = _buffers.Environment is Environment3D environment
            ? _buffers.CreatePostProcessFrame(environment, camera.Position, bounds.Width / bounds.Height)
            : null;
        bool isHdr = post is not null;

        if (_target is null ||
            _target.PixelWidth != pixelWidth ||
            _target.PixelHeight != pixelHeight ||
            _target.IsHdr != isHdr)
        {
            _target?.Dispose();
            _target = new RenderTarget(_device.Device, _device.PreferredFormat, pixelWidth, pixelHeight, isHdr);
        }

        WebGpuScenePipeline pipeline = _device.ScenePipeline;
        SceneFrame frame = _buffers.Frame;
        WebGpuInterop.WriteBuffer(_device.Device, _frameBuffer!, 0, MemoryMarshal.AsBytes(new ReadOnlySpan<SceneFrame>(in frame)));

        ReadOnlySpan<SceneBatch> batches = _buffers.Batches;
        if (!batches.IsEmpty)
        {
            ReadOnlySpan<SceneLight> lights = _buffers.Lights.IsEmpty ? [default] : _buffers.Lights;
            EnsureLightBuffer(lights.Length);
            WebGpuInterop.WriteBuffer(_device.Device, _lightBuffer!, 0, MemoryMarshal.AsBytes(lights));

            if (!_buffers.Instances.IsEmpty)
            {
                EnsureFrameInstanceBuffer(_buffers.Instances.Length);
                WebGpuInterop.WriteBuffer(_device.Device, _frameInstanceBuffer!, 0, MemoryMarshal.AsBytes(_buffers.Instances));
            }
        }

        using JSObject canvasView = WebGpuInterop.GetCurrentTextureView(canvasContext);
        using JSObject encoder = WebGpuInterop.CreateCommandEncoder(_device.Device);

        JSObject skyPipeline = isHdr ? pipeline.HdrSkyPipeline : pipeline.SkyPipeline;
        JSObject meshPipeline = isHdr ? pipeline.HdrMeshPipeline : pipeline.MeshPipeline;
        JSObject colorView = isHdr ? _target.HdrMsaaView! : _target.MsaaView;
        JSObject resolveView = isHdr ? _target.HdrResolveView! : canvasView;

        using (JSObject pass = WebGpuInterop.BeginRenderPass(encoder, colorView, resolveView, _target.DepthView, loadClear: true))
        {
            WebGpuInterop.SetPipeline(pass, skyPipeline);
            using JSObject skyBindGroup = WebGpuInterop.CreateSkyBindGroup(_device.Device, skyPipeline, _frameBuffer!);
            WebGpuInterop.SetBindGroup(pass, 0, skyBindGroup);
            WebGpuInterop.Draw(pass, 3);

            if (!batches.IsEmpty)
            {
                WebGpuInterop.SetPipeline(pass, meshPipeline);
                using JSObject meshBindGroup = WebGpuInterop.CreateMeshBindGroup(_device.Device, meshPipeline, _frameBuffer!, _lightBuffer!);
                WebGpuInterop.SetBindGroup(pass, 0, meshBindGroup);

                foreach (SceneBatch batch in batches)
                {
                    DrawBatch(pass, pipeline, meshPipeline, batch);
                }
            }

            WebGpuInterop.EndPass(pass);
        }

        if (post is PostProcessFrame postFrame)
        {
            EncodePostProcessing(encoder, pipeline, _target, canvasView, postFrame);
        }

        WebGpuInterop.Submit(_device.Device, encoder);

        ReleaseUnused(_geometries);
        ReleaseUnused(_instances);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _target?.Dispose();
        _target = null;

        DestroyBuffer(ref _frameBuffer);
        DestroyBuffer(ref _lightBuffer);
        DestroyBuffer(ref _frameInstanceBuffer);
        DestroyBuffer(ref _postBuffer);
        DestroyBuffer(ref _texelBuffer);

        foreach (GeometryBuffers geometry in _geometries.Values)
        {
            geometry.Dispose();
        }

        foreach (VersionedBuffer instances in _instances.Values)
        {
            instances.Dispose();
        }

        _geometries.Clear();
        _instances.Clear();
    }

    private void DrawBatch(JSObject pass, WebGpuScenePipeline pipeline, JSObject meshPipeline, SceneBatch batch)
    {
        JSObject vertexBuffer = pipeline.BoxVertexBuffer;
        JSObject indexBuffer = pipeline.BoxIndexBuffer;
        int indexCount = SceneBuffers.BoxIndices.Length;
        if (batch.Geometry is MeshGeometry3D geometry)
        {
            GeometryBuffers buffers = AcquireGeometry(geometry);
            vertexBuffer = buffers.VertexBuffer;
            indexBuffer = buffers.IndexBuffer;
            indexCount = buffers.IndexCount;
        }

        JSObject instanceBuffer = _frameInstanceBuffer!;
        int firstInstance = batch.FirstInstance;
        if (batch.Source is InstancedMesh source)
        {
            instanceBuffer = AcquireInstances(source);
            firstInstance = 0;
        }

        using JSObject instanceBindGroup = WebGpuInterop.CreateInstanceBindGroup(_device.Device, meshPipeline, instanceBuffer);
        WebGpuInterop.SetBindGroup(pass, 1, instanceBindGroup);
        WebGpuInterop.SetVertexBuffer(pass, 0, vertexBuffer);
        WebGpuInterop.SetIndexBuffer(pass, indexBuffer);
        WebGpuInterop.DrawIndexed(pass, indexCount, batch.InstanceCount, 0, firstInstance);
    }

    private void EncodePostProcessing(
        JSObject encoder,
        WebGpuScenePipeline pipeline,
        RenderTarget target,
        JSObject canvasView,
        PostProcessFrame post)
    {
        WebGpuInterop.WriteBuffer(_device.Device, _postBuffer!, 0, MemoryMarshal.AsBytes(new ReadOnlySpan<PostProcessFrame>(in post)));

        JSObject glowView = target.HdrResolveView!;
        if (post.Adjustments.W > 0)
        {
            GlowLevel[] levels = target.GlowLevels!;
            DrawPostPass(encoder, pipeline.GlowThresholdPipeline, levels[0].View, loadClear: true, target.HdrResolveView!, GetTexel(target.PixelWidth, target.PixelHeight), includePostBuffer: true, includeTexelBuffer: true);
            for (int i = 1; i < levels.Length; i++)
            {
                DrawPostPass(encoder, pipeline.GlowDownsamplePipeline, levels[i].View, loadClear: true, levels[i - 1].View, levels[i - 1].Texel, includePostBuffer: false, includeTexelBuffer: true);
            }

            for (int i = levels.Length - 1; i > 0; i--)
            {
                DrawPostPass(encoder, pipeline.GlowUpsamplePipeline, levels[i - 1].View, loadClear: false, levels[i].View, levels[i].Texel, includePostBuffer: true, includeTexelBuffer: true);
            }

            glowView = levels[0].View;
        }

        JSObject shaftsView = target.HdrResolveView!;
        if (post.LightShaftColor.W > 0 && post.LightShaftColor.X + post.LightShaftColor.Y + post.LightShaftColor.Z > 0)
        {
            DrawPostPass(encoder, pipeline.LightShaftsPipeline, target.ShaftView!, loadClear: true, target.HdrResolveView!, GetTexel(target.PixelWidth, target.PixelHeight), includePostBuffer: true, includeTexelBuffer: false);
            shaftsView = target.ShaftView!;
        }

        using JSObject pass = WebGpuInterop.BeginRenderPass(encoder, canvasView, null, null, loadClear: true);
        WebGpuInterop.SetPipeline(pass, pipeline.CompositePipeline);
        using JSObject bindGroup = WebGpuInterop.CreatePostBindGroup(
            _device.Device,
            pipeline.CompositePipeline,
            pipeline.Sampler,
            _postBuffer,
            null,
            target.HdrResolveView,
            glowView,
            shaftsView);
        WebGpuInterop.SetBindGroup(pass, 0, bindGroup);
        WebGpuInterop.Draw(pass, 3);
        WebGpuInterop.EndPass(pass);
    }

    private void DrawPostPass(
        JSObject encoder,
        JSObject postPipeline,
        JSObject destinationView,
        bool loadClear,
        JSObject sourceView,
        Vector2 sourceTexel,
        bool includePostBuffer,
        bool includeTexelBuffer)
    {
        if (includeTexelBuffer)
        {
            Span<float> texelData = stackalloc float[4];
            texelData[0] = sourceTexel.X;
            texelData[1] = sourceTexel.Y;
            WebGpuInterop.WriteBuffer(_device.Device, _texelBuffer!, 0, MemoryMarshal.AsBytes(texelData));
        }

        using JSObject pass = WebGpuInterop.BeginRenderPass(encoder, destinationView, null, null, loadClear);
        WebGpuInterop.SetPipeline(pass, postPipeline);
        using JSObject bindGroup = WebGpuInterop.CreatePostBindGroup(
            _device.Device,
            postPipeline,
            _device.ScenePipeline.Sampler,
            includePostBuffer ? _postBuffer : null,
            includeTexelBuffer ? _texelBuffer : null,
            sourceView,
            null,
            null);
        WebGpuInterop.SetBindGroup(pass, 0, bindGroup);
        WebGpuInterop.Draw(pass, 3);
        WebGpuInterop.EndPass(pass);
    }

    private void EnsureLightBuffer(int count)
    {
        if (_lightBuffer is not null && _lightBufferCapacity >= count)
        {
            return;
        }

        DestroyBuffer(ref _lightBuffer);
        _lightBufferCapacity = Math.Max(count, 4);
        _lightBuffer = WebGpuInterop.CreateBuffer(
            _device.Device,
            _lightBufferCapacity * Unsafe.SizeOf<SceneLight>(),
            WebGpuInterop.BufferUsageStorage | WebGpuInterop.BufferUsageCopyDst);
    }

    private void EnsureFrameInstanceBuffer(int count)
    {
        if (_frameInstanceBuffer is not null && _frameInstanceCapacity >= count)
        {
            return;
        }

        DestroyBuffer(ref _frameInstanceBuffer);
        _frameInstanceCapacity = Math.Max(count, 16);
        _frameInstanceBuffer = WebGpuInterop.CreateBuffer(
            _device.Device,
            _frameInstanceCapacity * Unsafe.SizeOf<MeshInstance>(),
            WebGpuInterop.BufferUsageStorage | WebGpuInterop.BufferUsageCopyDst);
    }

    private GeometryBuffers AcquireGeometry(MeshGeometry3D geometry)
    {
        if (_geometries.TryGetValue(geometry, out GeometryBuffers? buffers) && buffers.Version != geometry.Version)
        {
            buffers.Dispose();
            buffers = null;
        }

        if (buffers is null)
        {
            (SceneVertex[] vertices, uint[] indices) = geometry.GetTriangles();
            ReadOnlySpan<byte> vertexBytes = MemoryMarshal.AsBytes(vertices.AsSpan());
            ReadOnlySpan<byte> indexBytes = MemoryMarshal.AsBytes(indices.AsSpan());

            JSObject vertexBuffer = WebGpuInterop.CreateBuffer(
                _device.Device, vertexBytes.Length, WebGpuInterop.BufferUsageVertex | WebGpuInterop.BufferUsageCopyDst);
            WebGpuInterop.WriteBuffer(_device.Device, vertexBuffer, 0, vertexBytes);

            JSObject indexBuffer = WebGpuInterop.CreateBuffer(
                _device.Device, indexBytes.Length, WebGpuInterop.BufferUsageIndex | WebGpuInterop.BufferUsageCopyDst);
            WebGpuInterop.WriteBuffer(_device.Device, indexBuffer, 0, indexBytes);

            buffers = new GeometryBuffers(vertexBuffer, indexBuffer, indices.Length, geometry.Version);
            _geometries[geometry] = buffers;
        }

        buffers.IsUsed = true;
        return buffers;
    }

    private JSObject AcquireInstances(InstancedMesh mesh)
    {
        if (_instances.TryGetValue(mesh, out VersionedBuffer? buffer) && buffer.Version != mesh.Version)
        {
            buffer.Dispose();
            buffer = null;
        }

        if (buffer is null)
        {
            ReadOnlySpan<byte> instanceBytes = MemoryMarshal.AsBytes(mesh.GetInstances());
            int size = Math.Max(instanceBytes.Length, Unsafe.SizeOf<MeshInstance>());
            JSObject gpuBuffer = WebGpuInterop.CreateBuffer(
                _device.Device, size, WebGpuInterop.BufferUsageStorage | WebGpuInterop.BufferUsageCopyDst);
            if (!instanceBytes.IsEmpty)
            {
                WebGpuInterop.WriteBuffer(_device.Device, gpuBuffer, 0, instanceBytes);
            }

            buffer = new VersionedBuffer(gpuBuffer, mesh.Version);
            _instances[mesh] = buffer;
        }

        buffer.IsUsed = true;
        return buffer.Buffer;
    }

    private static Vector2 GetTexel(int pixelWidth, int pixelHeight)
    {
        return new Vector2(1f / pixelWidth, 1f / pixelHeight);
    }

    private static void MarkUnused<TKey, TValue>(Dictionary<TKey, TValue> buffers)
        where TKey : notnull
        where TValue : IFrameResource
    {
        foreach (TValue value in buffers.Values)
        {
            value.IsUsed = false;
        }
    }

    private static void ReleaseUnused<TKey, TValue>(Dictionary<TKey, TValue> buffers)
        where TKey : notnull
        where TValue : IDisposable, IFrameResource
    {
        List<TKey>? unused = null;
        foreach (KeyValuePair<TKey, TValue> entry in buffers)
        {
            if (!entry.Value.IsUsed)
            {
                unused ??= [];
                unused.Add(entry.Key);
            }
        }

        if (unused is null)
        {
            return;
        }

        foreach (TKey key in unused)
        {
            buffers[key].Dispose();
            buffers.Remove(key);
        }
    }

    private static void DestroyBuffer(ref JSObject? buffer)
    {
        if (buffer is JSObject obj)
        {
            buffer = null;
            WebGpuInterop.DestroyBuffer(obj);
            obj.Dispose();
        }
    }

    private interface IFrameResource
    {
        bool IsUsed { get; set; }
    }

    private sealed class GeometryBuffers(JSObject vertexBuffer, JSObject indexBuffer, int indexCount, int version)
        : IDisposable, IFrameResource
    {
        public JSObject VertexBuffer { get; } = vertexBuffer;
        public JSObject IndexBuffer { get; } = indexBuffer;
        public int IndexCount { get; } = indexCount;
        public int Version { get; } = version;
        public bool IsUsed { get; set; }

        public void Dispose()
        {
            WebGpuInterop.DestroyBuffer(VertexBuffer);
            WebGpuInterop.DestroyBuffer(IndexBuffer);
            VertexBuffer.Dispose();
            IndexBuffer.Dispose();
        }
    }

    private sealed class VersionedBuffer(JSObject buffer, int version) : IDisposable, IFrameResource
    {
        public JSObject Buffer { get; } = buffer;
        public int Version { get; } = version;
        public bool IsUsed { get; set; }

        public void Dispose()
        {
            WebGpuInterop.DestroyBuffer(Buffer);
            Buffer.Dispose();
        }
    }

    private sealed class RenderTarget : IDisposable
    {
        private readonly JSObject _msaaTexture;
        private readonly JSObject _depthTexture;
        private readonly JSObject? _hdrMsaaTexture;
        private readonly JSObject? _hdrResolveTexture;
        private readonly JSObject? _shaftTexture;

        public RenderTarget(JSObject device, string preferredFormat, int pixelWidth, int pixelHeight, bool isHdr)
        {
            PixelWidth = pixelWidth;
            PixelHeight = pixelHeight;
            IsHdr = isHdr;

            _msaaTexture = WebGpuInterop.CreateTexture(
                device, pixelWidth, pixelHeight, preferredFormat,
                WebGpuInterop.TextureUsageRenderAttachment, WebGpuScenePipeline.SampleCount);
            MsaaView = WebGpuInterop.CreateTextureView(_msaaTexture);

            _depthTexture = WebGpuInterop.CreateTexture(
                device, pixelWidth, pixelHeight, WebGpuScenePipeline.DepthFormat,
                WebGpuInterop.TextureUsageRenderAttachment, WebGpuScenePipeline.SampleCount);
            DepthView = WebGpuInterop.CreateTextureView(_depthTexture);

            if (isHdr)
            {
                _hdrMsaaTexture = WebGpuInterop.CreateTexture(
                    device, pixelWidth, pixelHeight, WebGpuScenePipeline.HdrFormat,
                    WebGpuInterop.TextureUsageRenderAttachment, WebGpuScenePipeline.SampleCount);
                HdrMsaaView = WebGpuInterop.CreateTextureView(_hdrMsaaTexture);

                _hdrResolveTexture = WebGpuInterop.CreateTexture(
                    device, pixelWidth, pixelHeight, WebGpuScenePipeline.HdrFormat,
                    WebGpuInterop.TextureUsageRenderAttachment | WebGpuInterop.TextureUsageTextureBinding, 1);
                HdrResolveView = WebGpuInterop.CreateTextureView(_hdrResolveTexture);

                _shaftTexture = WebGpuInterop.CreateTexture(
                    device, Math.Max(1, pixelWidth / 2), Math.Max(1, pixelHeight / 2), WebGpuScenePipeline.HdrFormat,
                    WebGpuInterop.TextureUsageRenderAttachment | WebGpuInterop.TextureUsageTextureBinding, 1);
                ShaftView = WebGpuInterop.CreateTextureView(_shaftTexture);

                GlowLevels = new GlowLevel[GlowLevelCount];
                int w = pixelWidth;
                int h = pixelHeight;
                for (int i = 0; i < GlowLevelCount; i++)
                {
                    w = Math.Max(1, w / 2);
                    h = Math.Max(1, h / 2);
                    JSObject tex = WebGpuInterop.CreateTexture(
                        device, w, h, WebGpuScenePipeline.HdrFormat,
                        WebGpuInterop.TextureUsageRenderAttachment | WebGpuInterop.TextureUsageTextureBinding, 1);
                    GlowLevels[i] = new GlowLevel(tex, WebGpuInterop.CreateTextureView(tex), new Vector2(1f / w, 1f / h));
                }
            }
        }

        public int PixelWidth { get; }
        public int PixelHeight { get; }
        public bool IsHdr { get; }
        public JSObject MsaaView { get; }
        public JSObject DepthView { get; }
        public JSObject? HdrMsaaView { get; }
        public JSObject? HdrResolveView { get; }
        public JSObject? ShaftView { get; }
        public GlowLevel[]? GlowLevels { get; }

        public void Dispose()
        {
            MsaaView.Dispose();
            DepthView.Dispose();
            WebGpuInterop.DestroyTexture(_msaaTexture);
            WebGpuInterop.DestroyTexture(_depthTexture);
            _msaaTexture.Dispose();
            _depthTexture.Dispose();

            HdrMsaaView?.Dispose();
            HdrResolveView?.Dispose();
            ShaftView?.Dispose();
            DestroyTexture(_hdrMsaaTexture);
            DestroyTexture(_hdrResolveTexture);
            DestroyTexture(_shaftTexture);

            if (GlowLevels is not null)
            {
                foreach (GlowLevel level in GlowLevels)
                {
                    level.Dispose();
                }
            }
        }

        private static void DestroyTexture(JSObject? texture)
        {
            if (texture is JSObject obj)
            {
                WebGpuInterop.DestroyTexture(obj);
                obj.Dispose();
            }
        }
    }

    private sealed class GlowLevel(JSObject texture, JSObject view, Vector2 texel) : IDisposable
    {
        public JSObject View { get; } = view;
        public Vector2 Texel { get; } = texel;

        public void Dispose()
        {
            View.Dispose();
            WebGpuInterop.DestroyTexture(texture);
            texture.Dispose();
        }
    }
}
