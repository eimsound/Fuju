// The browser's part of the webgpu.h bindings: what emdawnwebgpu v20260423.175430 has and wgpu-native does not
// (or the other way round), and the two declarations the shared file (WebGpuApi.cs) takes from its platform.

// Mono's browser runtime (.NET 11) mis-delivers a multi-field struct passed by value to an
// [UnmanagedCallersOnly] method under the interpreter: the wasm32 C ABI passes it as a pointer to a copy, and
// the generated thunk hands the interpreter the address of that pointer. Declaring the parameter as the
// pointer is exact on wasm32 and works under the interpreter and AOT alike.
// Native wgpu's file declares this as WGPUStringView itself.
global using unsafe WGPUCallbackStringView = Fuju.Interop.WebGpu.WGPUStringView*;

using System.Runtime.InteropServices;

namespace Fuju.Interop.WebGpu;

/// <summary>The module of the <c>webgpu.h</c> implementation on this platform (see <c>Fuju.Web.Interop.Libraries</c>).</summary>
internal static class WebGpuLibrary
{
    public const string Name = Fuju.Web.Interop.Libraries.WebGpu;
}

/// <summary>Chained-struct types. Members other than <see cref="ShaderSourceWGSL"/> differ between implementations.</summary>
internal enum WGPUSType : uint
{
    ShaderSourceWGSL = 0x00000002,

    /// <summary>emdawnwebgpu only: a surface on a canvas found by CSS selector.</summary>
    EmscriptenSurfaceSourceCanvasHTMLSelector = 0x00040000,
}

/// <summary>emdawnwebgpu's only surface source: a canvas, found by CSS selector (read as a NUL-terminated C string).</summary>
internal unsafe struct WGPUEmscriptenSurfaceSourceCanvasHTMLSelector
{
    public WGPUChainedStruct Chain;
    public WGPUStringView Selector;
}

internal static unsafe partial class WebGpuApi
{
    // Not declared here: wgpuSurfacePresent, which emdawnwebgpu defines as an abort (a browser presents when the
    // animation frame callback returns), and wgpu-native's wgpu.h extensions (wgpuDevicePoll, logging,
    // wgpuGetVersion), which emdawnwebgpu does not have.

    /// <summary>The bytes of a string view received as a callback argument (see <c>WGPUCallbackStringView</c>).</summary>
    public static ReadOnlySpan<byte> CallbackString(WGPUStringView* view) => view == null ? default : view->AsSpan();
}
