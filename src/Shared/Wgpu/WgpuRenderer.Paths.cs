using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>
/// The passes of a frame's paths (see the "Paths" section of <c>Fuju.wgsl</c>), before anything else is drawn, inside the
/// rectangles <see cref="PathCoverageLayout"/> gave the paths, one render pass of each per layer of the array textures the
/// path batches read: every piece of every path filled with one colour, and every silhouette of a shadow, into a 4x
/// multisampled R8 target with an 8-bit stencil, resolved into the coverage texture; the silhouettes blurred along their
/// rows into the blur texture; and the pictures of the colour paths into a 4x multisampled RGBA8 target with the same
/// stencil, resolved into the colour texture. A draw's <see cref="PathPaintUniforms"/> take a slot each of the frame's
/// uniform buffer, reached with a dynamic offset.
/// </summary>
public sealed unsafe partial class WgpuRenderer
{
    /// <summary>The stride of the path array; equal to the C# and WGSL struct sizes.</summary>
    internal const int PathStride = 64;

    private readonly PathCoverageLayout _pathLayout = new();

    // The frame's copy of Scene.PathFills, with whether each path is a colour path, its layer and its offset written into it.
    private byte[] _pathCopy = [];

    // The triangles' points of the coverage and colour passes, in texels: vertex buffer 0 of the stencil fills.
    private WGPUBuffer _pathVertices;
    private nuint _pathVertexCapacity;

    // Bind group 0 of the paths' passes: the frame's uniform buffer, at the pass's slot and at a draw's PathPaintUniforms.
    private WGPUBindGroup _pathPassGroup;

    // The coverage array texture (a view of all its layers, and one view per layer, the resolve targets) and the
    // multisampled colour and stencil targets each layer is resolved from; bind group 1 of the path batches (the
    // coverage and colour textures) and of the blur pass (the coverage texture).
    private WGPUTexture _pathCoverage;
    private WGPUTextureView _pathCoverageView;
    private WGPUTextureView[] _pathLayerViews = [];
    private WGPUBindGroup _pathCoverageGroup;
    private WGPUBindGroup _pathCoverageSourceGroup;
    private WGPUTexture _dummyPathCoverage;
    private WGPUTextureView _dummyPathCoverageView;
    private uint _pathCoverageGeneration;
    private WGPUTexture _pathSamples;
    private WGPUTextureView _pathSamplesView;
    private WGPUTexture _pathStencil;
    private WGPUTextureView _pathStencilView;
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;

    // The colour array texture (every layer, and one view per layer, the resolve targets of the colour pass) and the
    // multisampled RGBA8 target each layer is resolved from; a placeholder of a texel while no colour path is drawn.
    private WGPUTexture _pathColor;
    private WGPUTextureView _pathColorView;
    private WGPUTextureView[] _pathColorLayerViews = [];
    private WGPUTexture _pathColorSamples;
    private WGPUTextureView _pathColorSamplesView;
    private int _pathColorLayers;

    // The blur array texture (every layer, and one view per layer, the targets of the blur pass) and bind group 1 of the
    // colour pass, which reads it; none until a shadow is drawn.
    private WGPUTexture _pathBlur;
    private WGPUTextureView _pathBlurView;
    private WGPUTextureView[] _pathBlurLayerViews = [];
    private WGPUBindGroup _pathBlurGroup;
    private int _pathBlurLayers;

    /// <summary>
    /// Lays out the scene's paths and layer masks on the path textures for a frame of <paramref name="size"/> (only
    /// those touching <paramref name="damage"/> when only it is drawn) and returns the bytes of the renderer's copy of
    /// <see cref="Scene.PathFills"/>, which hold whether each path is a colour path, its layer and its offset; empty
    /// without <see cref="Scene.PathFills"/>.
    /// </summary>
    private ReadOnlySpan<byte> LayOutPaths(Scene scene, PixelSize size, ReadOnlySpan<PixelRect> damage)
    {
        ReadOnlySpan<byte> paths = MemoryMarshal.AsBytes(scene.PathFills);
        if (paths.IsEmpty && scene.LayerMasks.IsEmpty)
            return default;
        _pathLayout.Build(scene, size, MaxTextureSize, damage);
        if (paths.IsEmpty)
            return default;
        if (_pathCopy.Length < paths.Length)
            _pathCopy = new byte[System.Numerics.BitOperations.RoundUpToPowerOf2((uint)paths.Length)];
        Span<byte> copy = _pathCopy.AsSpan(0, paths.Length);
        paths.CopyTo(copy);
        _pathLayout.WriteOffsets(copy);
        return copy;
    }

    /// <summary>The number of <see cref="PathPaintUniforms"/> the paths <see cref="LayOutPaths"/> laid out for this scene use.</summary>
    private int PathPaintCount(Scene scene) => scene.PathFills.IsEmpty && scene.LayerMasks.IsEmpty ? 0 : _pathLayout.Uniforms.Length;

    /// <summary>
    /// Encodes the passes of the paths <see cref="LayOutPaths"/> laid out, a render pass per layer of each: the coverage
    /// pass, each draw a stencil fill and a cover inside the path's rectangle; the blur pass, each draw a quad; and the
    /// colour pass, each draw a stencil fill or a quad. The coverage and colour textures exist afterwards whenever the
    /// scene has a path or layer mask, so a path batch or masked composite whose items were all left out still binds them.
    /// </summary>
    private void EncodePaths(WGPUCommandEncoder encoder, Scene scene)
    {
        if (scene.PathFills.IsEmpty && scene.LayerMasks.IsEmpty)
            return;
        PathCoverageLayout paths = _pathLayout;
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount, paths.ColorLayerCount, paths.BlurLayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        ReadOnlySpan<PathBlurDraw> blurDraws = paths.BlurDraws;
        ReadOnlySpan<PathColorDraw> colorDraws = paths.ColorDraws;
        if (draws.IsEmpty && colorDraws.IsEmpty)
            return;

        ReadOnlySpan<byte> vertices = MemoryMarshal.AsBytes(paths.Vertices);
        EnsurePathVertexCapacity((nuint)vertices.Length);
        fixed (byte* data = vertices)
            wgpuQueueWriteBuffer(_context.Queue, _pathVertices, 0, data, (nuint)vertices.Length);

        // The passes' Uniforms: the targets' size as the viewport and no origin, so that to_clip_space maps texels. Then
        // every draw's PathPaintUniforms, in their order, a slot each.
        Uniforms uniforms = new() { ViewportWidth = _pathTargetWidth, ViewportHeight = _pathTargetHeight };
        uint* offsets = stackalloc uint[2];
        offsets[0] = PushUniforms(&uniforms, (uint)sizeof(Uniforms));
        offsets[1] = 0;
        ReadOnlySpan<PathPaintUniforms> paints = paths.Uniforms;
        uint paintStart = 0;
        fixed (PathPaintUniforms* paint = paints)
        {
            for (int i = 0; i < paints.Length; i++)
            {
                uint offset = PushUniforms(paint + i, (uint)sizeof(PathPaintUniforms));
                if (i == 0)
                    paintStart = offset;
            }
        }

        uint paintSlot = (uint)Slot(sizeof(PathPaintUniforms));

        if (!draws.IsEmpty)
        {
            WGPURenderPipeline nonZero = _context.GetPipeline(WGPUTextureFormat.R8Unorm, WgpuPipeline.PathNonZero);
            WGPURenderPipeline evenOdd = _context.GetPipeline(WGPUTextureFormat.R8Unorm, WgpuPipeline.PathEvenOdd);
            WGPURenderPipeline cover = _context.GetPipeline(WGPUTextureFormat.R8Unorm, WgpuPipeline.PathCover);
            for (int first = 0, end; first < draws.Length; first = end)
            {
                int layer = draws[first].Layer;
                for (end = first; end < draws.Length && draws[end].Layer == layer; end++)
                {
                }

                EncodePathLayer(encoder, draws[first..end], layer, offsets, nonZero, evenOdd, cover);
            }
        }

        for (int first = 0, end; first < blurDraws.Length; first = end)
        {
            int layer = blurDraws[first].Layer;
            for (end = first; end < blurDraws.Length && blurDraws[end].Layer == layer; end++)
            {
            }

            EncodeBlurLayer(encoder, blurDraws[first..end], layer, offsets, paintStart, paintSlot);
        }

        for (int first = 0, end; first < colorDraws.Length; first = end)
        {
            int layer = colorDraws[first].Layer;
            for (end = first; end < colorDraws.Length && colorDraws[end].Layer == layer; end++)
            {
            }

            EncodeColorLayer(encoder, colorDraws[first..end], layer, offsets, paintStart, paintSlot);
        }
    }

    private void EncodePathLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathCoverageDraw> draws, int layer, uint* offsets,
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
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _pathPassGroup, 2, offsets);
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

    /// <summary>
    /// The blur pass of a layer: each silhouette blurred along its rows into the layer of the blur texture, reading the
    /// coverage texture; <paramref name="offsets"/> are bind group 0's, the second set per draw.
    /// </summary>
    private void EncodeBlurLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathBlurDraw> draws, int layer, uint* offsets, uint paintStart, uint paintSlot)
    {
        WGPURenderPassColorAttachment color = default;
        color.View = _pathBlurLayerViews[layer];
        color.DepthSlice = DepthSliceUndefined;
        color.LoadOp = WGPULoadOp.Clear;
        color.StoreOp = WGPUStoreOp.Store;
        WGPURenderPassDescriptor descriptor = default;
        descriptor.ColorAttachmentCount = 1;
        descriptor.ColorAttachments = &color;
        WGPURenderPassEncoder pass = wgpuCommandEncoderBeginRenderPass(encoder, &descriptor);

        wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(WGPUTextureFormat.R8Unorm, WgpuPipeline.PathBlur));
        wgpuRenderPassEncoderSetBindGroup(pass, 1, _pathCoverageSourceGroup, 0, null);
        for (int i = 0; i < draws.Length; i++)
        {
            PathBlurDraw draw = draws[i];
            PixelRect r = draw.Scissor;
            wgpuRenderPassEncoderSetScissorRect(pass, (uint)r.X, (uint)r.Y, (uint)r.Width, (uint)r.Height);
            offsets[1] = paintStart + (uint)draw.Uniforms * paintSlot;
            wgpuRenderPassEncoderSetBindGroup(pass, 0, _pathPassGroup, 2, offsets);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        }

        EndPass(pass);
    }

    /// <summary>
    /// The colour pass of a layer: each colour path's pieces and paints, resolved into the layer of the colour texture;
    /// <paramref name="offsets"/> are bind group 0's, the second set per paint and shadow.
    /// </summary>
    private void EncodeColorLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathColorDraw> draws, int layer, uint* offsets, uint paintStart, uint paintSlot)
    {
        // Stored on GL for the reason the coverage pass gives.
        WGPURenderPassColorAttachment color = default;
        color.View = _pathColorSamplesView;
        color.DepthSlice = DepthSliceUndefined;
        color.ResolveTarget = _pathColorLayerViews[layer];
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

        // The stencil reference stays zero, as in the coverage pass. A shadow reads the blur texture; a paint reads
        // nothing, but the binding must hold a texture of its type. An image paint reads its own texture, bound as group 2.
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _pathPassGroup, 2, offsets);
        wgpuRenderPassEncoderSetBindGroup(pass, 1, _pathBlurGroup.IsNull ? _pathCoverageSourceGroup : _pathBlurGroup, 0, null);
        WGPUBindGroup dummyImage = DummyGroup(), boundImage = dummyImage;
        wgpuRenderPassEncoderSetBindGroup(pass, 2, dummyImage, 0, null);
        wgpuRenderPassEncoderSetVertexBuffer(pass, 0, _pathVertices, 0, WholeSize);
        const WGPUTextureFormat format = WGPUTextureFormat.RGBA8Unorm;
        for (int i = 0; i < draws.Length; i++)
        {
            PathColorDraw draw = draws[i];
            PixelRect r = draw.Scissor;
            wgpuRenderPassEncoderSetScissorRect(pass, (uint)r.X, (uint)r.Y, (uint)r.Width, (uint)r.Height);
            switch (draw.Kind)
            {
                case PathColorDrawKind.Stencil:
                    wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, draw.EvenOdd ? WgpuPipeline.PathEvenOdd : WgpuPipeline.PathNonZero));
                    wgpuRenderPassEncoderDraw(pass, (uint)draw.VertexCount, 1, (uint)draw.VertexStart, 0);
                    continue;

                case PathColorDrawKind.ResetStencil:
                    wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, WgpuPipeline.PathReset));
                    break;

                default:
                    wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, draw.Kind == PathColorDrawKind.Shadow ? WgpuPipeline.PathShadow
                        : draw.ZeroStencil ? WgpuPipeline.PathPaint : WgpuPipeline.PathPaintKeep));
                    offsets[1] = paintStart + (uint)draw.Uniforms * paintSlot;
                    if (draw.Kind == PathColorDrawKind.Paint && _pathLayout.Uniforms[draw.Uniforms].Kind == (uint)PathPaintKind.Image)
                    {
                        WGPUBindGroup image = LookUpTextureGroup(draw.Texture);
                        if (image.IsNull)
                        {
                            // A texture that does not exist paints nothing; the stencil is still zeroed where the draw would have.
                            if (draw.ZeroStencil)
                            {
                                wgpuRenderPassEncoderSetPipeline(pass, _context.GetPipeline(format, WgpuPipeline.PathReset));
                                wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
                            }

                            continue;
                        }

                        if (image.Handle != boundImage.Handle)
                        {
                            wgpuRenderPassEncoderSetBindGroup(pass, 2, image, 0, null);
                            boundImage = image;
                        }
                    }

                    wgpuRenderPassEncoderSetBindGroup(pass, 0, _pathPassGroup, 2, offsets);
                    break;
            }

            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        }

        // The whole target again before the pass ends, for the resolve on GL (see the coverage pass).
        wgpuRenderPassEncoderSetScissorRect(pass, 0, 0, (uint)_pathTargetWidth, (uint)_pathTargetHeight);
        EndPass(pass);
    }

    /// <summary>Grows the vertex buffer of the coverage and colour passes to at least <paramref name="bytes"/>, by powers of two.</summary>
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
    /// <paramref name="layers"/> layers, and the multisampled colour and stencil targets each layer is resolved from; the
    /// colour and blur array textures of the same size with the layers they need, and the multisampled target the colour
    /// texture is resolved from: grown by powers of two, never shrunk. Each array texture has two layers at least: wgpu's
    /// GL back end makes a texture of one layer a plain 2D texture, which cannot be bound as an array. Without colour
    /// paths the colour texture is a texel per layer, which the path batches still read.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers, int colorLayers, int blurLayers)
    {
        int h = 64;
        while (h < height && h < MaxTextureSize)
            h *= 2;
        h = Math.Min(h, MaxTextureSize);
        int l = PathLayers(layers);
        bool changed = false;
        if (_pathCoverage.IsNull || _pathTargetWidth < width || _pathTargetHeight < h || _pathTargetLayers < l)
        {
            width = Math.Max(width, _pathTargetWidth);
            h = Math.Max(h, _pathTargetHeight);
            l = Math.Max(l, _pathTargetLayers);
            ReleasePathTargets();

            _pathCoverage = CreatePathArray(WGPUTextureFormat.R8Unorm, width, h, l, WGPUTextureUsage.TextureBinding | WGPUTextureUsage.RenderAttachment,
                out _pathCoverageView, out _pathLayerViews);
            _pathCoverageGeneration++;
            _pathCoverageSourceGroup = CreatePathSourceGroup(_pathCoverageView);
            _pathSamples = CreatePathTexture(WGPUTextureFormat.R8Unorm, width, h, 1, WgpuContext.PathSampleCount, WGPUTextureUsage.RenderAttachment);
            _pathSamplesView = wgpuTextureCreateView(_pathSamples, null);
            _pathStencil = CreatePathTexture(WgpuContext.PathStencilFormat, width, h, 1, WgpuContext.PathSampleCount, WGPUTextureUsage.RenderAttachment);
            _pathStencilView = wgpuTextureCreateView(_pathStencil, null);
            _pathTargetWidth = width;
            _pathTargetHeight = h;
            _pathTargetLayers = l;
            changed = true;
        }

        if (_pathColor.IsNull || colorLayers > _pathColorLayers)
        {
            ReleasePathColor();
            if (colorLayers > 0)
            {
                int cl = PathLayers(colorLayers);
                _pathColor = CreatePathArray(WGPUTextureFormat.RGBA8Unorm, _pathTargetWidth, _pathTargetHeight, cl,
                    WGPUTextureUsage.TextureBinding | WGPUTextureUsage.RenderAttachment, out _pathColorView, out _pathColorLayerViews);
                _pathColorSamples = CreatePathTexture(WGPUTextureFormat.RGBA8Unorm, _pathTargetWidth, _pathTargetHeight, 1, WgpuContext.PathSampleCount,
                    WGPUTextureUsage.RenderAttachment);
                _pathColorSamplesView = wgpuTextureCreateView(_pathColorSamples, null);
                _pathColorLayers = cl;
            }
            else
            {
                _pathColor = CreatePathArray(WGPUTextureFormat.RGBA8Unorm, 1, 1, 2, WGPUTextureUsage.TextureBinding, out _pathColorView, out _);
            }

            changed = true;
        }

        if (blurLayers > _pathBlurLayers)
        {
            ReleasePathBlur();
            int bl = PathLayers(blurLayers);
            _pathBlur = CreatePathArray(WGPUTextureFormat.R8Unorm, _pathTargetWidth, _pathTargetHeight, bl,
                WGPUTextureUsage.TextureBinding | WGPUTextureUsage.RenderAttachment, out _pathBlurView, out _pathBlurLayerViews);
            _pathBlurGroup = CreatePathSourceGroup(_pathBlurView);
            _pathBlurLayers = bl;
        }

        if (changed)
        {
            WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[2];
            new Span<WGPUBindGroupEntry>(entries, 2).Clear();
            entries[0].Binding = WgpuContext.PathCoverageBinding;
            entries[0].TextureView = _pathCoverageView;
            entries[1].Binding = WgpuContext.PathColorBinding;
            entries[1].TextureView = _pathColorView;
            WGPUBindGroupDescriptor group = default;
            group.Layout = _context.PathCoverageLayout;
            group.EntryCount = 2;
            group.Entries = entries;
            ReleaseGroup(ref _pathCoverageGroup);
            _pathCoverageGroup = wgpuDeviceCreateBindGroup(_context.Device, &group);
        }

        _context.ThrowIfFailed("creating the paths' targets");
    }

    /// <summary>The layers of an array texture of the paths for <paramref name="layers"/>: a power of two, two at least.</summary>
    private static int PathLayers(int layers)
    {
        int l = 2;
        while (l < layers)
            l *= 2;
        return l;
    }

    /// <summary>An array texture of the paths, a view of all its layers and, when it is rendered to, a view of each.</summary>
    private WGPUTexture CreatePathArray(WGPUTextureFormat format, int width, int height, int layers, WGPUTextureUsage usage,
        out WGPUTextureView arrayView, out WGPUTextureView[] layerViews)
    {
        WGPUTexture texture = CreatePathTexture(format, width, height, layers, 1, usage);
        WGPUTextureViewDescriptor view = default;
        view.Format = format;
        view.Dimension = WGPUTextureViewDimension.D2Array;
        view.MipLevelCount = 1;
        view.ArrayLayerCount = (uint)layers;
        view.Aspect = WGPUTextureAspect.All;
        arrayView = wgpuTextureCreateView(texture, &view);
        layerViews = (usage & WGPUTextureUsage.RenderAttachment) != 0 ? new WGPUTextureView[layers] : [];
        view.Dimension = WGPUTextureViewDimension.D2;
        view.ArrayLayerCount = 1;
        for (int i = 0; i < layerViews.Length; i++)
        {
            view.BaseArrayLayer = (uint)i;
            layerViews[i] = wgpuTextureCreateView(texture, &view);
        }

        return texture;
    }

    /// <summary>Bind group 1 of the blur or colour pass: the array texture its fragments read.</summary>
    private WGPUBindGroup CreatePathSourceGroup(WGPUTextureView view)
    {
        WGPUBindGroupEntry entry = default;
        entry.Binding = WgpuContext.PathCoverageBinding;
        entry.TextureView = view;
        WGPUBindGroupDescriptor group = default;
        group.Layout = _context.PathSourceLayout;
        group.EntryCount = 1;
        group.Entries = &entry;
        return wgpuDeviceCreateBindGroup(_context.Device, &group);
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

    /// <summary>Makes bind group 0 of the paths' passes, on the frame's uniform buffer.</summary>
    private void CreatePathPassGroup()
    {
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[2];
        new Span<WGPUBindGroupEntry>(entries, 2).Clear();
        entries[0].Binding = 0;
        entries[0].Buffer = _uniformBuffer;
        entries[0].Size = (ulong)sizeof(Uniforms);
        entries[1].Binding = WgpuContext.PathPaintBinding;
        entries[1].Buffer = _uniformBuffer;
        entries[1].Size = (ulong)sizeof(PathPaintUniforms);
        WGPUBindGroupDescriptor descriptor = default;
        descriptor.Layout = _context.PathPassLayout;
        descriptor.EntryCount = 2;
        descriptor.Entries = entries;
        ReleaseGroup(ref _pathPassGroup);
        _pathPassGroup = wgpuDeviceCreateBindGroup(_context.Device, &descriptor);
    }

    /// <summary>The coverage texture a composite binds: the paths' own, or a blank one before a frame has made it.</summary>
    private WGPUTextureView CurrentPathCoverageView => !_pathCoverageView.IsNull ? _pathCoverageView : DummyPathCoverageView();

    private WGPUTextureView DummyPathCoverageView()
    {
        if (!_dummyPathCoverageView.IsNull)
            return _dummyPathCoverageView;
        _dummyPathCoverage = CreatePathArray(WGPUTextureFormat.R8Unorm, 1, 1, 2, WGPUTextureUsage.TextureBinding,
            out _dummyPathCoverageView, out _);
        return _dummyPathCoverageView;
    }

    /// <summary>Releases the paths' targets; they are made again, empty, by the next frame with a path.</summary>
    private void ReleasePathTargets()
    {
        if (!_pathCoverageView.IsNull)
            _pathCoverageGeneration++;
        ReleaseGroup(ref _pathCoverageGroup);
        ReleaseGroup(ref _pathCoverageSourceGroup);
        ReleasePathArray(ref _pathCoverage, ref _pathCoverageView, ref _pathLayerViews);
        ReleasePathTexture(ref _pathSamples, ref _pathSamplesView);
        ReleasePathTexture(ref _pathStencil, ref _pathStencilView);
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
        ReleasePathColor();
        ReleasePathBlur();
    }

    private void ReleasePathColor()
    {
        ReleasePathArray(ref _pathColor, ref _pathColorView, ref _pathColorLayerViews);
        ReleasePathTexture(ref _pathColorSamples, ref _pathColorSamplesView);
        _pathColorLayers = 0;
    }

    private void ReleasePathBlur()
    {
        ReleaseGroup(ref _pathBlurGroup);
        ReleasePathArray(ref _pathBlur, ref _pathBlurView, ref _pathBlurLayerViews);
        _pathBlurLayers = 0;
    }

    private static void ReleasePathArray(ref WGPUTexture texture, ref WGPUTextureView view, ref WGPUTextureView[] layerViews)
    {
        foreach (WGPUTextureView layer in layerViews)
        {
            if (!layer.IsNull)
                wgpuTextureViewRelease(layer);
        }
        layerViews = [];
        ReleasePathTexture(ref texture, ref view);
    }

    private static void ReleasePathTexture(ref WGPUTexture texture, ref WGPUTextureView view)
    {
        if (!view.IsNull)
            wgpuTextureViewRelease(view);
        if (!texture.IsNull)
            wgpuTextureRelease(texture);
        view = default;
        texture = default;
    }

    /// <summary>Releases everything of the paths on the device: the targets, the vertex buffer and the passes' bind group.</summary>
    private void ReleasePathObjects()
    {
        ReleasePathTargets();
        ReleasePathTexture(ref _dummyPathCoverage, ref _dummyPathCoverageView);
        ReleaseGroup(ref _pathPassGroup);
        if (!_pathVertices.IsNull)
            wgpuBufferRelease(_pathVertices);
        _pathVertices = default;
        _pathVertexCapacity = 0;
    }
}
