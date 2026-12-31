using Fuju.HarfRust;
using Fuju.Typography;

namespace Fuju.Android.Typography;

/// <summary>
/// The Android text system: the system's fonts through <c>font_fallback.xml</c> / <c>fonts.xml</c>, shaping with
/// HarfRust, outlines from Skrifa and rasterisation with the core's exact-area rasteriser.
/// </summary>
public sealed class AndroidTextSystem : ITextSystem, IDisposable
{
    private readonly HarfRustTextSystem _inner;

    /// <summary>Opens the Android system font catalog and resolves the default interface font.</summary>
    public AndroidTextSystem()
    {
        AndroidFontCatalog catalog = AndroidFontCatalog.Open(out string? unavailableReason);
        _inner = new HarfRustTextSystem(catalog, unavailableReason);
    }

    /// <summary>Why the system's fonts are not available, or null when they are.</summary>
    public string? UnavailableReason => _inner.UnavailableReason;

    /// <inheritdoc/>
    public void AddFont(ReadOnlySpan<byte> data) => _inner.AddFont(data);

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
    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output) => _inner.ShapeRun(text, run, output);

    /// <inheritdoc/>
    public GlyphCorrection GlyphCorrection => _inner.GlyphCorrection;

    /// <inheritdoc/>
    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone) =>
        _inner.RasterizeGlyph(font, glyph, size, scale, subpixelX, subpixelY, tone);

    /// <inheritdoc/>
    public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground) =>
        _inner.RasterizeColorGlyph(font, glyph, size, scale, subpixelX, subpixelY, foreground);

    /// <summary>Releases every face, font, buffer and fallback list.</summary>
    public void Dispose() => _inner.Dispose();
}
