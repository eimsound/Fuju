namespace Fuju.Imaging.Svg;

/// <summary>
/// Parses and rasterises SVG documents with resvg, on any thread. Each call parses the document again and releases
/// everything it created before it returns, so no native object outlives a call or crosses an <c>await</c>.
/// </summary>
/// <remarks>
/// resvg converts <c>&lt;text&gt;</c> to paths while it parses, with the fonts of the options it is given. Loading the
/// system's fonts takes tens of milliseconds, so it happens once, the first time a document that contains a
/// <c>&lt;text</c> element is parsed; documents without text use options without fonts. Both option sets are
/// read-only after they are made and shared by every thread for the life of the process. With the library built
/// without SVG text (<c>FujuSvgText=false</c>) font loading is a no-op and text is not drawn.
/// </remarks>
internal static unsafe class SvgRasterizer
{
    private static readonly Lock s_lock = new();
    private static nint s_plain;
    private static nint s_fonts;

    /// <summary>The document's size in its own units (CSS pixels): its width and height, or its view box.</summary>
    /// <exception cref="ImageDecodeException">The data is not an SVG document resvg reads.</exception>
    public static Size ReadSize(ReadOnlySpan<byte> svg)
    {
        nint tree = Parse(svg);
        try
        {
            Resvg.SizeF size = Resvg.GetImageSize(tree);
            return new Size(size.Width, size.Height);
        }
        finally
        {
            Resvg.TreeDestroy(tree);
        }
    }

    /// <summary>
    /// Rasterises a document scaled to exactly <paramref name="width"/> by <paramref name="height"/> pixels (both
    /// axes independently, so a stretched SVG is drawn sharp): premultiplied RGBA.
    /// </summary>
    /// <param name="svg">The document: SVG text, or SVGZ.</param>
    /// <param name="width">The width of the raster, in pixels.</param>
    /// <param name="height">The height of the raster, in pixels.</param>
    /// <param name="monochrome">
    /// Whether to keep only coverage: every pixel becomes white at the document's alpha, for drawing tinted with a
    /// colour (the inherited foreground of an icon).
    /// </param>
    /// <param name="size">The document's own size, as <see cref="ReadSize"/> gives it.</param>
    /// <exception cref="ImageDecodeException">The data is not an SVG document resvg reads, or has no size.</exception>
    public static byte[] Render(ReadOnlySpan<byte> svg, int width, int height, bool monochrome, out Size size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        nint tree = Parse(svg);
        try
        {
            Resvg.SizeF own = Resvg.GetImageSize(tree);
            size = new Size(own.Width, own.Height);
            if (!(own.Width > 0 && own.Height > 0))
                throw new ImageDecodeException("The SVG document has no size.");
            var pixels = new byte[checked(width * height * 4)];
            var transform = new Resvg.Transform { A = width / own.Width, D = height / own.Height };
            fixed (byte* p = pixels)
                Resvg.Render(tree, transform, (uint)width, (uint)height, p);
            if (monochrome)
                ImagePixels.ToCoverage(pixels);
            return pixels;
        }
        finally
        {
            Resvg.TreeDestroy(tree);
        }
    }

    private static nint Parse(ReadOnlySpan<byte> svg)
    {
        if (svg.IsEmpty)
            throw new ImageDecodeException("The SVG document is empty.");
        nint options = Options(HasText(svg));
        nint tree;
        int status;
        fixed (byte* data = svg)
            status = Resvg.ParseTreeFromData(data, (nuint)svg.Length, options, &tree);
        if (status != Resvg.Ok || tree == 0)
            throw new ImageDecodeException(StatusMessage(status));
        return tree;
    }

    private static string StatusMessage(int status) => status switch
    {
        1 => "The SVG document is not valid UTF-8.",
        2 => "Compressed SVG (SVGZ) is not supported by this build.",
        4 => "The compressed SVG (SVGZ) data is damaged.",
        5 => "The SVG document has more elements than resvg accepts.",
        6 => "The SVG document has an invalid size.",
        _ => "The data is not an SVG document that can be read.",
    };

    /// <summary>Whether the document may contain text: a <c>&lt;text</c> tag, or compressed data, which cannot be searched.</summary>
    private static bool HasText(ReadOnlySpan<byte> svg) =>
        svg.IndexOf("<text"u8) >= 0 || (svg.Length > 2 && svg[0] == 0x1F && svg[1] == 0x8B);

    private static void SetFamily(nint options, string? family, delegate*<nint, byte*, void> set)
    {
        if (string.IsNullOrEmpty(family))
            return;
        byte[] name = new byte[System.Text.Encoding.UTF8.GetByteCount(family) + 1];
        System.Text.Encoding.UTF8.GetBytes(family, name);
        fixed (byte* p = name)
            set(options, p);
    }

    private static nint Options(bool fonts)
    {
        nint options = fonts ? Volatile.Read(ref s_fonts) : Volatile.Read(ref s_plain);
        if (options != 0)
            return options;
        lock (s_lock)
        {
            ref nint slot = ref fonts ? ref s_fonts : ref s_plain;
            if (slot == 0)
            {
                nint created = Resvg.OptionsCreate();
                if (fonts)
                {
                    Resvg.OptionsLoadSystemFonts(created);
                    SetFamily(created, SvgFontFamilies.SansSerif, &Resvg.OptionsSetSansSerifFamily);
                    SetFamily(created, SvgFontFamilies.SansSerif, &Resvg.OptionsSetFontFamily);
                    SetFamily(created, SvgFontFamilies.Serif, &Resvg.OptionsSetSerifFamily);
                    SetFamily(created, SvgFontFamilies.Monospace, &Resvg.OptionsSetMonospaceFamily);
                }
                Volatile.Write(ref slot, created);
            }

            return slot;
        }
    }
}
