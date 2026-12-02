using System.Diagnostics.CodeAnalysis;

namespace Fuju.Typography;

/// <summary>The feature switch that keeps colour glyphs (emoji) in an application.</summary>
internal static class ColorGlyphSupport
{
    private const string SwitchName = "Fuju.ColorGlyphs.IsSupported";

    /// <summary>
    /// Whether colour glyphs are drawn: the feature switch <c>Fuju.ColorGlyphs.IsSupported</c>, true unless an
    /// application turns it off (<c>&lt;FujuColorGlyphs&gt;false&lt;/FujuColorGlyphs&gt;</c>), in which case trimming
    /// removes the colour glyph cache and every text system's colour rasteriser, and colour glyphs are left blank.
    /// </summary>
    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => !AppContext.TryGetSwitch(SwitchName, out bool enabled) || enabled;
}
