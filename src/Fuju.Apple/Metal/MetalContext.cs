using Fuju.Apple.Interop;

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
        internal static readonly nint NewLibraryWithSourceOptionsError = ObjC.Sel("newLibraryWithSource:options:error:"u8);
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
    }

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
    private nint _fillPipeline;
    private nint _pathPipeline;
    private nint _pathStencilPipeline;
    private nint _pathCoverPipeline;
    private nint _pathNonZeroState;
    private nint _pathEvenOddState;
    private nint _pathCoverState;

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

    /// <summary>One colour over the pass's scissor rectangle, writing without blending: clears a damaged rectangle.</summary>
    internal nint FillPipeline => _fillPipeline != 0 ? _fillPipeline
        : _fillPipeline = CreatePipeline("fullscreen_vertex\0"u8, "fill_fragment\0"u8, "Fuju fill"u8, blend: false);

    /// <summary>The pipeline state for <see cref="Fuju.Graphics.PrimitiveKind.Path"/> batches.</summary>
    internal nint PathPipeline => _pathPipeline != 0 ? _pathPipeline
        : _pathPipeline = CreatePipeline("path_vertex\0"u8, "path_fragment\0"u8, "Fuju paths"u8);

    /// <summary>The coverage pass's fill of a piece's triangles into the stencil, writing no colour.</summary>
    internal nint PathStencilPipeline => _pathStencilPipeline != 0 ? _pathStencilPipeline
        : _pathStencilPipeline = CreateCoveragePipeline("path_coverage_vertex\0"u8, "path_stencil_fragment\0"u8, "Fuju path stencil"u8, cover: false);

    /// <summary>The coverage pass's quad that writes a piece's alpha where the stencil is not zero.</summary>
    internal nint PathCoverPipeline => _pathCoverPipeline != 0 ? _pathCoverPipeline
        : _pathCoverPipeline = CreateCoveragePipeline("path_cover_vertex\0"u8, "path_cover_fragment\0"u8, "Fuju path cover"u8, cover: true);

    /// <summary>Increments the stencil under front-facing triangles and decrements it under back-facing ones: the non-zero rule.</summary>
    internal nint PathNonZeroState => _pathNonZeroState != 0 ? _pathNonZeroState
        : _pathNonZeroState = CreateStencilState(MTL.CompareFunctionAlways, MTL.StencilOperationIncrementWrap, MTL.StencilOperationDecrementWrap);

    /// <summary>Inverts the stencil under every triangle: the even-odd rule (only its lowest bit counts).</summary>
    internal nint PathEvenOddState => _pathEvenOddState != 0 ? _pathEvenOddState
        : _pathEvenOddState = CreateStencilState(MTL.CompareFunctionAlways, MTL.StencilOperationInvert, MTL.StencilOperationInvert);

    /// <summary>Passes where the stencil is not zero and zeroes it there.</summary>
    internal nint PathCoverState => _pathCoverState != 0 ? _pathCoverState
        : _pathCoverState = CreateStencilState(MTL.CompareFunctionNotEqual, MTL.StencilOperationZero, MTL.StencilOperationZero);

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

    /// <summary>
    /// Creates a context from Metal Shading Language source compiled at run time. Not used by the
    /// renderer; kept so that tests can compare the two ways of delivering shaders.
    /// </summary>
    internal static MetalContext CreateFromSource(string source)
    {
        nint device = MetalFunctions.MTLCreateSystemDefaultDevice();
        if (device == 0)
            throw new NotSupportedException("No Metal device is available.");

        nint text = Foundation.NewString(source);
        nint error = 0;
        nint library = Msg.Id(device, Sel.NewLibraryWithSourceOptionsError, text, 0, (nint)(&error));
        ObjC.Release(text);
        if (library == 0)
            throw new InvalidOperationException("Metal could not compile the shader source: " + Foundation.Describe(error));
        return new MetalContext(device, library);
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

    /// <summary>A pipeline of the coverage pass: an R8 target and an 8-bit stencil, four samples per pixel.</summary>
    private nint CreateCoveragePipeline(ReadOnlySpan<byte> vertexName, ReadOnlySpan<byte> fragmentName, ReadOnlySpan<byte> label, bool cover)
    {
        nint descriptor = NewPipelineDescriptor(vertexName, fragmentName, label, blend: false);
        nint attachment = Msg.Id(Msg.Id(descriptor, Sel.ColorAttachments), Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(attachment, Sel.SetPixelFormat, MTL.PixelFormatR8Unorm);
        if (cover)
        {
            // coverage = alpha + coverage · (1 − alpha): the piece over what the pieces before it wrote.
            Msg.Void(attachment, Sel.SetBlendingEnabled, (byte)1);
            Msg.Void(attachment, Sel.SetSourceRgbBlendFactor, MTL.BlendFactorOne);
            Msg.Void(attachment, Sel.SetDestinationRgbBlendFactor, MTL.BlendFactorOneMinusSourceColor);
            Msg.Void(attachment, Sel.SetSourceAlphaBlendFactor, MTL.BlendFactorOne);
            Msg.Void(attachment, Sel.SetDestinationAlphaBlendFactor, MTL.BlendFactorOneMinusSourceColor);
        }
        else
        {
            Msg.Void(attachment, Sel.SetWriteMask, MTL.ColorWriteMaskNone);
        }

        Msg.Void(descriptor, Sel.SetStencilAttachmentPixelFormat, MTL.PixelFormatStencil8);
        Msg.Void(descriptor, Sel.SetRasterSampleCount, (nuint)PathSampleCount);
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
        Msg.Void(stencil, Sel.SetReadMask, (nuint)0xFF);
        Msg.Void(stencil, Sel.SetWriteMask, (nuint)0xFF);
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
