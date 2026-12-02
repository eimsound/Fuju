using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Interop.WebGpu;
using static Fuju.Interop.WebGpu.WebGpuApi;

namespace Fuju.Web.Graphics.WebGpu;

/// <summary>
/// The coverage pass of a frame's paths (see "Paths" in <c>fuju_common.wgsl</c>): before anything else is drawn, every
/// piece of every path is filled into a 4x multisampled R8 texture with an 8-bit stencil, inside the rectangle
/// <see cref="PathCoverageLayout"/> gave the path, one render pass per layer of the coverage array texture the path
/// batches read, each resolving into its layer.
/// </summary>
internal sealed unsafe partial class WebGpuRenderer
{
    private readonly PathCoverageLayout _pathLayout = new();
    private byte[] _pathCopy = [];
    private InstanceBuffer _paths;
    private WGPUBuffer _pathVertices;
    private int _pathVertexCapacity;
    private WGPUTexture _pathCoverage;
    private WGPUTextureView _pathCoverageView;
    private WGPUTextureView[] _pathLayerViews = [];
    private WGPUTexture _pathSamples;
    private WGPUTextureView _pathSamplesView;
    private WGPUTexture _pathStencil;
    private WGPUTextureView _pathStencilView;
    private WGPUBindGroup _pathGroup;
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;

    /// <summary>
    /// Lays out the scene's paths and uploads the renderer's copy of them, with each path's coverage layer and offset
    /// written in (<see cref="PathCoverageLayout.WriteOffsets"/>). Returns whether the buffer was replaced.
    /// </summary>
    private bool UploadPaths(Scene scene, PixelSize size)
    {
        ReadOnlySpan<byte> paths = MemoryMarshal.AsBytes(scene.PathFills);
        if (paths.IsEmpty)
            return Upload(ref _paths, paths, 0, Shaders.PathStride);

        _pathLayout.Build(scene, size, MaxTextureSize);
        if (_pathCopy.Length < paths.Length)
            _pathCopy = new byte[(int)BitOperations.RoundUpToPowerOf2((uint)paths.Length)];
        Span<byte> copy = _pathCopy.AsSpan(0, paths.Length);
        paths.CopyTo(copy);
        _pathLayout.WriteOffsets(copy);
        return Upload(ref _paths, copy, scene.PathFills.Length, Shaders.PathStride);
    }

    /// <summary>
    /// Encodes the coverage passes of the paths <see cref="UploadPaths"/> laid out, one per layer of the coverage texture.
    /// The texture exists afterwards even when no path is drawn, so that every path batch binds a valid one.
    /// </summary>
    private void EncodePaths(WGPUCommandEncoder encoder, Scene scene)
    {
        PathCoverageLayout paths = _pathLayout;
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        if (draws.IsEmpty)
            return;

        ReadOnlySpan<byte> vertices = MemoryMarshal.AsBytes(paths.Vertices);
        if (_pathVertexCapacity < vertices.Length)
        {
            ReleaseBuffer(ref _pathVertices);
            int capacity = (int)Math.Max(4096, BitOperations.RoundUpToPowerOf2((uint)vertices.Length));
            WGPUBufferDescriptor descriptor = default;
            descriptor.Usage = WGPUBufferUsage.Vertex | WGPUBufferUsage.CopyDst;
            descriptor.Size = (ulong)capacity;
            _pathVertices = wgpuDeviceCreateBuffer(_gpu.Device, &descriptor);
            _pathVertexCapacity = capacity;
        }
        fixed (byte* data = vertices)
            wgpuQueueWriteBuffer(_gpu.Queue, _pathVertices, 0, data, (nuint)vertices.Length);

        // The triangles' points are in texels of the target: its size is the viewport, its origin zero.
        Shaders.Uniforms uniforms = new()
        {
            ViewportWidth = _pathTargetWidth,
            ViewportHeight = _pathTargetHeight,
            ClipCount = (uint)scene.Clips.Length,
        };
        uint offset = Push(ref _passUniforms, PassSlot, uniforms);
        int first = 0;
        while (first < draws.Length)
        {
            int layer = draws[first].Layer, end = first;
            while (end < draws.Length && draws[end].Layer == layer)
                end++;
            EncodePathLayer(encoder, draws.Slice(first, end - first), layer, offset);
            first = end;
        }
    }

    private void EncodePathLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathCoverageDraw> draws, int layer, uint uniformOffset)
    {
        WGPURenderPassColorAttachment color = default;
        color.View = _pathSamplesView;
        color.DepthSlice = DepthSliceUndefined;
        color.ResolveTarget = _pathLayerViews[layer];
        color.LoadOp = WGPULoadOp.Clear;
        color.StoreOp = WGPUStoreOp.Discard;
        WGPURenderPassDepthStencilAttachment stencil = default;
        stencil.View = _pathStencilView;
        stencil.StencilLoadOp = WGPULoadOp.Clear;
        stencil.StencilStoreOp = WGPUStoreOp.Discard;
        stencil.StencilClearValue = 0;
        WGPURenderPassDescriptor descriptor = default;
        descriptor.ColorAttachmentCount = 1;
        descriptor.ColorAttachments = &color;
        descriptor.DepthStencilAttachment = &stencil;
        WGPURenderPassEncoder pass = wgpuCommandEncoderBeginRenderPass(encoder, &descriptor);

        wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &uniformOffset);
        wgpuRenderPassEncoderSetVertexBuffer(pass, 0, _pathVertices, 0, WholeSize);
        for (int i = 0; i < draws.Length; i++)
        {
            PathCoverageDraw draw = draws[i];
            var r = draw.Scissor;
            wgpuRenderPassEncoderSetScissorRect(pass, (uint)r.X, (uint)r.Y, (uint)r.Width, (uint)r.Height);

            wgpuRenderPassEncoderSetPipeline(pass, draw.EvenOdd ? _gpu.PathEvenOddPipeline : _gpu.PathNonZeroPipeline);
            wgpuRenderPassEncoderDraw(pass, (uint)draw.VertexCount, 1, (uint)draw.VertexStart, 0);

            WGPUColor alpha = new() { R = draw.Alpha, G = draw.Alpha, B = draw.Alpha, A = draw.Alpha };
            wgpuRenderPassEncoderSetPipeline(pass, _gpu.PathCoverPipeline);
            wgpuRenderPassEncoderSetBlendConstant(pass, &alpha);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        }

        EndPass(pass);
    }

    /// <summary>
    /// The coverage array texture, at least <paramref name="width"/> by <paramref name="height"/> texels by
    /// <paramref name="layers"/> layers, and the multisampled colour and stencil textures each layer is resolved from:
    /// grown by powers of two, never shrunk.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers)
    {
        int h = 64;
        while (h < height && h < MaxTextureSize)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (!_pathCoverage.IsNull && _pathTargetWidth >= width && _pathTargetHeight >= h && _pathTargetLayers >= l)
            return;

        width = Math.Max(width, _pathTargetWidth);
        h = Math.Max(h, _pathTargetHeight);
        l = Math.Max(l, _pathTargetLayers);
        ReleasePathTargets();
        _pathCoverage = CreatePathTexture(WGPUTextureFormat.R8Unorm, width, h, l, 1, WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.TextureBinding);
        _pathSamples = CreatePathTexture(WGPUTextureFormat.R8Unorm, width, h, 1, Shaders.PathSampleCount, WGPUTextureUsage.RenderAttachment);
        _pathStencil = CreatePathTexture(WGPUTextureFormat.Stencil8, width, h, 1, Shaders.PathSampleCount, WGPUTextureUsage.RenderAttachment);
        _pathSamplesView = wgpuTextureCreateView(_pathSamples, null);
        _pathStencilView = wgpuTextureCreateView(_pathStencil, null);

        WGPUTextureViewDescriptor view = default;
        view.Dimension = WGPUTextureViewDimension.D2Array;
        view.MipLevelCount = 1;
        view.ArrayLayerCount = (uint)l;
        view.Aspect = WGPUTextureAspect.All;
        _pathCoverageView = wgpuTextureCreateView(_pathCoverage, &view);
        if (_pathLayerViews.Length < l)
            _pathLayerViews = new WGPUTextureView[l];
        view.Dimension = WGPUTextureViewDimension.D2;
        view.ArrayLayerCount = 1;
        for (int i = 0; i < l; i++)
        {
            view.BaseArrayLayer = (uint)i;
            _pathLayerViews[i] = wgpuTextureCreateView(_pathCoverage, &view);
        }

        WGPUBindGroupEntry entry = default;
        entry.Binding = 6;
        entry.TextureView = _pathCoverageView;
        _pathGroup = CreateGroup(_gpu.PathLayout, &entry, 1);
        _pathTargetWidth = width;
        _pathTargetHeight = h;
        _pathTargetLayers = l;
    }

    private WGPUTexture CreatePathTexture(WGPUTextureFormat format, int width, int height, int layers, int samples, WGPUTextureUsage usage)
    {
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = usage;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = (uint)layers };
        descriptor.Format = format;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = (uint)samples;
        return wgpuDeviceCreateTexture(_gpu.Device, &descriptor);
    }

    /// <summary>Releases the coverage textures, their views and bind group, and the buffers of the paths and their points.</summary>
    private void ReleasePathObjects()
    {
        ReleasePathTargets();
        ReleaseBuffer(ref _paths.Buffer);
        _paths = default;
        ReleaseBuffer(ref _pathVertices);
        _pathVertexCapacity = 0;
    }

    private void ReleasePathTargets()
    {
        if (!_pathGroup.IsNull) wgpuBindGroupRelease(_pathGroup);
        for (int i = 0; i < _pathTargetLayers; i++)
        {
            if (!_pathLayerViews[i].IsNull) wgpuTextureViewRelease(_pathLayerViews[i]);
            _pathLayerViews[i] = default;
        }
        if (!_pathCoverageView.IsNull) wgpuTextureViewRelease(_pathCoverageView);
        if (!_pathSamplesView.IsNull) wgpuTextureViewRelease(_pathSamplesView);
        if (!_pathStencilView.IsNull) wgpuTextureViewRelease(_pathStencilView);
        ReleaseTexture(ref _pathCoverage);
        ReleaseTexture(ref _pathSamples);
        ReleaseTexture(ref _pathStencil);
        _pathGroup = default;
        _pathCoverageView = _pathSamplesView = _pathStencilView = default;
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
    }

    private static void ReleaseTexture(ref WGPUTexture texture)
    {
        if (!texture.IsNull)
        {
            wgpuTextureDestroy(texture);
            wgpuTextureRelease(texture);
        }
        texture = default;
    }
}
