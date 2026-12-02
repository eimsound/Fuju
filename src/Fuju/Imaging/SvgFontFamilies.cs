namespace Fuju.Imaging;

/// <summary>
/// The families SVG text uses for CSS's generic names (<c>sans-serif</c>, <c>serif</c>, <c>monospace</c>) and where a
/// document names none. resvg's own defaults are Arial, Times New Roman and Courier New, which macOS and Windows have
/// and Linux generally does not; a platform whose system decides these names elsewhere (Linux: fontconfig) sets them
/// when its text system starts. Null keeps resvg's default.
/// </summary>
/// <remarks>Read when the first SVG document with text is parsed; later changes do not apply to it.</remarks>
public static class SvgFontFamilies
{
    /// <summary>The family for <c>sans-serif</c>, and for text that names no family.</summary>
    public static string? SansSerif { get; set; }

    /// <summary>The family for <c>serif</c>.</summary>
    public static string? Serif { get; set; }

    /// <summary>The family for <c>monospace</c>.</summary>
    public static string? Monospace { get; set; }
}
