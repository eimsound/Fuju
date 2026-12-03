namespace Fuju.Windows.Interop;

/// <summary>
/// The system libraries this assembly binds to. Every native import names one of these constants.
/// </summary>
/// <remarks>
/// The same names are listed in <c>build/Fuju.Windows.targets</c>, which makes the imports bind
/// directly at link time under Native AOT instead of lazily at run time. Keep the two in sync.
/// </remarks>
internal static class Libraries
{
    public const string Kernel32 = "kernel32";
    public const string Advapi32 = "advapi32";
    public const string User32 = "user32";
    public const string Gdi32 = "gdi32";
    public const string Ole32 = "ole32";
    public const string Dwmapi = "dwmapi";
    public const string Shcore = "shcore";
    public const string Imm32 = "imm32";
    public const string D3D11 = "d3d11";
    public const string Dxgi = "dxgi";
    public const string DWrite = "dwrite";
    public const string D2D1 = "d2d1";              // Colour glyphs only (Typography/ColorGlyphRasterizer.cs).
    public const string DComp = "dcomp";
    public const string Shell32 = "shell32";
    public const string Shlwapi = "shlwapi";
    public const string Combase = "combase";            // Linked through runtimeobject.lib (the SDK has no combase.lib).
    public const string CoreMessaging = "coremessaging";
}
