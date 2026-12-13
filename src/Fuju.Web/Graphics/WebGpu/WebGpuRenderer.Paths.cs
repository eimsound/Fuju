using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Interop.WebGpu;
using static Fuju.Interop.WebGpu.WebGpuApi;

namespace Fuju.Web.Graphics.WebGpu;

/// <summary>
/// The passes of a frame's paths (see "Paths" in <c>fuju_common.wgsl</c>), before anything else is drawn, inside the
/// rectangles <see cref="PathCoverageLayout"/> gave the paths, one render pass of each per layer of the array textures
/// the path batches read: every piece of every path filled with one colour, and every silhouette of a shadow, into a 4x
/// multisampled R8 texture with an 8-bit stencil, resolved into the coverage texture; the silhouettes blurred along their
/// rows into the blur texture; and the pictures of the colour paths into a 4x multisampled RGBA8 texture with the same
/// stencil, resolved into the colour texture. The draws of the blur and colour passes read their
/// <see cref="PathPaintUniforms"/> from one uniform buffer the frame writes once, a slot per draw, at a dynamic offset.
/// </summary>
internal sealed unsafe partial class WebGpuRenderer
{
    /// <summary>The slots of the paths' paint uniforms: <see cref="PathPaintUniforms"/> rounded up to the offset alignment.</summary>
    private static readonly int PathPaintSlot = (sizeof(PathPaintUniforms) + SlotAlignment - 1) / SlotAlignment * SlotAlignment;

    private readonly PathCoverageLayout _pathLayout = new();
    private byte[] _pathCopy = [];
    private InstanceBuffer _paths;
    private UniformRing _pathPaints;
    private WGPUBuffer _pathVertices;
    private int _pathVertexCapacity;
    private WGPUTexture _pathCoverage;
    private WGPUTextureView _pathCoverageView;
    private WGPUTextureView[] _pathLayerViews = [];
    private WGPUTexture _pathSamples;
    private WGPUTextureView _pathSamplesView;
    private WGPUTexture _pathStencil;
    private WGPUTextureView _pathStencilView;
    private WGPUTexture _pathBlur;
    private WGPUTextureView _pathBlurView;
    private WGPUTextureView[] _pathBlurLayerViews = [];
    private WGPUTexture _pathColor;
    private WGPUTextureView _pathColorView;
    private WGPUTextureView[] _pathColorLayerViews = [];
    private WGPUTexture _pathColorSamples;
    private WGPUTextureView _pathColorSamplesView;
    private WGPUBindGroup _pathGroup;
    private WGPUBindGroup _pathBlurGroup;
    private WGPUBindGroup _pathPaintGroup;
    private WGPUTexture _dummyPathCoverage;
    private WGPUTextureView _dummyPathCoverageView;
    private bool _pathGroupsStale;
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;
    private int _pathBlurLayers;
    private int _pathColorLayers;

    /// <summary>
    /// Lays out the scene's paths and uploads the renderer's copy of them, with each path's coverage layer and offset
    /// written in (<see cref="PathCoverageLayout.WriteOffsets"/>). Returns whether the buffer was replaced.
    /// </summary>
    private bool UploadPaths(Scene scene, PixelSize size)
    {
        ReadOnlySpan<byte> paths = MemoryMarshal.AsBytes(scene.PathFills);
        if (paths.IsEmpty && scene.LayerMasks.IsEmpty)
            return Upload(ref _paths, paths, 0, Shaders.PathStride);

        _pathLayout.Build(scene, size, MaxTextureSize);
        if (paths.IsEmpty)
            return Upload(ref _paths, paths, 0, Shaders.PathStride);
        if (_pathCopy.Length < paths.Length)
            _pathCopy = new byte[(int)BitOperations.RoundUpToPowerOf2((uint)paths.Length)];
        Span<byte> copy = _pathCopy.AsSpan(0, paths.Length);
        paths.CopyTo(copy);
        _pathLayout.WriteOffsets(copy);
        return Upload(ref _paths, copy, scene.PathFills.Length, Shaders.PathStride);
    }

    /// <summary>
    /// Encodes the passes of the paths <see cref="UploadPaths"/> laid out: the coverage passes, then the blur passes,
    /// then the colour passes, one per layer each, and writes the paint uniforms they read. The coverage and colour
    /// textures exist afterwards even when no path is drawn, so that every path batch binds valid ones.
    /// </summary>
    private void EncodePaths(WGPUCommandEncoder encoder, Scene scene)
    {
        PathCoverageLayout paths = _pathLayout;
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount, paths.ColorLayerCount, paths.BlurLayerCount);
        ReadOnlySpan<PathPaintUniforms> paints = paths.Uniforms;
        if (EnsureRing(ref _pathPaints, paints.Length, PathPaintSlot) || _pathGroupsStale)
            CreatePathGroups();
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        ReadOnlySpan<PathBlurDraw> blurDraws = paths.BlurDraws;
        ReadOnlySpan<PathColorDraw> colorDraws = paths.ColorDraws;
        if (draws.IsEmpty && colorDraws.IsEmpty)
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

        // Slot i of the paint ring holds paints[i].
        foreach (ref readonly PathPaintUniforms paint in paints)
            Push(ref _pathPaints, PathPaintSlot, paint);
        Flush(ref _pathPaints, PathPaintSlot);

        // The triangles' points are in texels of the target: its size is the viewport, its origin zero.
        Shaders.Uniforms uniforms = new()
        {
            ViewportWidth = _pathTargetWidth,
            ViewportHeight = _pathTargetHeight,
            ClipCount = (uint)scene.Clips.Length,
        };
        uint offset = Push(ref _passUniforms, PassSlot, uniforms);
        for (int first = 0, end; first < draws.Length; first = end)
        {
            int layer = draws[first].Layer;
            for (end = first; end < draws.Length && draws[end].Layer == layer; end++)
            {
            }

            EncodePathLayer(encoder, draws[first..end], layer, offset);
        }

        for (int first = 0, end; first < blurDraws.Length; first = end)
        {
            int layer = blurDraws[first].Layer;
            for (end = first; end < blurDraws.Length && blurDraws[end].Layer == layer; end++)
            {
            }

            EncodeBlurLayer(encoder, blurDraws[first..end], layer, offset);
        }

        for (int first = 0, end; first < colorDraws.Length; first = end)
        {
            int layer = colorDraws[first].Layer;
            for (end = first; end < colorDraws.Length && colorDraws[end].Layer == layer; end++)
            {
            }

            EncodeColorLayer(encoder, colorDraws[first..end], layer, offset);
        }
    }

    private void EncodePathLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathCoverageDraw> draws, int layer, uint uniformOffset)
    {
        WGPURenderPassEncoder pass = BeginPathPass(encoder, _pathSamplesView, _pathLayerViews[layer]);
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

    /// <summary>The blur pass of a layer: each silhouette blurred along its rows into the layer of the blur texture.</summary>
    private void EncodeBlurLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathBlurDraw> draws, int layer, uint uniformOffset)
    {
        WGPURenderPassEncoder pass = BeginPass(encoder, _pathBlurLayerViews[layer], WGPULoadOp.Clear, default);
        wgpuRenderPassEncoderSetPipeline(pass, _gpu.PathBlurPipeline);
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &uniformOffset);
        foreach (PathBlurDraw draw in draws)
        {
            var r = draw.Scissor;
            wgpuRenderPassEncoderSetScissorRect(pass, (uint)r.X, (uint)r.Y, (uint)r.Width, (uint)r.Height);
            uint paint = (uint)(draw.Uniforms * PathPaintSlot);
            wgpuRenderPassEncoderSetBindGroup(pass, 1, _pathBlurGroup, 1, &paint);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        }

        EndPass(pass);
    }

    /// <summary>The colour pass of a layer: each colour path's pieces and paints, resolved into the layer of the colour texture.</summary>
    private void EncodeColorLayer(WGPUCommandEncoder encoder, ReadOnlySpan<PathColorDraw> draws, int layer, uint uniformOffset)
    {
        WGPURenderPassEncoder pass = BeginPathPass(encoder, _pathColorSamplesView, _pathColorLayerViews[layer]);
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &uniformOffset);
        wgpuRenderPassEncoderSetVertexBuffer(pass, 0, _pathVertices, 0, WholeSize);
        // An image paint reads its own texture; every other paint is bound one, which it does not read.
        WGPUBindGroup dummyImage = DummyImageGroup(), boundImage = dummyImage;
        wgpuRenderPassEncoderSetBindGroup(pass, 2, dummyImage, 0, null);
        foreach (PathColorDraw draw in draws)
        {
            var r = draw.Scissor;
            wgpuRenderPassEncoderSetScissorRect(pass, (uint)r.X, (uint)r.Y, (uint)r.Width, (uint)r.Height);
            switch (draw.Kind)
            {
                case PathColorDrawKind.Stencil:
                    wgpuRenderPassEncoderSetPipeline(pass, draw.EvenOdd ? _gpu.PathColorEvenOddPipeline : _gpu.PathColorNonZeroPipeline);
                    wgpuRenderPassEncoderDraw(pass, (uint)draw.VertexCount, 1, (uint)draw.VertexStart, 0);
                    continue;

                case PathColorDrawKind.ResetStencil:
                    wgpuRenderPassEncoderSetPipeline(pass, _gpu.PathColorResetPipeline);
                    break;

                default:
                {
                    wgpuRenderPassEncoderSetPipeline(pass, draw.Kind == PathColorDrawKind.Shadow ? _gpu.PathShadowPipeline
                        : draw.ZeroStencil ? _gpu.PathPaintPipeline : _gpu.PathPaintKeepPipeline);
                    if (draw.Kind == PathColorDrawKind.Paint && _pathLayout.Uniforms[draw.Uniforms].Kind == (uint)PathPaintKind.Image)
                    {
                        uint texture = draw.Texture.Value;
                        if (!_textures.IsLive(texture) || _objects[texture].Texture.IsNull)
                        {
                            // A texture that does not exist paints nothing; the stencil is still zeroed where the draw would have.
                            if (draw.ZeroStencil)
                            {
                                wgpuRenderPassEncoderSetPipeline(pass, _gpu.PathColorResetPipeline);
                                wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
                            }

                            continue;
                        }

                        WGPUBindGroup image = _objects[texture].ImageGroup;
                        if (image.Handle != boundImage.Handle)
                        {
                            wgpuRenderPassEncoderSetBindGroup(pass, 2, image, 0, null);
                            boundImage = image;
                        }
                    }

                    uint paint = (uint)(draw.Uniforms * PathPaintSlot);
                    wgpuRenderPassEncoderSetBindGroup(pass, 1, _pathPaintGroup, 1, &paint);
                    break;
                }
            }

            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        }

        EndPass(pass);
    }

    /// <summary>
    /// A pass of the coverage or colour pass over a multisampled target with the stencil, both cleared, resolved into a
    /// layer of an array texture.
    /// </summary>
    private WGPURenderPassEncoder BeginPathPass(WGPUCommandEncoder encoder, WGPUTextureView samples, WGPUTextureView resolve)
    {
        WGPURenderPassColorAttachment color = default;
        color.View = samples;
        color.DepthSlice = DepthSliceUndefined;
        color.ResolveTarget = resolve;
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
        return wgpuCommandEncoderBeginRenderPass(encoder, &descriptor);
    }

    /// <summary>
    /// The coverage array texture, at least <paramref name="width"/> by <paramref name="height"/> texels by
    /// <paramref name="layers"/> layers, and the multisampled colour and stencil textures each layer is resolved from;
    /// the colour and blur array textures of the same size with the layers they need, and the multisampled texture the
    /// colour texture is resolved from: grown by powers of two, never shrunk. Without colour paths the colour texture is
    /// a single texel, which the path batches still read.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers, int colorLayers, int blurLayers)
    {
        int h = 64;
        while (h < height && h < MaxTextureSize)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (_pathCoverage.IsNull || _pathTargetWidth < width || _pathTargetHeight < h || _pathTargetLayers < l)
        {
            width = Math.Max(width, _pathTargetWidth);
            h = Math.Max(h, _pathTargetHeight);
            l = Math.Max(l, _pathTargetLayers);
            ReleasePathTargets();
            _pathCoverage = CreatePathTexture(WGPUTextureFormat.R8Unorm, width, h, l, 1, WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.TextureBinding);
            _pathSamples = CreatePathTexture(WGPUTextureFormat.R8Unorm, width, h, 1, Shaders.PathSampleCount, WGPUTextureUsage.RenderAttachment);
            _pathStencil = CreatePathTexture(WGPUTextureFormat.Stencil8, width, h, 1, Shaders.PathSampleCount, WGPUTextureUsage.RenderAttachment);
            _pathSamplesView = wgpuTextureCreateView(_pathSamples, null);
            _pathStencilView = wgpuTextureCreateView(_pathStencil, null);
            CreateLayerViews(_pathCoverage, l, ref _pathCoverageView, ref _pathLayerViews);
            _pathTargetWidth = width;
            _pathTargetHeight = h;
            _pathTargetLayers = l;
            _pathGroupsStale = true;
        }

        if (colorLayers > _pathColorLayers || _pathColor.IsNull)
        {
            ReleaseLayers(ref _pathColor, ref _pathColorView, _pathColorLayerViews, Math.Max(_pathColorLayers, 1));
            ReleaseView(ref _pathColorSamplesView);
            ReleaseTexture(ref _pathColorSamples);
            int cl = 1;
            while (cl < colorLayers)
                cl *= 2;
            if (colorLayers > 0)
            {
                _pathColor = CreatePathTexture(WGPUTextureFormat.RGBA8Unorm, _pathTargetWidth, _pathTargetHeight, cl, 1,
                    WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.TextureBinding);
                _pathColorSamples = CreatePathTexture(WGPUTextureFormat.RGBA8Unorm, _pathTargetWidth, _pathTargetHeight, 1,
                    Shaders.PathSampleCount, WGPUTextureUsage.RenderAttachment);
                _pathColorSamplesView = wgpuTextureCreateView(_pathColorSamples, null);
                _pathColorLayers = cl;
            }
            else
            {
                _pathColor = CreatePathTexture(WGPUTextureFormat.RGBA8Unorm, 1, 1, 1, 1, WGPUTextureUsage.TextureBinding);
                _pathColorLayers = 0;
            }

            CreateLayerViews(_pathColor, cl, ref _pathColorView, ref _pathColorLayerViews);
            _pathGroupsStale = true;
        }

        if (blurLayers > _pathBlurLayers)
        {
            ReleaseLayers(ref _pathBlur, ref _pathBlurView, _pathBlurLayerViews, _pathBlurLayers);
            int bl = 1;
            while (bl < blurLayers)
                bl *= 2;
            _pathBlur = CreatePathTexture(WGPUTextureFormat.R8Unorm, _pathTargetWidth, _pathTargetHeight, bl, 1,
                WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.TextureBinding);
            CreateLayerViews(_pathBlur, bl, ref _pathBlurView, ref _pathBlurLayerViews);
            _pathBlurLayers = bl;
            _pathGroupsStale = true;
        }
    }

    /// <summary>An array view of every layer of a texture, which a shader reads, and a 2D view of each, which a pass draws into.</summary>
    private static void CreateLayerViews(WGPUTexture texture, int layers, ref WGPUTextureView array, ref WGPUTextureView[] views)
    {
        WGPUTextureViewDescriptor view = default;
        view.Dimension = WGPUTextureViewDimension.D2Array;
        view.MipLevelCount = 1;
        view.ArrayLayerCount = (uint)layers;
        view.Aspect = WGPUTextureAspect.All;
        array = wgpuTextureCreateView(texture, &view);
        if (views.Length < layers)
            views = new WGPUTextureView[layers];
        view.Dimension = WGPUTextureViewDimension.D2;
        view.ArrayLayerCount = 1;
        for (int i = 0; i < layers; i++)
        {
            view.BaseArrayLayer = (uint)i;
            views[i] = wgpuTextureCreateView(texture, &view);
        }
    }

    /// <summary>
    /// The bind groups of the paths: the path batches' (the coverage and colour textures), the blur pass's (the coverage
    /// texture and the paint uniforms) and the colour pass's (the paint uniforms and the blur texture, or the coverage
    /// texture when there is none, only so that the binding holds a texture of its type).
    /// </summary>
    private void CreatePathGroups()
    {
        ReleaseGroup(ref _pathGroup);
        ReleaseGroup(ref _pathBlurGroup);
        ReleaseGroup(ref _pathPaintGroup);
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[2];
        entries[0] = default;
        entries[1] = default;
        entries[0].Binding = 6;
        entries[0].TextureView = _pathCoverageView;
        entries[1].Binding = 9;
        entries[1].TextureView = _pathColorView;
        _pathGroup = CreateGroup(_gpu.PathLayout, entries, 2);

        entries[1] = default;
        entries[1].Binding = 7;
        entries[1].Buffer = _pathPaints.Buffer;
        entries[1].Size = (ulong)sizeof(PathPaintUniforms);
        _pathBlurGroup = CreateGroup(_gpu.PathBlurLayout, entries, 2);

        entries[0].Binding = 8;
        entries[0].TextureView = _pathBlurView.IsNull ? _pathCoverageView : _pathBlurView;
        _pathPaintGroup = CreateGroup(_gpu.PathPaintLayout, entries, 2);
        _pathGroupsStale = false;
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

    private WGPUTexture _dummyImage;
    private WGPUTextureView _dummyImageView;
    private WGPUBindGroup _dummyImageGroup;

    /// <summary>A bind group of the layout of a colour sprite's texture, bound where a colour path's paint reads none.</summary>
    private WGPUBindGroup DummyImageGroup()
    {
        if (!_dummyImageGroup.IsNull)
            return _dummyImageGroup;
        _dummyImage = CreatePathTexture(WGPUTextureFormat.RGBA8Unorm, 1, 1, 1, 1, WGPUTextureUsage.TextureBinding);
        _dummyImageView = wgpuTextureCreateView(_dummyImage, null);
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[2];
        entries[0] = default;
        entries[0].Binding = 1;
        entries[0].TextureView = _dummyImageView;
        entries[1] = default;
        entries[1].Binding = 2;
        entries[1].Sampler = _gpu.LinearSampler.Handle;
        _dummyImageGroup = CreateGroup(_gpu.ImageLayout, entries, 2);
        return _dummyImageGroup;
    }

    private WGPUTextureView CurrentPathCoverageView => !_pathCoverageView.IsNull ? _pathCoverageView : DummyPathCoverageView();

    private WGPUTextureView DummyPathCoverageView()
    {
        if (!_dummyPathCoverageView.IsNull)
            return _dummyPathCoverageView;
        _dummyPathCoverage = CreatePathTexture(WGPUTextureFormat.R8Unorm, 1, 1, 2, 1, WGPUTextureUsage.TextureBinding);
        WGPUTextureViewDescriptor view = default;
        view.Dimension = WGPUTextureViewDimension.D2Array;
        view.MipLevelCount = 1;
        view.ArrayLayerCount = 2;
        view.Aspect = WGPUTextureAspect.All;
        _dummyPathCoverageView = wgpuTextureCreateView(_dummyPathCoverage, &view);
        return _dummyPathCoverageView;
    }

    /// <summary>Releases the path textures, their views and bind groups, and the buffers of the paths, their points and paints.</summary>
    private void ReleasePathObjects()
    {
        ReleasePathTargets();
        ReleaseView(ref _dummyPathCoverageView);
        ReleaseTexture(ref _dummyPathCoverage);
        ReleaseGroup(ref _dummyImageGroup);
        ReleaseView(ref _dummyImageView);
        ReleaseTexture(ref _dummyImage);
        ReleaseBuffer(ref _paths.Buffer);
        _paths = default;
        ReleaseBuffer(ref _pathPaints.Buffer);
        _pathPaints.Slots = _pathPaints.Used = 0;
        ReleaseBuffer(ref _pathVertices);
        _pathVertexCapacity = 0;
    }

    private void ReleasePathTargets()
    {
        ReleaseGroup(ref _pathGroup);
        ReleaseGroup(ref _pathBlurGroup);
        ReleaseGroup(ref _pathPaintGroup);
        ReleaseLayers(ref _pathCoverage, ref _pathCoverageView, _pathLayerViews, _pathTargetLayers);
        ReleaseLayers(ref _pathBlur, ref _pathBlurView, _pathBlurLayerViews, _pathBlurLayers);
        ReleaseLayers(ref _pathColor, ref _pathColorView, _pathColorLayerViews, Math.Max(_pathColorLayers, 1));
        ReleaseView(ref _pathSamplesView);
        ReleaseView(ref _pathStencilView);
        ReleaseView(ref _pathColorSamplesView);
        ReleaseTexture(ref _pathSamples);
        ReleaseTexture(ref _pathStencil);
        ReleaseTexture(ref _pathColorSamples);
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = _pathBlurLayers = _pathColorLayers = 0;
    }

    /// <summary>Releases an array texture, its array view and the first <paramref name="layers"/> of its layer views.</summary>
    private static void ReleaseLayers(ref WGPUTexture texture, ref WGPUTextureView array, WGPUTextureView[] views, int layers)
    {
        for (int i = 0; i < layers && i < views.Length; i++)
            ReleaseView(ref views[i]);
        ReleaseView(ref array);
        ReleaseTexture(ref texture);
    }

    private static void ReleaseView(ref WGPUTextureView view)
    {
        if (!view.IsNull)
            wgpuTextureViewRelease(view);
        view = default;
    }

    private static void ReleaseGroup(ref WGPUBindGroup group)
    {
        if (!group.IsNull)
            wgpuBindGroupRelease(group);
        group = default;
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
