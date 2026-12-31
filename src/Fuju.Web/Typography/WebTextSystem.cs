using Fuju.HarfRust;
using Fuju.Imaging;
using Fuju.Typography;

namespace Fuju.Web.Typography;

/// <summary>
/// The browser text system: shapes text with HarfRust using in-memory fonts loaded via
/// <see cref="ITextSystem.AddFont"/> and rasterises glyph outlines and colour glyphs in C#; text none of those fonts
/// covers is measured and drawn by the browser in the user's own fonts (<see cref="BrowserFallbackGlyphs"/>).
/// </summary>
public sealed class WebTextSystem : ITextSystem, IDisposable
{
    private readonly HarfRustTextSystem _inner;

    /// <summary>Creates a browser text system backed by an in-memory <see cref="WebFontCatalog"/>.</summary>
    public WebTextSystem()
    {
        _inner = new HarfRustTextSystem(new WebFontCatalog(), unavailableReason: null, new BrowserFallbackGlyphs());
    }

    /// <summary>Overrides the default interface font family if a matching font has been loaded.</summary>
    internal bool SetInterfaceFamily(string? family) => _inner.SetInterfaceFamily(family);

    /// <inheritdoc/>
    public void AddFont(ReadOnlySpan<byte> data)
    {
        _inner.AddFont(data);
        SvgFontFamilies.AddFontData(data);
    }

    /// <inheritdoc/>
    public FontId ResolveFont(in FontDescriptor descriptor) => _inner.ResolveFont(descriptor);

    /// <inheritdoc/>
    public bool HasFamily(string family) => _inner.HasFamily(family);

    /// <inheritdoc/>
    public bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in System.Numerics.Matrix3x2 transform) =>
        _inner.AppendGlyphOutline(font, glyph, size, path, transform);

    /// <inheritdoc/>
    public FontMetrics GetFontMetrics(FontId font, float size) => _inner.GetFontMetrics(font, size);

    /// <inheritdoc/>
    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output) =>
        _inner.ShapeRun(text, run, output);

    /// <inheritdoc/>
    public GlyphCorrection GlyphCorrection => _inner.GlyphCorrection;

    /// <inheritdoc/>
    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone) =>
        _inner.RasterizeGlyph(font, glyph, size, scale, subpixelX, subpixelY, tone);

    /// <inheritdoc/>
    public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground) =>
        _inner.RasterizeColorGlyph(font, glyph, size, scale, subpixelX, subpixelY, foreground);

    /// <summary>Releases all native HarfRust font, buffer, and painter resources.</summary>
    public void Dispose() => _inner.Dispose();
}
