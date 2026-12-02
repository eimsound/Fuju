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
    private static readonly Lock s_lock = new();
    private static readonly List<byte[]> s_fontData = [];
    private static int s_version;

    /// <summary>The family for <c>sans-serif</c>, and for text that names no family.</summary>
    public static string? SansSerif { get; set; }

    /// <summary>The family for <c>serif</c>.</summary>
    public static string? Serif { get; set; }

    /// <summary>The family for <c>monospace</c>.</summary>
    public static string? Monospace { get; set; }

    /// <summary>
    /// Registers an in-memory font file (TrueType, OpenType, or collection) so SVG text rendering can resolve families
    /// from it.
    /// </summary>
    /// <remarks>
    /// Useful on platforms without discoverable system fonts (such as WebAssembly). Duplicate font payloads are ignored.
    /// </remarks>
    /// <param name="data">The raw bytes of a font file.</param>
    /// <exception cref="ArgumentException"><paramref name="data"/> is empty.</exception>
    public static void AddFontData(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            throw new ArgumentException("The font data is empty.", nameof(data));

        lock (s_lock)
        {
            foreach (byte[] existing in s_fontData)
            {
                if (data.SequenceEqual(existing))
                    return;
            }

            s_fontData.Add(data.ToArray());
            s_version++;
        }
    }

    internal static (byte[][] Fonts, int Version) Snapshot()
    {
        lock (s_lock)
            return (s_fontData.Count == 0 ? [] : [.. s_fontData], s_version);
    }
}
