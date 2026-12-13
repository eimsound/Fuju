using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Graphics;

namespace Fuju.Apple.Metal;

/// <summary>
/// The passes of a frame's paths (see the "Paths" section of <c>Fuju.metal</c>), before anything else is drawn, inside the
/// rectangles <see cref="PathCoverageLayout"/> gave the paths, one of each per layer of the array textures the path
/// batches read: every piece of every path filled with one colour, and every silhouette of a shadow, into a 4x
/// multisampled R8 texture with an 8-bit stencil, resolved into the coverage texture; the silhouettes blurred along their
/// rows into the blur texture; and the pictures of the colour paths into a 4x multisampled RGBA8 texture with the same
/// stencil, resolved into the colour texture.
/// </summary>
public sealed unsafe partial class MetalRenderer
{
    private static class PathSel
    {
        internal static readonly nint SetResolveTexture = ObjC.Sel("setResolveTexture:"u8);
        internal static readonly nint SetResolveSlice = ObjC.Sel("setResolveSlice:"u8);
        internal static readonly nint SetSlice = ObjC.Sel("setSlice:"u8);
        internal static readonly nint SetArrayLength = ObjC.Sel("setArrayLength:"u8);
        internal static readonly nint StencilAttachment = ObjC.Sel("stencilAttachment"u8);
        internal static readonly nint SetClearStencil = ObjC.Sel("setClearStencil:"u8);
        internal static readonly nint SetTextureType = ObjC.Sel("setTextureType:"u8);
        internal static readonly nint SetSampleCount = ObjC.Sel("setSampleCount:"u8);
        internal static readonly nint SetDepthStencilState = ObjC.Sel("setDepthStencilState:"u8);
        internal static readonly nint SetStencilReferenceValue = ObjC.Sel("setStencilReferenceValue:"u8);
    }

    /// <summary>Matches <c>PathUniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PathUniforms
    {
        public float TargetWidth;
        public float TargetHeight;
        public float Alpha;
        public float Reserved;
    }

    private readonly PathCoverageLayout _pathLayout = new();
    private nint _pathCoverage;
    private nint _dummyPathCoverage;
    private nint _pathSamples;
    private nint _pathStencil;
    private nint _pathBlur;
    private nint _pathColor;
    private nint _pathColorSamples;
    private int _pathBlurLayers;
    private int _pathColorLayers;
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;

    /// <summary>The number of coverage passes encoded; for tests.</summary>
    internal int PathPasses { get; private set; }

    private void EncodePaths(nint commandBuffer, PixelSize size, Scene scene, ref FrameSlot slot, FrameLayout layout, ReadOnlySpan<PixelRect> damage)
    {
        PathCoverageLayout paths = _pathLayout;
        paths.Build(scene, size, MaxTextureDimension, damage);
        byte* contents = (byte*)Msg.Id(slot.Instances, Sel.Contents);
        if (!scene.PathFills.IsEmpty)
            paths.WriteOffsets(new Span<byte>(contents + layout.PathOffset, scene.PathFills.Length * PathStride));
        // The path batches read the coverage and colour textures even when no path is drawn: they exist once a scene has a path.
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount, paths.ColorLayerCount, paths.BlurLayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        ReadOnlySpan<PathBlurDraw> blurDraws = paths.BlurDraws;
        ReadOnlySpan<PathColorDraw> colorDraws = paths.ColorDraws;
        if (draws.IsEmpty && colorDraws.IsEmpty)
            return;

        ReadOnlySpan<byte> vertices = MemoryMarshal.AsBytes(paths.Vertices);
        EnsureBuffer(ref slot.PathVertices, ref slot.PathVertexCapacity, (nuint)Math.Max(vertices.Length, 8), MTL.ResourceSharedWriteCombined, preserve: 0);
        vertices.CopyTo(new Span<byte>((byte*)Msg.Id(slot.PathVertices, Sel.Contents), vertices.Length));

        if (s_renderPassDescriptorClass == 0)
            s_renderPassDescriptorClass = ObjC.Class("MTLRenderPassDescriptor"u8);
        for (int first = 0, end; first < draws.Length; first = end)
        {
            int layer = draws[first].Layer;
            for (end = first; end < draws.Length && draws[end].Layer == layer; end++)
            {
            }

            EncodePathLayer(commandBuffer, ref slot, draws[first..end], layer);
        }

        ReadOnlySpan<PathPaintUniforms> uniforms = paths.Uniforms;
        for (int first = 0, end; first < blurDraws.Length; first = end)
        {
            int layer = blurDraws[first].Layer;
            for (end = first; end < blurDraws.Length && blurDraws[end].Layer == layer; end++)
            {
            }

            EncodeBlurLayer(commandBuffer, blurDraws[first..end], uniforms, layer);
        }

        for (int first = 0, end; first < colorDraws.Length; first = end)
        {
            int layer = colorDraws[first].Layer;
            for (end = first; end < colorDraws.Length && colorDraws[end].Layer == layer; end++)
            {
            }

            EncodeColorLayer(commandBuffer, ref slot, colorDraws[first..end], uniforms, layer);
        }

        PathPasses++;
    }

    private void EncodePathLayer(nint commandBuffer, ref FrameSlot slot, ReadOnlySpan<PathCoverageDraw> draws, int layer)
    {
        nint pass = Msg.Id(s_renderPassDescriptorClass, Sel.RenderPassDescriptor);
        nint color = Msg.Id(Msg.Id(pass, MetalContext.Sel.ColorAttachments), MetalContext.Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(color, Sel.SetTexture, _pathSamples);
        Msg.Void(color, PathSel.SetResolveTexture, _pathCoverage);
        Msg.Void(color, PathSel.SetResolveSlice, (nuint)layer);
        Msg.Void(color, Sel.SetLoadAction, MTL.LoadActionClear);
        Msg.Void(color, Sel.SetStoreAction, MTL.StoreActionMultisampleResolve);
        MetalMsg.Void(color, Sel.SetClearColor, default(MTLClearColor));
        nint stencil = Msg.Id(pass, PathSel.StencilAttachment);
        Msg.Void(stencil, Sel.SetTexture, _pathStencil);
        Msg.Void(stencil, Sel.SetLoadAction, MTL.LoadActionClear);
        Msg.Void(stencil, Sel.SetStoreAction, MTL.StoreActionDontCare);
        Msg.Void(stencil, PathSel.SetClearStencil, 0u);
        nint encoder = Msg.Id(commandBuffer, Sel.RenderCommandEncoderWithDescriptor, pass);

        PathUniforms uniforms = new() { TargetWidth = _pathTargetWidth, TargetHeight = _pathTargetHeight };
        MetalMsg.Void(encoder, Sel.SetVertexBufferOffsetAtIndex, slot.PathVertices, 0, BufferIndexPrimitives);
        MetalMsg.Void(encoder, Sel.SetVertexBytesLengthAtIndex, &uniforms, (nuint)sizeof(PathUniforms), BufferIndexUniforms);
        Msg.Void(encoder, PathSel.SetStencilReferenceValue, 0u);
        for (int i = 0; i < draws.Length; i++)
        {
            PathCoverageDraw draw = draws[i];
            PixelRect r = draw.Scissor;
            MetalMsg.Void(encoder, Sel.SetScissorRect, new MTLScissorRect { X = (nuint)r.X, Y = (nuint)r.Y, Width = (nuint)r.Width, Height = (nuint)r.Height });

            Msg.Void(encoder, Sel.SetRenderPipelineState, _context.PathStencilPipeline);
            Msg.Void(encoder, PathSel.SetDepthStencilState, draw.EvenOdd ? _context.PathEvenOddState : _context.PathNonZeroState);
            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangle, (nuint)draw.VertexStart, (nuint)draw.VertexCount, (nuint)1);

            uniforms.Alpha = draw.Alpha;
            Msg.Void(encoder, Sel.SetRenderPipelineState, _context.PathCoverPipeline);
            Msg.Void(encoder, PathSel.SetDepthStencilState, _context.PathCoverState);
            MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, &uniforms, (nuint)sizeof(PathUniforms), BufferIndexUniforms);
            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
        }

        Msg.Void(encoder, Sel.EndEncoding);
    }

    /// <summary>The blur pass of a layer: each silhouette blurred along its rows into the layer of the blur texture.</summary>
    private void EncodeBlurLayer(nint commandBuffer, ReadOnlySpan<PathBlurDraw> draws, ReadOnlySpan<PathPaintUniforms> uniforms, int layer)
    {
        nint pass = Msg.Id(s_renderPassDescriptorClass, Sel.RenderPassDescriptor);
        nint color = Msg.Id(Msg.Id(pass, MetalContext.Sel.ColorAttachments), MetalContext.Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(color, Sel.SetTexture, _pathBlur);
        Msg.Void(color, PathSel.SetSlice, (nuint)layer);
        Msg.Void(color, Sel.SetLoadAction, MTL.LoadActionClear);
        Msg.Void(color, Sel.SetStoreAction, MTL.StoreActionStore);
        MetalMsg.Void(color, Sel.SetClearColor, default(MTLClearColor));
        nint encoder = Msg.Id(commandBuffer, Sel.RenderCommandEncoderWithDescriptor, pass);
        Msg.Void(encoder, Sel.SetRenderPipelineState, _context.PathBlurPipeline);
        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, _pathCoverage, TextureIndexMask);
        foreach (PathBlurDraw draw in draws)
        {
            PathPaintUniforms u = uniforms[draw.Uniforms];
            PixelRect r = draw.Scissor;
            MetalMsg.Void(encoder, Sel.SetScissorRect, new MTLScissorRect { X = (nuint)r.X, Y = (nuint)r.Y, Width = (nuint)r.Width, Height = (nuint)r.Height });
            MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, &u, (nuint)sizeof(PathPaintUniforms), BufferIndexUniforms);
            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
        }

        Msg.Void(encoder, Sel.EndEncoding);
    }

    /// <summary>The colour pass of a layer: each colour path's pieces and paints, resolved into the layer of the colour texture.</summary>
    private void EncodeColorLayer(nint commandBuffer, ref FrameSlot slot, ReadOnlySpan<PathColorDraw> draws, ReadOnlySpan<PathPaintUniforms> uniforms, int layer)
    {
        nint pass = Msg.Id(s_renderPassDescriptorClass, Sel.RenderPassDescriptor);
        nint color = Msg.Id(Msg.Id(pass, MetalContext.Sel.ColorAttachments), MetalContext.Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(color, Sel.SetTexture, _pathColorSamples);
        Msg.Void(color, PathSel.SetResolveTexture, _pathColor);
        Msg.Void(color, PathSel.SetResolveSlice, (nuint)layer);
        Msg.Void(color, Sel.SetLoadAction, MTL.LoadActionClear);
        Msg.Void(color, Sel.SetStoreAction, MTL.StoreActionMultisampleResolve);
        MetalMsg.Void(color, Sel.SetClearColor, default(MTLClearColor));
        nint stencil = Msg.Id(pass, PathSel.StencilAttachment);
        Msg.Void(stencil, Sel.SetTexture, _pathStencil);
        Msg.Void(stencil, Sel.SetLoadAction, MTL.LoadActionClear);
        Msg.Void(stencil, Sel.SetStoreAction, MTL.StoreActionDontCare);
        Msg.Void(stencil, PathSel.SetClearStencil, 0u);
        nint encoder = Msg.Id(commandBuffer, Sel.RenderCommandEncoderWithDescriptor, pass);

        PathUniforms target = new() { TargetWidth = _pathTargetWidth, TargetHeight = _pathTargetHeight };
        MetalMsg.Void(encoder, Sel.SetVertexBufferOffsetAtIndex, slot.PathVertices, 0, BufferIndexPrimitives);
        MetalMsg.Void(encoder, Sel.SetVertexBytesLengthAtIndex, &target, (nuint)sizeof(PathUniforms), BufferIndexUniforms);
        // A shadow reads the blur texture; a paint reads nothing, but the binding must hold a texture of its type.
        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, _pathBlur != 0 ? _pathBlur : _pathCoverage, TextureIndexMask);
        // An image paint reads its own texture; every other draw is bound one, which it does not read.
        nint dummy = DummyTexture(), boundImage = dummy;
        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, dummy, TextureIndexBackdrop);
        Msg.Void(encoder, PathSel.SetStencilReferenceValue, 0u);
        foreach (PathColorDraw draw in draws)
        {
            PixelRect r = draw.Scissor;
            MetalMsg.Void(encoder, Sel.SetScissorRect, new MTLScissorRect { X = (nuint)r.X, Y = (nuint)r.Y, Width = (nuint)r.Width, Height = (nuint)r.Height });
            switch (draw.Kind)
            {
                case PathColorDrawKind.Stencil:
                    Msg.Void(encoder, Sel.SetRenderPipelineState, _context.PathColorStencilPipeline);
                    Msg.Void(encoder, PathSel.SetDepthStencilState, draw.EvenOdd ? _context.PathEvenOddState : _context.PathNonZeroState);
                    MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangle, (nuint)draw.VertexStart, (nuint)draw.VertexCount, (nuint)1);
                    continue;

                case PathColorDrawKind.ResetStencil:
                    Msg.Void(encoder, Sel.SetRenderPipelineState, _context.PathColorResetPipeline);
                    Msg.Void(encoder, PathSel.SetDepthStencilState, _context.PathCoverState);
                    break;

                default:
                {
                    PathPaintUniforms u = uniforms[draw.Uniforms];
                    if (u.Kind == (uint)PathPaintKind.Image)
                    {
                        nint image = LookUpTexture(draw.Texture);
                        if (image == 0)
                        {
                            // A texture that does not exist paints nothing: a transparent colour, which still zeroes the stencil.
                            u.Kind = (uint)PathPaintKind.Solid;
                            u.Color = default;
                            image = dummy;
                        }

                        if (image != boundImage)
                        {
                            MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, image, TextureIndexBackdrop);
                            boundImage = image;
                        }
                    }

                    Msg.Void(encoder, Sel.SetRenderPipelineState, _context.PathPaintPipeline);
                    Msg.Void(encoder, PathSel.SetDepthStencilState, draw.Kind == PathColorDrawKind.Shadow ? _context.PathShadowState
                        : draw.ZeroStencil ? _context.PathCoverState : _context.PathPaintKeepState);
                    MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, &u, (nuint)sizeof(PathPaintUniforms), BufferIndexUniforms);
                    break;
                }
            }

            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
        }

        Msg.Void(encoder, Sel.EndEncoding);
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
        while (h < height && h < MaxTextureDimension)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (_pathCoverage == 0 || _pathTargetWidth < width || _pathTargetHeight < h || _pathTargetLayers < l)
        {
            width = Math.Max(width, _pathTargetWidth);
            h = Math.Max(h, _pathTargetHeight);
            l = Math.Max(l, _pathTargetLayers);
            ReleasePathTargets();
            _pathCoverage = NewPathTexture(MTL.PixelFormatR8Unorm, width, h, l, samples: 1, MTL.TextureUsageShaderRead | MTL.TextureUsageRenderTarget);
            _pathSamples = NewPathTexture(MTL.PixelFormatR8Unorm, width, h, 1, MetalContext.PathSampleCount, MTL.TextureUsageRenderTarget);
            _pathStencil = NewPathTexture(MTL.PixelFormatStencil8, width, h, 1, MetalContext.PathSampleCount, MTL.TextureUsageRenderTarget);
            _pathTargetWidth = width;
            _pathTargetHeight = h;
            _pathTargetLayers = l;
        }

        if (colorLayers > _pathColorLayers || _pathColor == 0)
        {
            ReleaseTexture(ref _pathColor);
            ReleaseTexture(ref _pathColorSamples);
            _pathColorLayers = 0;
            if (colorLayers > 0)
            {
                int cl = 1;
                while (cl < colorLayers)
                    cl *= 2;
                _pathColor = NewPathTexture(MTL.PixelFormatRGBA8Unorm, _pathTargetWidth, _pathTargetHeight, cl, samples: 1, MTL.TextureUsageShaderRead | MTL.TextureUsageRenderTarget);
                _pathColorSamples = NewPathTexture(MTL.PixelFormatRGBA8Unorm, _pathTargetWidth, _pathTargetHeight, 1, MetalContext.PathSampleCount, MTL.TextureUsageRenderTarget);
                _pathColorLayers = cl;
            }
            else
            {
                _pathColor = NewPathTexture(MTL.PixelFormatRGBA8Unorm, 1, 1, 1, samples: 1, MTL.TextureUsageShaderRead);
            }
        }

        if (blurLayers > _pathBlurLayers)
        {
            ReleaseTexture(ref _pathBlur);
            int bl = 1;
            while (bl < blurLayers)
                bl *= 2;
            _pathBlur = NewPathTexture(MTL.PixelFormatR8Unorm, _pathTargetWidth, _pathTargetHeight, bl, samples: 1, MTL.TextureUsageShaderRead | MTL.TextureUsageRenderTarget);
            _pathBlurLayers = bl;
        }
    }

    private static void ReleaseTexture(ref nint texture)
    {
        if (texture != 0)
            ObjC.Release(texture);
        texture = 0;
    }

    private nint NewPathTexture(nuint pixelFormat, int width, int height, int layers, int samples, nuint usage)
    {
        nint texture;
        using (ObjC.AutoreleasePool())
        {
            if (s_textureDescriptorClass == 0)
                s_textureDescriptorClass = ObjC.Class("MTLTextureDescriptor"u8);
            nint descriptor = Msg.Id(s_textureDescriptorClass, Sel.Texture2DDescriptor, pixelFormat, (nuint)width, (nuint)height, (byte)0);
            if (samples > 1)
            {
                Msg.Void(descriptor, PathSel.SetTextureType, MTL.TextureType2DMultisample);
                Msg.Void(descriptor, PathSel.SetSampleCount, (nuint)samples);
            }
            else
            {
                Msg.Void(descriptor, PathSel.SetTextureType, MTL.TextureType2DArray);
                Msg.Void(descriptor, PathSel.SetArrayLength, (nuint)layers);
            }

            Msg.Void(descriptor, Sel.SetUsage, usage);
            Msg.Void(descriptor, Sel.SetStorageMode, MTL.StorageModePrivate);
            texture = Msg.Id(_context.Device, Sel.NewTextureWithDescriptor, descriptor);
        }

        if (texture == 0)
            throw new InvalidOperationException("Metal could not create a path coverage texture.");
        return texture;
    }

    private nint DummyPathCoverage()
    {
        if (_dummyPathCoverage != 0)
            return _dummyPathCoverage;
        _dummyPathCoverage = NewPathTexture(MTL.PixelFormatR8Unorm, 1, 1, 1, samples: 1, MTL.TextureUsageShaderRead);
        return _dummyPathCoverage;
    }

    private void ReleasePathTargets()
    {
        ReleaseTexture(ref _pathCoverage);
        ReleaseTexture(ref _pathSamples);
        ReleaseTexture(ref _pathStencil);
        ReleaseTexture(ref _pathBlur);
        ReleaseTexture(ref _pathColor);
        ReleaseTexture(ref _pathColorSamples);
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = _pathBlurLayers = _pathColorLayers = 0;
    }
}
