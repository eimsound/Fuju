using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Metal;

/// <summary><c>MTLOrigin</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MTLOrigin
{
    public nuint X;
    public nuint Y;
    public nuint Z;
}

/// <summary><c>MTLSize</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MTLSize
{
    public nuint Width;
    public nuint Height;
    public nuint Depth;
}

/// <summary><c>MTLRegion</c>: 48 bytes, passed by reference to a copy on arm64.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MTLRegion
{
    public MTLOrigin Origin;
    public MTLSize Size;

    public static MTLRegion Make2D(int x, int y, int width, int height) => new()
    {
        Origin = new MTLOrigin { X = (nuint)x, Y = (nuint)y, Z = 0 },
        Size = new MTLSize { Width = (nuint)width, Height = (nuint)height, Depth = 1 },
    };
}

/// <summary><c>MTLScissorRect</c>: four unsigned integers, passed by reference to a copy on arm64.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MTLScissorRect
{
    public nuint X;
    public nuint Y;
    public nuint Width;
    public nuint Height;
}

/// <summary><c>MTLClearColor</c>: four doubles.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MTLClearColor
{
    public double Red;
    public double Green;
    public double Blue;
    public double Alpha;
}

/// <summary>Values of the Metal enumerations this renderer uses, from the Metal headers.</summary>
internal static class MTL
{
    public const nuint PixelFormatR8Unorm = 10;
    public const nuint PixelFormatRG8Unorm = 30;
    public const nuint PixelFormatRGBA8Unorm = 70;
    public const nuint PixelFormatBGRA8Unorm = 80;
    public const nuint PixelFormatStencil8 = 253;

    public const nuint TextureType2DArray = 3;
    public const nuint TextureType2DMultisample = 4;

    public const nuint BlendFactorOne = 1;
    public const nuint BlendFactorOneMinusSourceColor = 3;
    public const nuint BlendFactorOneMinusSourceAlpha = 5;

    public const nuint ColorWriteMaskNone = 0;

    public const nuint CompareFunctionNotEqual = 5;
    public const nuint CompareFunctionAlways = 7;

    public const nuint StencilOperationKeep = 0;
    public const nuint StencilOperationZero = 1;
    public const nuint StencilOperationInvert = 5;
    public const nuint StencilOperationIncrementWrap = 6;
    public const nuint StencilOperationDecrementWrap = 7;

    public const nuint PrimitiveTypeTriangle = 3;

    public const nuint PrimitiveTypeTriangleStrip = 4;

    public const nuint LoadActionDontCare = 0;
    public const nuint LoadActionLoad = 1;
    public const nuint LoadActionClear = 2;
    public const nuint StoreActionDontCare = 0;
    public const nuint StoreActionStore = 1;
    public const nuint StoreActionMultisampleResolve = 2;

    public const nuint StorageModeShared = 0;
    public const nuint StorageModePrivate = 2;

    /// <summary><c>MTLResourceStorageModeShared | MTLResourceCPUCacheModeWriteCombined</c>.</summary>
    public const nuint ResourceSharedWriteCombined = (StorageModeShared << 4) | 1;

    /// <summary><c>MTLResourceStorageModeShared</c> with the default cache mode, for buffers the CPU reads.</summary>
    public const nuint ResourceShared = StorageModeShared << 4;

    public const nuint TextureUsageShaderRead = 1;
    public const nuint TextureUsageRenderTarget = 4;

    public const nuint CommandBufferStatusCompleted = 4;
    public const nuint CommandBufferStatusError = 5;
}

/// <summary>The Metal framework's C functions.</summary>
internal static partial class MetalFunctions
{
    [LibraryImport(Libraries.Metal)]
    internal static partial nint MTLCreateSystemDefaultDevice();
}

/// <summary>The <c>objc_msgSend</c> signatures that only Metal uses.</summary>
internal static unsafe partial class MetalMsg
{
    private static readonly void* s_send = LibSystem.Symbol("objc_msgSend"u8);

    /// <summary><c>void (MTLClearColor)</c> — <c>v@:{?=dddd}</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, MTLClearColor a) =>
        ((delegate* unmanaged<nint, nint, MTLClearColor, void>)s_send)(self, sel, a);

    /// <summary><c>void (MTLScissorRect)</c> — <c>v@:{?=QQQQ}</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, MTLScissorRect a) =>
        ((delegate* unmanaged<nint, nint, MTLScissorRect, void>)s_send)(self, sel, a);

    /// <summary><c>void (id, NSUInteger, NSUInteger)</c> — <c>v@:@QQ</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a, nuint b, nuint c) =>
        ((delegate* unmanaged<nint, nint, nint, nuint, nuint, void>)s_send)(self, sel, a, b, c);

    /// <summary><c>void (id, NSUInteger)</c> — <c>v@:@Q</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a, nuint b) =>
        ((delegate* unmanaged<nint, nint, nint, nuint, void>)s_send)(self, sel, a, b);

    /// <summary><c>void (const void *, NSUInteger, NSUInteger)</c> — <c>v@:r^vQQ</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, void* a, nuint b, nuint c) =>
        ((delegate* unmanaged<nint, nint, void*, nuint, nuint, void>)s_send)(self, sel, a, b, c);

    /// <summary><c>void (NSUInteger, NSUInteger, NSUInteger, NSUInteger)</c> — <c>v@:QQQQ</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nuint a, nuint b, nuint c, nuint d) =>
        ((delegate* unmanaged<nint, nint, nuint, nuint, nuint, nuint, void>)s_send)(self, sel, a, b, c, d);

    /// <summary>
    /// <c>void (id, NSUInteger, NSUInteger, NSUInteger, MTLSize, id, NSUInteger, NSUInteger, MTLOrigin)</c> —
    /// <c>v@:@QQQ{?=QQQ}@QQ{?=QQQ}</c> (<c>copyFromBuffer:…toTexture:…</c>).
    /// </summary>
    internal static void Void(nint self, nint sel, nint a, nuint b, nuint c, nuint d, MTLSize e, nint f, nuint g, nuint h, MTLOrigin i) =>
        ((delegate* unmanaged<nint, nint, nint, nuint, nuint, nuint, MTLSize, nint, nuint, nuint, MTLOrigin, void>)s_send)(self, sel, a, b, c, d, e, f, g, h, i);

    /// <summary>
    /// <c>void (id, NSUInteger, NSUInteger, MTLOrigin, MTLSize, id, NSUInteger, NSUInteger, NSUInteger)</c> —
    /// <c>v@:@QQ{?=QQQ}{?=QQQ}@QQQ</c> (<c>copyFromTexture:…toBuffer:…</c>).
    /// </summary>
    internal static void Void(nint self, nint sel, nint a, nuint b, nuint c, MTLOrigin d, MTLSize e, nint f, nuint g, nuint h, nuint i) =>
        ((delegate* unmanaged<nint, nint, nint, nuint, nuint, MTLOrigin, MTLSize, nint, nuint, nuint, nuint, void>)s_send)(self, sel, a, b, c, d, e, f, g, h, i);

    /// <summary><c>id (id, NSUInteger, id *, id *)</c> — <c>@@:@Q^@^@</c> (pipeline creation with reflection).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nint a, nuint b, nint* c, nint* d) =>
        ((delegate* unmanaged<nint, nint, nint, nuint, nint*, nint*, nint>)s_send)(self, sel, a, b, c, d);

    /// <summary><c>id (id, IOSurfaceRef, NSUInteger)</c> — <c>@@:^vQ</c> (<c>newTextureWithDescriptor:iosurface:plane:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nint a, nint b, nuint c) =>
        ((delegate* unmanaged<nint, nint, nint, nint, nuint, nint>)s_send)(self, sel, a, b, c);
}
