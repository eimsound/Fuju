using Fuju.Typography;

namespace Fuju.Theming;

/// <summary>
/// Resolves a <see cref="FontFamily"/> list through <see cref="ITextSystem.ResolveFont"/>, without the text system
/// knowing about lists. The contract says a family the text system cannot find resolves to the interface font; so
/// each name is resolved and compared with what no name gives, and the first that differs wins. Where none
/// differs, the interface font is used: San Francisco on Apple systems, the font Windows reports for dialogs on
/// Windows (<c>lfMessageFont</c>: Segoe UI on English Windows 11, where the theme's first name, a Segoe UI Variable
/// family, already matches), fontconfig's <c>sans-serif</c> on Linux and the bundled font on the web.
/// </summary>
/// <remarks>
/// A name that happens to be the interface font itself is indistinguishable from a missing one, and the result is
/// the same face either way. The last few results are kept, so resolving the same list for many text nodes costs
/// one comparison each.
/// </remarks>
internal static class FontFallback
{
    private const int CacheSize = 8;

    private static readonly Entry[] s_cache = new Entry[CacheSize];
    private static int s_next;

    /// <summary>
    /// Gives a text system the fonts the application loaded, before it resolves; null until the first font is loaded
    /// (<see cref="LoadedFonts"/>), so that an application without fonts of its own carries none of that code.
    /// </summary>
    internal static Action<ITextSystem>? Prepare;

    /// <summary>Makes sure a text system has every font the application loaded; call before resolving through it directly.</summary>
    public static void Ready(ITextSystem textSystem) => Prepare?.Invoke(textSystem);

    public static FontId Resolve(ITextSystem textSystem, FontFamily? family, int weight, bool italic, FontVariations? variations = null,
        OpticalSizing opticalSizing = OpticalSizing.Auto)
    {
        Prepare?.Invoke(textSystem);
        if (family is null || family.NameArray.Length == 0)
            return textSystem.ResolveFont(new FontDescriptor(null, weight, italic, variations, opticalSizing));

        for (int i = 0; i < CacheSize; i++)
        {
            ref Entry entry = ref s_cache[i];
            if (ReferenceEquals(entry.TextSystem, textSystem) && ReferenceEquals(entry.Family, family) && entry.Weight == weight && entry.Italic == italic &&
                entry.OpticalSizing == (byte)opticalSizing && FontVariations.Same(entry.Variations, variations))
                return entry.Font;
        }

        FontId system = textSystem.ResolveFont(new FontDescriptor(null, weight, italic, variations, opticalSizing));
        FontId result = system;
        string[] names = family.NameArray;
        for (int i = 0; i < names.Length; i++)
        {
            FontId candidate = textSystem.ResolveFont(new FontDescriptor(names[i], weight, italic, variations, opticalSizing));
            if (candidate != system)
            {
                result = candidate;
                break;
            }
        }

        s_cache[s_next] = new Entry
        {
            TextSystem = textSystem, Family = family, Weight = weight, Italic = italic, Variations = variations, OpticalSizing = (byte)opticalSizing,
            Font = result,
        };
        s_next = (s_next + 1) % CacheSize;
        return result;
    }

    /// <summary>Forgets every cached result; for a text system that is being disposed, and for tests.</summary>
    public static void Clear() => Array.Clear(s_cache);

    private struct Entry
    {
        public ITextSystem? TextSystem;
        public FontFamily? Family;
        public int Weight;
        public bool Italic;
        public FontVariations? Variations;
        public byte OpticalSizing;
        public FontId Font;
    }
}
