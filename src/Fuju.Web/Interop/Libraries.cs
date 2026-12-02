namespace Fuju.Web.Interop;

/// <summary>
/// The module names of the assembly's native imports.
/// </summary>
/// <remarks>
/// <para>
/// The browser runtime binds every native import at link time through a table that the SDK generates for each
/// module name equal to the file name of a <c>NativeFileReference</c>; nothing is looked up at run time.
/// <c>build/Fuju.Web.targets</c> references one archive per name:
/// </para>
/// <list type="bullet">
/// <item><see cref="Browser"/>: <c>fuju_web.a</c>, an empty archive. Its functions are JavaScript: this
/// assembly's library (<c>js/fuju_web.lib.js</c>) and Emscripten's own WebGL 2 and HTML5 libraries, all linked
/// into <c>dotnet.native.js</c>. The archive only registers the module name, and wasm-ld resolves the imports
/// against the JavaScript libraries.</item>
/// <item><see cref="WebGpu"/>: <c>wgpu_native.a</c>, emdawnwebgpu's <c>webgpu.cpp</c> compiled with the SDK's
/// Emscripten. The name is wgpu-native's, so the <c>webgpu.h</c> bindings name the same module on the web and
/// on native wgpu.</item>
/// </list>
/// </remarks>
internal static class Libraries
{
    /// <summary>JavaScript functions: Fuju's page integration, WebGL 2, the HTML5 API.</summary>
    public const string Browser = "fuju_web";

    /// <summary>The <c>webgpu.h</c> implementation.</summary>
    public const string WebGpu = "wgpu_native";
}
