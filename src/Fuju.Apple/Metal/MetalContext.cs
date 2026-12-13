using Fuju.Apple.Interop;
using Fuju.Graphics;

namespace Fuju.Apple.Metal;

/// <summary>
/// The Metal objects every renderer in the process shares: the device, one command queue, the shader
/// library and the pipeline states. Created on first use and kept for the life of the process.
/// </summary>
/// <remarks>
/// Independent of AppKit and UIKit, so the iOS code can use it unchanged.
/// </remarks>
internal sealed unsafe class MetalContext
{
    internal static class Sel
    {
        internal static readonly nint NewCommandQueue = ObjC.Sel("newCommandQueue"u8);
        internal static readonly nint NewLibraryWithDataError = ObjC.Sel("newLibraryWithData:error:"u8);
        internal static readonly nint NewFunctionWithName = ObjC.Sel("newFunctionWithName:"u8);
        internal static readonly nint SetVertexFunction = ObjC.Sel("setVertexFunction:"u8);
        internal static readonly nint SetFragmentFunction = ObjC.Sel("setFragmentFunction:"u8);
        internal static readonly nint ColorAttachments = ObjC.Sel("colorAttachments"u8);
        internal static readonly nint ObjectAtIndexedSubscript = ObjC.Sel("objectAtIndexedSubscript:"u8);
        internal static readonly nint SetPixelFormat = ObjC.Sel("setPixelFormat:"u8);
        internal static readonly nint SetBlendingEnabled = ObjC.Sel("setBlendingEnabled:"u8);
        internal static readonly nint SetSourceRgbBlendFactor = ObjC.Sel("setSourceRGBBlendFactor:"u8);
        internal static readonly nint SetDestinationRgbBlendFactor = ObjC.Sel("setDestinationRGBBlendFactor:"u8);
        internal static readonly nint SetSourceAlphaBlendFactor = ObjC.Sel("setSourceAlphaBlendFactor:"u8);
        internal static readonly nint SetDestinationAlphaBlendFactor = ObjC.Sel("setDestinationAlphaBlendFactor:"u8);
        internal static readonly nint SetLabel = ObjC.Sel("setLabel:"u8);
        internal static readonly nint NewRenderPipelineStateWithDescriptorError = ObjC.Sel("newRenderPipelineStateWithDescriptor:error:"u8);
        internal static readonly nint NewRenderPipelineStateWithDescriptorOptionsReflectionError = ObjC.Sel("newRenderPipelineStateWithDescriptor:options:reflection:error:"u8);
        internal static readonly nint SetRasterSampleCount = ObjC.Sel("setRasterSampleCount:"u8);
        internal static readonly nint SetStencilAttachmentPixelFormat = ObjC.Sel("setStencilAttachmentPixelFormat:"u8);
        internal static readonly nint SetWriteMask = ObjC.Sel("setWriteMask:"u8);
        internal static readonly nint SetReadMask = ObjC.Sel("setReadMask:"u8);
        internal static readonly nint SetFrontFaceStencil = ObjC.Sel("setFrontFaceStencil:"u8);
        internal static readonly nint SetBackFaceStencil = ObjC.Sel("setBackFaceStencil:"u8);
        internal static readonly nint SetStencilCompareFunction = ObjC.Sel("setStencilCompareFunction:"u8);
        internal static readonly nint SetStencilFailureOperation = ObjC.Sel("setStencilFailureOperation:"u8);
        internal static readonly nint SetDepthFailureOperation = ObjC.Sel("setDepthFailureOperation:"u8);
        internal static readonly nint SetDepthStencilPassOperation = ObjC.Sel("setDepthStencilPassOperation:"u8);
        internal static readonly nint NewDepthStencilStateWithDescriptor = ObjC.Sel("newDepthStencilStateWithDescriptor:"u8);
        internal static readonly nint NewLibraryWithSourceOptionsError = ObjC.Sel("newLibraryWithSource:options:error:"u8);
    }

    private readonly MetalEffectCache _effects = new();

    private static MetalContext? s_shared;

    private MetalContext(nint device, nint library)
    {
        Device = device;
        CommandQueue = Msg.Id(device, Sel.NewCommandQueue);
        if (CommandQueue == 0)
            throw new InvalidOperationException("Metal could not create a command queue.");

        Library = library;
        QuadPipeline = CreatePipeline("quad_vertex\0"u8, "quad_fragment\0"u8, "Fuju quads"u8);
        MonoSpritePipeline = CreatePipeline("mono_sprite_vertex\0"u8, "mono_sprite_fragment\0"u8, "Fuju mono sprites"u8);
    }

    private nint _shadowPipeline;
    private nint _underlinePipeline;
    private nint _polySpritePipeline;
    private nint _compositePipeline;
    private nint _blurPipeline;
    private nint _downsamplePipeline;
    private nint _yuvPipeline;
    private nint _fillPipeline;
    private nint _pathPipeline;
    private nint _pathStencilPipeline;
    private nint _pathCoverPipeline;
    private nint _pathNonZeroState;
    private nint _pathEvenOddState;
    private nint _pathCoverState;
    private nint _pathBlurPipeline;
    private nint _pathColorStencilPipeline;
    private nint _pathColorResetPipeline;
    private nint _pathPaintPipeline;
    private nint _pathPaintKeepState;
    private nint _pathShadowState;

    // The pipelines of the newer primitives are created on first use, so that an application that never
    // draws them pays nothing at start-up.

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.Shadow"/> batches.</summary>
    internal nint ShadowPipeline => _shadowPipeline != 0 ? _shadowPipeline
        : _shadowPipeline = CreatePipeline("shadow_vertex\0"u8, "shadow_fragment\0"u8, "Fuju shadows"u8);

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.Underline"/> batches.</summary>
    internal nint UnderlinePipeline => _underlinePipeline != 0 ? _underlinePipeline
        : _underlinePipeline = CreatePipeline("underline_vertex\0"u8, "underline_fragment\0"u8, "Fuju underlines"u8);

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.PolySprite"/> batches.</summary>
    internal nint PolySpritePipeline => _polySpritePipeline != 0 ? _polySpritePipeline
        : _polySpritePipeline = CreatePipeline("poly_sprite_vertex\0"u8, "poly_sprite_fragment\0"u8, "Fuju colour sprites"u8);

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.Layer"/> batches.</summary>
    internal nint CompositePipeline => _compositePipeline != 0 ? _compositePipeline
        : _compositePipeline = CreatePipeline("composite_vertex\0"u8, "composite_fragment\0"u8, "Fuju layer composites"u8);

    /// <summary>One pass of a separable blur, writing without blending.</summary>
    internal nint BlurPipeline => _blurPipeline != 0 ? _blurPipeline
        : _blurPipeline = CreatePipeline("fullscreen_vertex\0"u8, "blur_fragment\0"u8, "Fuju blur"u8, blend: false);

    /// <summary>A box-filtered downsampling or a plain copy, writing without blending.</summary>
    internal nint DownsamplePipeline => _downsamplePipeline != 0 ? _downsamplePipeline
        : _downsamplePipeline = CreatePipeline("fullscreen_vertex\0"u8, "downsample_fragment\0"u8, "Fuju downsample"u8, blend: false);

    /// <summary>A video frame's Y'CbCr samples to RGB, writing without blending.</summary>
    internal nint YuvPipeline => _yuvPipeline != 0 ? _yuvPipeline
        : _yuvPipeline = CreatePipeline("fullscreen_vertex\0"u8, "yuv_fragment\0"u8, "Fuju video conversion"u8, blend: false);

    /// <summary>One colour over the pass's scissor rectangle, writing without blending: clears a damaged rectangle.</summary>
    internal nint FillPipeline => _fillPipeline != 0 ? _fillPipeline
        : _fillPipeline = CreatePipeline("fullscreen_vertex\0"u8, "fill_fragment\0"u8, "Fuju fill"u8, blend: false);

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.Path"/> batches.</summary>
    internal nint PathPipeline => _pathPipeline != 0 ? _pathPipeline
        : _pathPipeline = CreatePipeline("path_vertex\0"u8, "path_fragment\0"u8, "Fuju paths"u8);

    /// <summary>The coverage pass's fill of a piece's triangles into the stencil, writing no colour.</summary>
    internal nint PathStencilPipeline => _pathStencilPipeline != 0 ? _pathStencilPipeline
        : _pathStencilPipeline = CreatePathPipeline("path_coverage_vertex\0"u8, "path_stencil_fragment\0"u8, "Fuju path stencil"u8,
            MTL.PixelFormatR8Unorm, PathBlend.NoWrite, PathSampleCount);

    /// <summary>The coverage pass's quad that writes a piece's alpha where the stencil is not zero.</summary>
    internal nint PathCoverPipeline => _pathCoverPipeline != 0 ? _pathCoverPipeline
        : _pathCoverPipeline = CreatePathPipeline("path_cover_vertex\0"u8, "path_cover_fragment\0"u8, "Fuju path cover"u8,
            MTL.PixelFormatR8Unorm, PathBlend.Coverage, PathSampleCount);

    /// <summary>The blur pass's quad that blurs a silhouette along its rows, single-sampled and unblended.</summary>
    internal nint PathBlurPipeline => _pathBlurPipeline != 0 ? _pathBlurPipeline
        : _pathBlurPipeline = CreatePathPipeline("path_cover_vertex\0"u8, "path_blur_fragment\0"u8, "Fuju path blur"u8,
            MTL.PixelFormatR8Unorm, PathBlend.None, 1);

    /// <summary>The colour pass's fill of a piece's triangles into the stencil, writing no colour.</summary>
    internal nint PathColorStencilPipeline => _pathColorStencilPipeline != 0 ? _pathColorStencilPipeline
        : _pathColorStencilPipeline = CreatePathPipeline("path_coverage_vertex\0"u8, "path_stencil_fragment\0"u8, "Fuju colour path stencil"u8,
            MTL.PixelFormatRGBA8Unorm, PathBlend.NoWrite, PathSampleCount);

    /// <summary>The colour pass's quad that zeroes the stencil, writing no colour.</summary>
    internal nint PathColorResetPipeline => _pathColorResetPipeline != 0 ? _pathColorResetPipeline
        : _pathColorResetPipeline = CreatePathPipeline("path_cover_vertex\0"u8, "path_stencil_fragment\0"u8, "Fuju colour path reset"u8,
            MTL.PixelFormatRGBA8Unorm, PathBlend.NoWrite, PathSampleCount);

    /// <summary>The colour pass's quad of a paint or a shadow, blended premultiplied.</summary>
    internal nint PathPaintPipeline => _pathPaintPipeline != 0 ? _pathPaintPipeline
        : _pathPaintPipeline = CreatePathPipeline("path_cover_vertex\0"u8, "path_paint_fragment\0"u8, "Fuju colour path paint"u8,
            MTL.PixelFormatRGBA8Unorm, PathBlend.Premultiplied, PathSampleCount);

    /// <summary>Increments the stencil under front-facing triangles and decrements it under back-facing ones: the non-zero rule.</summary>
    internal nint PathNonZeroState => _pathNonZeroState != 0 ? _pathNonZeroState
        : _pathNonZeroState = CreateStencilState(MTL.CompareFunctionAlways, MTL.StencilOperationIncrementWrap, MTL.StencilOperationDecrementWrap);

    /// <summary>Inverts the stencil under every triangle: the even-odd rule (only its lowest bit counts).</summary>
    internal nint PathEvenOddState => _pathEvenOddState != 0 ? _pathEvenOddState
        : _pathEvenOddState = CreateStencilState(MTL.CompareFunctionAlways, MTL.StencilOperationInvert, MTL.StencilOperationInvert);

    /// <summary>Passes where the stencil is not zero and zeroes it there.</summary>
    internal nint PathCoverState => _pathCoverState != 0 ? _pathCoverState
        : _pathCoverState = CreateStencilState(MTL.CompareFunctionNotEqual, MTL.StencilOperationZero, MTL.StencilOperationZero);

    /// <summary>Passes where the stencil is not zero and keeps it.</summary>
    internal nint PathPaintKeepState => _pathPaintKeepState != 0 ? _pathPaintKeepState
        : _pathPaintKeepState = CreateStencilState(MTL.CompareFunctionNotEqual, MTL.StencilOperationKeep, MTL.StencilOperationKeep);

    /// <summary>Passes everywhere and keeps the stencil: a shadow.</summary>
    internal nint PathShadowState => _pathShadowState != 0 ? _pathShadowState
        : _pathShadowState = CreateStencilState(MTL.CompareFunctionAlways, MTL.StencilOperationKeep, MTL.StencilOperationKeep);

    /// <summary>The number of samples per pixel of the coverage pass.</summary>
    internal const int PathSampleCount = 4;

    /// <summary>The context shared by every renderer in the process.</summary>
    internal static MetalContext Shared => s_shared ??= Create();

    /// <summary>The system default device.</summary>
    internal nint Device { get; }

    /// <summary>The command queue all renderers submit to.</summary>
    internal nint CommandQueue { get; }

    /// <summary>The shader library.</summary>
    internal nint Library { get; }

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.Quad"/> batches.</summary>
    internal nint QuadPipeline { get; }

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.MonoSprite"/> batches.</summary>
    internal nint MonoSpritePipeline { get; }

    /// <summary>
    /// Creates a context with its own device objects from the shader library that was compiled at
    /// build time and embedded in this assembly. <see cref="Shared"/> is what renderers use.
    /// </summary>
    internal static MetalContext Create()
    {
        nint device = MetalFunctions.MTLCreateSystemDefaultDevice();
        if (device == 0)
            throw new NotSupportedException("No Metal device is available.");
        return new MetalContext(device, LoadEmbeddedLibrary(device));
    }

    private static nint LoadEmbeddedLibrary(nint device)
    {
        ReadOnlySpan<byte> bytes = ShaderLibrary.Bytes;
        nint data;
        fixed (byte* p = bytes)
            data = LibSystem.dispatch_data_create(p, (nuint)bytes.Length, 0, 0);

        nint error = 0;
        nint library = Msg.Id(device, Sel.NewLibraryWithDataError, data, (nint)(&error));
        ObjC.Release(data);
        if (library == 0)
            throw new InvalidOperationException("Metal could not load the embedded shader library: " + Foundation.Describe(error));
        return library;
    }

    /// <summary>
    /// Creates a render pipeline descriptor for one primitive kind: premultiplied-alpha blending onto
    /// a BGRA8 target. The caller releases it.
    /// </summary>
    internal nint NewPipelineDescriptor(ReadOnlySpan<byte> vertexName, ReadOnlySpan<byte> fragmentName, ReadOnlySpan<byte> label, bool blend = true)
    {
        nint vertex = NewFunction(vertexName);
        nint fragment = NewFunction(fragmentName);

        nint descriptor = Msg.Id(Msg.Id(ObjC.Class("MTLRenderPipelineDescriptor"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Void(descriptor, Sel.SetVertexFunction, vertex);
        Msg.Void(descriptor, Sel.SetFragmentFunction, fragment);
        ObjC.Release(vertex);
        ObjC.Release(fragment);

        nint labelString = NewAsciiString(label);
        Msg.Void(descriptor, Sel.SetLabel, labelString);
        ObjC.Release(labelString);

        nint attachment = Msg.Id(Msg.Id(descriptor, Sel.ColorAttachments), Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(attachment, Sel.SetPixelFormat, MTL.PixelFormatBGRA8Unorm);
        if (!blend)
            return descriptor;
        Msg.Void(attachment, Sel.SetBlendingEnabled, (byte)1);
        Msg.Void(attachment, Sel.SetSourceRgbBlendFactor, MTL.BlendFactorOne);
        Msg.Void(attachment, Sel.SetDestinationRgbBlendFactor, MTL.BlendFactorOneMinusSourceAlpha);
        Msg.Void(attachment, Sel.SetSourceAlphaBlendFactor, MTL.BlendFactorOne);
        Msg.Void(attachment, Sel.SetDestinationAlphaBlendFactor, MTL.BlendFactorOneMinusSourceAlpha);
        return descriptor;
    }

    private nint CreatePipeline(ReadOnlySpan<byte> vertexName, ReadOnlySpan<byte> fragmentName, ReadOnlySpan<byte> label, bool blend = true)
    {
        nint descriptor = NewPipelineDescriptor(vertexName, fragmentName, label, blend);
        nint error = 0;
        nint pipeline = Msg.Id(Device, Sel.NewRenderPipelineStateWithDescriptorError, descriptor, (nint)(&error));
        ObjC.Release(descriptor);
        if (pipeline == 0)
            throw new InvalidOperationException("Metal could not create the pipeline state: " + Foundation.Describe(error));
        return pipeline;
    }

    internal string? LastEffectError => _effects.LastError;

    internal bool TryPrepareEffect(EffectShader shader) => _effects.TryPrepare(this, shader);

    internal bool TryGetEffectPipeline(EffectShader shader, bool blend, out nint pipeline) =>
        _effects.TryGetPipeline(this, shader, blend, out pipeline);

    internal bool TryCompileEffectLibrary(string source, out nint library, out string? error)
    {
        nint nsSource = Foundation.NewString(source);
        nint nsError = 0;
        library = Msg.Id(Device, Sel.NewLibraryWithSourceOptionsError, nsSource, 0, (nint)(&nsError));
        ObjC.Release(nsSource);
        if (library != 0)
        {
            error = null;
            return true;
        }

        error = nsError != 0 ? Foundation.Describe(nsError) : "Metal could not compile the shader library.";
        return false;
    }

    internal bool TryCreateEffectPipeline(nint library, ReadOnlySpan<byte> vertexName, ReadOnlySpan<byte> fragmentName, bool blend,
        out nint pipeline, out string? error)
    {
        pipeline = 0;
        error = null;
        nint vName = NewAsciiString(vertexName[..^1]);
        nint vertex = Msg.Id(library, Sel.NewFunctionWithName, vName);
        ObjC.Release(vName);
        if (vertex == 0)
        {
            error = "Missing vertex entry point.";
            return false;
        }

        nint fName = NewAsciiString(fragmentName[..^1]);
        nint fragment = Msg.Id(library, Sel.NewFunctionWithName, fName);
        ObjC.Release(fName);
        if (fragment == 0)
        {
            ObjC.Release(vertex);
            error = "Missing fragment entry point.";
            return false;
        }

        nint descriptor = Msg.Id(Msg.Id(ObjC.Class("MTLRenderPipelineDescriptor"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Void(descriptor, Sel.SetVertexFunction, vertex);
        Msg.Void(descriptor, Sel.SetFragmentFunction, fragment);
        ObjC.Release(vertex);
        ObjC.Release(fragment);

        nint labelString = NewAsciiString("Fuju effect"u8);
        Msg.Void(descriptor, Sel.SetLabel, labelString);
        ObjC.Release(labelString);

        nint attachment = Msg.Id(Msg.Id(descriptor, Sel.ColorAttachments), Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(attachment, Sel.SetPixelFormat, MTL.PixelFormatBGRA8Unorm);
        if (blend)
        {
            Msg.Void(attachment, Sel.SetBlendingEnabled, (byte)1);
            Msg.Void(attachment, Sel.SetSourceRgbBlendFactor, MTL.BlendFactorOne);
            Msg.Void(attachment, Sel.SetDestinationRgbBlendFactor, MTL.BlendFactorOneMinusSourceAlpha);
            Msg.Void(attachment, Sel.SetSourceAlphaBlendFactor, MTL.BlendFactorOne);
            Msg.Void(attachment, Sel.SetDestinationAlphaBlendFactor, MTL.BlendFactorOneMinusSourceAlpha);
        }

        nint nsError = 0;
        pipeline = Msg.Id(Device, Sel.NewRenderPipelineStateWithDescriptorError, descriptor, (nint)(&nsError));
        ObjC.Release(descriptor);
        if (pipeline != 0)
            return true;

        error = nsError != 0 ? Foundation.Describe(nsError) : "Metal could not create the effect pipeline.";
        return false;
    }

    /// <summary>How a pipeline of the path passes writes its target.</summary>
    private enum PathBlend
    {
        /// <summary>Replaces it.</summary>
        None,

        /// <summary>Writes no colour: only the stencil changes.</summary>
        NoWrite,

        /// <summary>coverage = alpha + coverage · (1 − alpha): a piece over what the pieces before it wrote.</summary>
        Coverage,

        /// <summary>Premultiplied colour over what is there.</summary>
        Premultiplied,
    }

    /// <summary>
    /// A pipeline of the path passes: a target of <paramref name="format"/> with, when multisampled, an 8-bit stencil.
    /// </summary>
    private nint CreatePathPipeline(ReadOnlySpan<byte> vertexName, ReadOnlySpan<byte> fragmentName, ReadOnlySpan<byte> label, nuint format,
        PathBlend blend, int samples)
    {
        nint descriptor = NewPipelineDescriptor(vertexName, fragmentName, label, blend: false);
        nint attachment = Msg.Id(Msg.Id(descriptor, Sel.ColorAttachments), Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(attachment, Sel.SetPixelFormat, format);
        if (blend is PathBlend.Coverage or PathBlend.Premultiplied)
        {
            nuint destination = blend == PathBlend.Coverage ? MTL.BlendFactorOneMinusSourceColor : MTL.BlendFactorOneMinusSourceAlpha;
            Msg.Void(attachment, Sel.SetBlendingEnabled, (byte)1);
            Msg.Void(attachment, Sel.SetSourceRgbBlendFactor, MTL.BlendFactorOne);
            Msg.Void(attachment, Sel.SetDestinationRgbBlendFactor, destination);
            Msg.Void(attachment, Sel.SetSourceAlphaBlendFactor, MTL.BlendFactorOne);
            Msg.Void(attachment, Sel.SetDestinationAlphaBlendFactor, destination);
        }
        else if (blend == PathBlend.NoWrite)
        {
            Msg.Void(attachment, Sel.SetWriteMask, MTL.ColorWriteMaskNone);
        }

        if (samples > 1)
        {
            Msg.Void(descriptor, Sel.SetStencilAttachmentPixelFormat, MTL.PixelFormatStencil8);
            Msg.Void(descriptor, Sel.SetRasterSampleCount, (nuint)samples);
        }

        nint error = 0;
        nint pipeline = Msg.Id(Device, Sel.NewRenderPipelineStateWithDescriptorError, descriptor, (nint)(&error));
        ObjC.Release(descriptor);
        if (pipeline == 0)
            throw new InvalidOperationException("Metal could not create the pipeline state: " + Foundation.Describe(error));
        return pipeline;
    }

    private nint CreateStencilState(nuint compare, nuint frontPass, nuint backPass)
    {
        nint descriptor = Msg.Id(Msg.Id(ObjC.Class("MTLDepthStencilDescriptor"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        nint front = NewStencilDescriptor(compare, frontPass);
        nint back = NewStencilDescriptor(compare, backPass);
        Msg.Void(descriptor, Sel.SetFrontFaceStencil, front);
        Msg.Void(descriptor, Sel.SetBackFaceStencil, back);
        ObjC.Release(front);
        ObjC.Release(back);
        nint state = Msg.Id(Device, Sel.NewDepthStencilStateWithDescriptor, descriptor);
        ObjC.Release(descriptor);
        if (state == 0)
            throw new InvalidOperationException("Metal could not create a depth and stencil state.");
        return state;
    }

    private static nint NewStencilDescriptor(nuint compare, nuint pass)
    {
        nint stencil = Msg.Id(Msg.Id(ObjC.Class("MTLStencilDescriptor"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Void(stencil, Sel.SetStencilCompareFunction, compare);
        Msg.Void(stencil, Sel.SetStencilFailureOperation, MTL.StencilOperationKeep);
        Msg.Void(stencil, Sel.SetDepthFailureOperation, MTL.StencilOperationKeep);
        Msg.Void(stencil, Sel.SetDepthStencilPassOperation, pass);
        Msg.Void(stencil, Sel.SetReadMask, 0xFFu);
        Msg.Void(stencil, Sel.SetWriteMask, 0xFFu);
        return stencil;
    }

    private nint NewFunction(ReadOnlySpan<byte> nullTerminatedName)
    {
        nint name = NewAsciiString(nullTerminatedName[..^1]);
        nint function = Msg.Id(Library, Sel.NewFunctionWithName, name);
        ObjC.Release(name);
        if (function == 0)
            throw new InvalidOperationException("The shader library has no function " + Utf8.ToString(nullTerminatedName));
        return function;
    }

    private static nint NewAsciiString(ReadOnlySpan<byte> ascii)
    {
        Span<char> chars = stackalloc char[ascii.Length];
        for (int i = 0; i < ascii.Length; i++)
            chars[i] = (char)ascii[i];
        return Foundation.NewString(chars);
    }
}
