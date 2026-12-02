using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Graphics;

namespace Fuju.Apple.Metal;

/// <summary>
/// The coverage pass of a frame's paths (see the "Paths" section of <c>Fuju.metal</c>): before anything else is drawn,
/// every piece of every path is filled into a 4x multisampled R8 texture with an 8-bit stencil, inside the rectangle
/// <see cref="PathCoverageLayout"/> gave the path, one pass per layer of the coverage array texture the path batches
/// read, each resolving into its layer.
/// </summary>
public sealed unsafe partial class MetalRenderer
{
    private static class PathSel
    {
        internal static readonly nint SetResolveTexture = ObjC.Sel("setResolveTexture:"u8);
        internal static readonly nint SetResolveSlice = ObjC.Sel("setResolveSlice:"u8);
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
    private nint _pathSamples;
    private nint _pathStencil;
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
        paths.WriteOffsets(new Span<byte>(contents + layout.PathOffset, scene.PathFills.Length * PathStride));
        // The path batches read the coverage texture even when no path is drawn: it exists once a scene has a path.
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        if (draws.IsEmpty)
            return;

        ReadOnlySpan<byte> vertices = MemoryMarshal.AsBytes(paths.Vertices);
        EnsureBuffer(ref slot.PathVertices, ref slot.PathVertexCapacity, (nuint)vertices.Length, MTL.ResourceSharedWriteCombined, preserve: 0);
        vertices.CopyTo(new Span<byte>((byte*)Msg.Id(slot.PathVertices, Sel.Contents), vertices.Length));

        if (s_renderPassDescriptorClass == 0)
            s_renderPassDescriptorClass = ObjC.Class("MTLRenderPassDescriptor"u8);
        int first = 0;
        while (first < draws.Length)
        {
            int layer = draws[first].Layer, end = first;
            while (end < draws.Length && draws[end].Layer == layer)
                end++;
            EncodePathLayer(commandBuffer, ref slot, draws[first..end], layer);
            first = end;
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
        Msg.Void(stencil, PathSel.SetClearStencil, (nuint)0);
        nint encoder = Msg.Id(commandBuffer, Sel.RenderCommandEncoderWithDescriptor, pass);

        PathUniforms uniforms = new() { TargetWidth = _pathTargetWidth, TargetHeight = _pathTargetHeight };
        MetalMsg.Void(encoder, Sel.SetVertexBufferOffsetAtIndex, slot.PathVertices, 0, BufferIndexPrimitives);
        MetalMsg.Void(encoder, Sel.SetVertexBytesLengthAtIndex, &uniforms, (nuint)sizeof(PathUniforms), BufferIndexUniforms);
        Msg.Void(encoder, PathSel.SetStencilReferenceValue, (nuint)0);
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

    /// <summary>
    /// The coverage array texture, at least <paramref name="width"/> by <paramref name="height"/> texels by
    /// <paramref name="layers"/> layers, and the multisampled colour and stencil textures each layer is resolved from:
    /// grown by powers of two, never shrunk.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers)
    {
        int h = 64;
        while (h < height && h < MaxTextureDimension)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (_pathCoverage != 0 && _pathTargetWidth >= width && _pathTargetHeight >= h && _pathTargetLayers >= l)
            return;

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

    private void ReleasePathTargets()
    {
        if (_pathCoverage != 0)
            ObjC.Release(_pathCoverage);
        if (_pathSamples != 0)
            ObjC.Release(_pathSamples);
        if (_pathStencil != 0)
            ObjC.Release(_pathStencil);
        _pathCoverage = _pathSamples = _pathStencil = 0;
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
    }
}
