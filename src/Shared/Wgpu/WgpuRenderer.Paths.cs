using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>
/// The coverage pass of a frame's paths (see the "Paths" section of <c>Fuju.wgsl</c>): before anything else is drawn,
/// every piece of every path is filled into a 4x multisampled R8 target with an 8-bit stencil, inside the rectangle
/// <see cref="PathCoverageLayout"/> gave the path, one render pass per layer of the coverage array texture the path
/// batches read, each resolving into its layer.
/// </summary>
public sealed unsafe partial class WgpuRenderer
{
    /// <summary>The stride of the path array; equal to the C# and WGSL struct sizes.</summary>
    internal const int PathStride = 64;

    private readonly PathCoverageLayout _pathLayout = new();

    // The frame's copy of Scene.PathFills, with each path's coverage layer and offset written into it.
    private byte[] _pathCopy = [];

    // The triangles' points of the coverage pass, in texels: vertex buffer 0 of the stencil fills.
    private WGPUBuffer _pathVertices;
    private nuint _pathVertexCapacity;

    // Bind group 0 of the coverage pass: the frame's uniform buffer, at the pass's slot.
    private WGPUBindGroup _pathPassGroup;

    // The coverage array texture (a view of all its layers, bound by the path batches, and one view per layer, the
    // resolve targets) and the multisampled colour and stencil targets each layer is resolved from.
    private WGPUTexture _pathCoverage;
    private WGPUTextureView _pathCoverageView;
    private WGPUTextureView[] _pathLayerViews = [];
    private WGPUBindGroup _pathCoverageGroup;
    private WGPUTexture _pathSamples;
    private WGPUTextureView _pathSamplesView;
    private WGPUTexture _pathStencil;
    private WGPUTextureView _pathStencilView;
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;

    /// <summary>
    /// Lays out the scene's paths on the coverage texture for a frame of <paramref name="size"/> (only those touching
    /// <paramref name="damage"/> when only it is drawn) and returns the bytes of the renderer's copy of
    /// <see cref="Scene.PathFills"/>, which hold each path's coverage layer and offset; empty without paths.
    /// </summary>
    private ReadOnlySpan<byte> LayOutPaths(Scene scene, PixelSize size, ReadOnlySpan<PixelRect> damage)
    {
        ReadOnlySpan<byte> paths = MemoryMarshal.AsBytes(scene.PathFills);
        if (paths.IsEmpty)
            return default;
        _pathLayout.Build(scene, size, MaxTextureSize, damage);
        if (_pathCopy.Length < paths.Length)
            _pathCopy = new byte[System.Numerics.BitOperations.RoundUpToPowerOf2((uint)paths.Length)];
        Span<byte> copy = _pathCopy.AsSpan(0, paths.Length);
        paths.CopyTo(copy);
        _pathLayout.WriteOffsets(copy);
        return copy;
    }

    /// <summary>
    /// Encodes the coverage pass of the paths <see cref="LayOutPaths"/> laid out: a render pass per layer of the coverage
    /// texture, each draw of the layer a stencil fill and a cover inside the path's rectangle. The coverage texture exists
    /// afterwards whenever the scene has a path, so a path batch whose paths were all left out still binds one.
    /// </summary>
    private void EncodePaths(WGPUCommandEncoder encoder, Scene scene)
    {
        if (scene.PathFills.IsEmpty)
            return;
        PathCoverageLayout paths = _pathLayout;
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        if (draws.IsEmpty)
            return;

        ReadOnlySpan<byte> vertices = MemoryMarshal.AsBytes(paths.Vertices);
        EnsurePathVertexCapacity((nuint)vertices.Length);
        fixed (byte* data = vertices)
            wgpuQueueWriteBuffer(_context.Queue, _pathVertices, 0, data, (nuint)vertices.Length);

        // The pass's Uniforms: the target's size as the viewport and no origin, so that to_clip_space maps texels.
        Uniforms uniforms = new() { ViewportWidth = _pathTargetWidth, ViewportHeight = _pathTargetHeight };
        uint uniformOffset = PushUniforms(&uniforms, (uint)sizeof(Uniforms));
        WGPURenderPipeline nonZero = _context.GetPipeline(WGPUTextureFormat.R8Unorm, WgpuPipeline.PathNonZero);
        WGPURenderPipeline evenOdd = _context.GetPipeline(WGPUTextureFormat.R8Unorm, WgpuPipeline.PathEvenOdd);
        WGPURenderPipeline cover = _context.GetPipeline(WGPUTextureFormat.R8Unorm, WgpuPipeline.PathCover);

        int first = 0;
        while (first < draws.Length)
        {
            int layer = draws[first].Layer, end = first;
            while (end < draws.Length && draws[end].Layer == layer)
                end++;
            EncodePathLayer(encoder, draws[first..end], layer, uniformOffset, nonZero, evenOdd, cover);
            first = end;
        }
    }

    private void EncodePathLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathCoverageDraw> draws, int layer, uint uniformOffset,
        WGPURenderPipeline nonZero, WGPURenderPipeline evenOdd, WGPURenderPipeline cover)
    {
        // Only the resolve is kept, except on GL: wgpu's GL back end renders a pass whose multisampled colour is not
        // stored straight into the resolve target where the driver offers multisampled rendering to a texture, which
        // binds an array layer without its samples.
        WGPURenderPassColorAttachment color = default;
        color.View = _pathSamplesView;
        color.DepthSlice = DepthSliceUndefined;
        color.ResolveTarget = _pathLayerViews[layer];
        color.LoadOp = WGPULoadOp.Clear;
        color.StoreOp = _context.Backend == WgpuBackend.Gl ? WGPUStoreOp.Store : WGPUStoreOp.Discard;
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

        // The stencil reference stays zero, its value at the start of a pass, against which the cover compares.
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _pathPassGroup, 1, &uniformOffset);
        wgpuRenderPassEncoderSetVertexBuffer(pass, 0, _pathVertices, 0, WholeSize);
        for (int i = 0; i < draws.Length; i++)
        {
            PathCoverageDraw draw = draws[i];
            PixelRect r = draw.Scissor;
            wgpuRenderPassEncoderSetScissorRect(pass, (uint)r.X, (uint)r.Y, (uint)r.Width, (uint)r.Height);

            wgpuRenderPassEncoderSetPipeline(pass, draw.EvenOdd ? evenOdd : nonZero);
            wgpuRenderPassEncoderDraw(pass, (uint)draw.VertexCount, 1, (uint)draw.VertexStart, 0);

            WGPUColor alpha = new() { R = draw.Alpha, G = draw.Alpha, B = draw.Alpha, A = draw.Alpha };
            wgpuRenderPassEncoderSetPipeline(pass, cover);
            wgpuRenderPassEncoderSetBlendConstant(pass, &alpha);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        }

        // The whole target again before the pass ends: wgpu's GL back end resolves with a framebuffer blit, which the
        // last scissor rectangle would cut to that draw's.
        wgpuRenderPassEncoderSetScissorRect(pass, 0, 0, (uint)_pathTargetWidth, (uint)_pathTargetHeight);
        EndPass(pass);
    }

    /// <summary>Grows the vertex buffer of the coverage pass to at least <paramref name="bytes"/>, by powers of two.</summary>
    private void EnsurePathVertexCapacity(nuint bytes)
    {
        if (!_pathVertices.IsNull && _pathVertexCapacity >= bytes)
            return;
        nuint capacity = (nuint)System.Numerics.BitOperations.RoundUpToPowerOf2(Math.Max((ulong)bytes, 4096));
        if (!_pathVertices.IsNull)
            wgpuBufferRelease(_pathVertices);
        WGPUBufferDescriptor descriptor = default;
        descriptor.Usage = WGPUBufferUsage.Vertex | WGPUBufferUsage.CopyDst;
        descriptor.Size = capacity;
        _pathVertices = wgpuDeviceCreateBuffer(_context.Device, &descriptor);
        _pathVertexCapacity = capacity;
        _context.ThrowIfFailed("creating the paths' vertex buffer");
    }

    /// <summary>
    /// The coverage array texture, at least <paramref name="width"/> by <paramref name="height"/> texels by
    /// <paramref name="layers"/> layers, and the multisampled colour and stencil targets each layer is resolved from:
    /// grown by powers of two, never shrunk. The texture has two layers at least: wgpu's GL back end makes a texture of
    /// one layer a plain 2D texture, which cannot be bound as an array.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers)
    {
        int h = 64;
        while (h < height && h < MaxTextureSize)
            h *= 2;
        h = Math.Min(h, MaxTextureSize);
        int l = 2;
        while (l < layers)
            l *= 2;
        if (!_pathCoverage.IsNull && _pathTargetWidth >= width && _pathTargetHeight >= h && _pathTargetLayers >= l)
            return;

        width = Math.Max(width, _pathTargetWidth);
        h = Math.Max(h, _pathTargetHeight);
        l = Math.Max(l, _pathTargetLayers);
        ReleasePathTargets();

        _pathCoverage = CreatePathTexture(WGPUTextureFormat.R8Unorm, width, h, l, 1, WGPUTextureUsage.TextureBinding | WGPUTextureUsage.RenderAttachment);
        WGPUTextureViewDescriptor view = default;
        view.Format = WGPUTextureFormat.R8Unorm;
        view.Dimension = WGPUTextureViewDimension.D2Array;
        view.MipLevelCount = 1;
        view.ArrayLayerCount = (uint)l;
        view.Aspect = WGPUTextureAspect.All;
        _pathCoverageView = wgpuTextureCreateView(_pathCoverage, &view);
        _pathLayerViews = new WGPUTextureView[l];
        view.Dimension = WGPUTextureViewDimension.D2;
        view.ArrayLayerCount = 1;
        for (int i = 0; i < l; i++)
        {
            view.BaseArrayLayer = (uint)i;
            _pathLayerViews[i] = wgpuTextureCreateView(_pathCoverage, &view);
        }

        WGPUBindGroupEntry entry = default;
        entry.Binding = WgpuContext.PathCoverageBinding;
        entry.TextureView = _pathCoverageView;
        WGPUBindGroupDescriptor group = default;
        group.Layout = _context.PathCoverageLayout;
        group.EntryCount = 1;
        group.Entries = &entry;
        _pathCoverageGroup = wgpuDeviceCreateBindGroup(_context.Device, &group);

        _pathSamples = CreatePathTexture(WGPUTextureFormat.R8Unorm, width, h, 1, WgpuContext.PathSampleCount, WGPUTextureUsage.RenderAttachment);
        _pathSamplesView = wgpuTextureCreateView(_pathSamples, null);
        _pathStencil = CreatePathTexture(WgpuContext.PathStencilFormat, width, h, 1, WgpuContext.PathSampleCount, WGPUTextureUsage.RenderAttachment);
        _pathStencilView = wgpuTextureCreateView(_pathStencil, null);
        _pathTargetWidth = width;
        _pathTargetHeight = h;
        _pathTargetLayers = l;
        _context.ThrowIfFailed("creating the paths' coverage targets");
    }

    private WGPUTexture CreatePathTexture(WGPUTextureFormat format, int width, int height, int layers, uint samples, WGPUTextureUsage usage)
    {
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = usage;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = (uint)layers };
        descriptor.Format = format;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = samples;
        return wgpuDeviceCreateTexture(_context.Device, &descriptor);
    }

    /// <summary>Makes bind group 0 of the coverage pass, on the frame's uniform buffer.</summary>
    private void CreatePathPassGroup()
    {
        WGPUBindGroupEntry entry = default;
        entry.Binding = 0;
        entry.Buffer = _uniformBuffer;
        entry.Size = (ulong)sizeof(Uniforms);
        WGPUBindGroupDescriptor descriptor = default;
        descriptor.Layout = _context.PathPassLayout;
        descriptor.EntryCount = 1;
        descriptor.Entries = &entry;
        ReleaseGroup(ref _pathPassGroup);
        _pathPassGroup = wgpuDeviceCreateBindGroup(_context.Device, &descriptor);
    }

    /// <summary>Releases the coverage targets; they are made again, empty, by the next frame with a path.</summary>
    private void ReleasePathTargets()
    {
        ReleaseGroup(ref _pathCoverageGroup);
        foreach (WGPUTextureView layer in _pathLayerViews)
        {
            if (!layer.IsNull)
                wgpuTextureViewRelease(layer);
        }
        _pathLayerViews = [];
        if (!_pathCoverageView.IsNull)
            wgpuTextureViewRelease(_pathCoverageView);
        if (!_pathCoverage.IsNull)
            wgpuTextureRelease(_pathCoverage);
        if (!_pathSamplesView.IsNull)
            wgpuTextureViewRelease(_pathSamplesView);
        if (!_pathSamples.IsNull)
            wgpuTextureRelease(_pathSamples);
        if (!_pathStencilView.IsNull)
            wgpuTextureViewRelease(_pathStencilView);
        if (!_pathStencil.IsNull)
            wgpuTextureRelease(_pathStencil);
        _pathCoverageView = _pathSamplesView = _pathStencilView = default;
        _pathCoverage = _pathSamples = _pathStencil = default;
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
    }

    /// <summary>Releases everything of the paths on the device: the targets, the vertex buffer and the pass's bind group.</summary>
    private void ReleasePathObjects()
    {
        ReleasePathTargets();
        ReleaseGroup(ref _pathPassGroup);
        if (!_pathVertices.IsNull)
            wgpuBufferRelease(_pathVertices);
        _pathVertices = default;
        _pathVertexCapacity = 0;
    }
}
