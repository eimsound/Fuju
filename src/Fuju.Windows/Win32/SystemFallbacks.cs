namespace Fuju.Windows.Win32;

/// <summary>
/// The routes taken where Windows lacks something Windows 11 has, for tests that run them on Windows 11. Each is
/// otherwise chosen by asking the system for the capability, never by version.
/// </summary>
[Flags]
internal enum SystemFallbacks
{
    /// <summary>Every capability the system has is used.</summary>
    None = 0,

    /// <summary>Frames are paced by <c>DwmFlush</c> instead of the compositor clock (<see cref="FramePacer"/>).</summary>
    CompositorClock = 1,

    /// <summary>Text uses <c>IDWriteFactory4</c> instead of <c>IDWriteFactory8</c> (<see cref="Typography.DirectWriteTextSystem"/>).</summary>
    TextFactory = 2,

    /// <summary>
    /// Colour glyphs are drawn layer by layer instead of by <c>ID2D1DeviceContext7</c>
    /// (<see cref="Typography.ColorGlyphRasterizer"/>).
    /// </summary>
    ColorGlyphDrawing = 4,

    /// <summary>The window's system backdrop (Mica, Acrylic) is refused, as <c>DWMWA_SYSTEMBACKDROP_TYPE</c> is on Windows 10.</summary>
    SystemBackdrop = 8,

    /// <summary>A popup's acrylic is refused, as where the system refuses <c>DWMWA_USE_HOSTBACKDROPBRUSH</c> or the composition it needs.</summary>
    PopupMaterial = 16,

    /// <summary>
    /// Cloaking is noticed without the <c>EVENT_OBJECT_CLOAKED</c> hook, as where <c>SetWinEventHook</c> fails
    /// (<see cref="Win32Window"/>'s frame suspension).
    /// </summary>
    CloakEvents = 32,

    /// <summary>Every fallback.</summary>
    All = CompositorClock | TextFactory | ColorGlyphDrawing | SystemBackdrop | PopupMaterial | CloakEvents,
}
