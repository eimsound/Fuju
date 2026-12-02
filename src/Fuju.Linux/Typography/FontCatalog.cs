using System.Runtime.InteropServices;
using System.Text;
using Fuju.Linux.Typography.Interop;

namespace Fuju.Linux.Typography;

/// <summary>A face fontconfig chose: where it is and what it is.</summary>
internal readonly struct FaceMatch
{
    public FaceMatch(string path, int index, string family, float weight, bool italic)
    {
        Path = path;
        Index = index;
        Family = family;
        Weight = weight;
        Italic = italic;
    }

    /// <summary>The font file.</summary>
    public string Path { get; }

    /// <summary>The face's index in the file (fontconfig's index without its named-instance bits).</summary>
    public int Index { get; }

    /// <summary>The face's (first) family name.</summary>
    public string Family { get; }

    /// <summary>The face's weight on the OpenType scale; 400 where fontconfig gives a range (a variable face).</summary>
    public float Weight { get; }

    /// <summary>Whether the face is italic or oblique.</summary>
    public bool Italic { get; }
}

/// <summary>
/// The system's fonts through fontconfig: matching a description to a face, and ordered fallback lists for characters
/// a face cannot display. fontconfig's configuration (the distribution's and the user's) decides the defaults, aliases
/// and preferences, as it does for every other application on the desktop.
/// </summary>
/// <remarks>
/// <para>
/// <b>Matching.</b> A pattern with the family (or <c>sans-serif</c> for the interface font), the weight, the slant and
/// <c>scalable</c>, completed by <c>FcConfigSubstitute</c> and <c>FcDefaultSubstitute</c>, then <c>FcFontMatch</c>.
/// A family counts as found only when the match carries that family name (or the name is one of fontconfig's generic
/// families); otherwise the caller falls back to the interface font, as the contract requires, even where fontconfig
/// would substitute a metric-compatible family.
/// </para>
/// <para>
/// <b>Fallback.</b> <c>FcFontSort</c> for the requested family, weight and slant, with a language where the script
/// implies one (so that Han characters come from the Japanese, Korean or Chinese face as appropriate and emoji from the
/// colour emoji font), trimmed to the faces that add coverage. Lists are made once per family, weight, slant and
/// language and kept.
/// </para>
/// </remarks>
internal sealed unsafe class FontCatalog : IDisposable
{
    private readonly nint _config;
    private readonly List<nint> _sets = [];

    private FontCatalog(nint config) => _config = config;

    /// <summary>Opens fontconfig and its configuration; null, with the reason, when the library or its configuration is missing.</summary>
    public static FontCatalog? Open(out string? error)
    {
        error = Fontconfig.Load();
        if (error is not null)
            return null;
        nint config = Fontconfig.InitLoadConfigAndFonts();
        if (config == 0)
        {
            error = "fontconfig could not load its configuration";
            return null;
        }

        return new FontCatalog(config);
    }

    /// <summary>Finds the best face for a description.</summary>
    /// <param name="family">The family, or null for the interface font.</param>
    /// <param name="weight">The weight, 1 to 1000.</param>
    /// <param name="italic">Whether an italic is wanted.</param>
    /// <param name="match">The face.</param>
    /// <returns>Whether the face belongs to <paramref name="family"/> (always true for null).</returns>
    public bool Match(string? family, int weight, bool italic, out FaceMatch match)
    {
        match = default;
        nint pattern = CreatePattern(family ?? "sans-serif", weight, italic, null, false);
        int result;
        nint font = Fontconfig.FontMatch(_config, pattern, &result);
        Fontconfig.PatternDestroy(pattern);
        if (font == 0)
            return false;
        bool found = Read(font, out match) && (family is null || IsGeneric(family) || HasFamily(font, family));
        Fontconfig.PatternDestroy(font);
        return found && match.Path is not null;
    }

    /// <summary>The ordered fallback list for a family, weight, slant and language.</summary>
    /// <param name="family">The family the text asked for (the list starts with its faces).</param>
    /// <param name="weight">The weight.</param>
    /// <param name="italic">The slant.</param>
    /// <param name="language">A language (<c>ja</c>, <c>und-zsye</c> for emoji), or null.</param>
    /// <param name="colour">Whether colour faces are preferred (emoji presentation).</param>
    public FallbackList Sort(string family, int weight, bool italic, string? language, bool colour)
    {
        nint pattern = CreatePattern(family, weight, italic, language, colour);
        int result;
        FcFontSet* set = Fontconfig.FontSort(_config, pattern, 1, null, &result);
        Fontconfig.PatternDestroy(pattern);
        if (set != null)
            _sets.Add((nint)set);
        return new FallbackList(set);
    }

    public void Dispose()
    {
        foreach (nint set in _sets)
            Fontconfig.FontSetDestroy((FcFontSet*)set);
        _sets.Clear();
        // FcInitLoadConfigAndFonts gives the caller a configuration of its own (it is not made current).
        Fontconfig.ConfigDestroy(_config);
    }

    private nint CreatePattern(string family, int weight, bool italic, string? language, bool colour)
    {
        nint pattern = Fontconfig.PatternCreate();
        WithUtf8(family, pattern, Fontconfig.Family, static (p, name, value) => Fontconfig.PatternAddString(p, name, value));
        fixed (byte* name = Fontconfig.Weight)
            Fontconfig.PatternAddDouble(pattern, name, Fontconfig.WeightFromOpenTypeDouble(Math.Clamp(weight, 1, 1000)));
        fixed (byte* name = Fontconfig.Slant)
            Fontconfig.PatternAddInteger(pattern, name, italic ? Fontconfig.FcSlantItalic : Fontconfig.FcSlantRoman);
        fixed (byte* name = Fontconfig.Scalable)
            Fontconfig.PatternAddBool(pattern, name, 1);
        if (language is not null)
            WithUtf8(language, pattern, Fontconfig.Lang, static (p, name, value) => Fontconfig.PatternAddString(p, name, value));
        if (colour)
        {
            fixed (byte* name = Fontconfig.Color)
                Fontconfig.PatternAddBool(pattern, name, 1);
        }

        Fontconfig.ConfigSubstitute(_config, pattern, Fontconfig.FcMatchPattern);
        Fontconfig.DefaultSubstitute(pattern);
        return pattern;
    }

    private delegate int PatternWriter(nint pattern, byte* name, byte* value);

    private static void WithUtf8(string value, nint pattern, ReadOnlySpan<byte> name, PatternWriter write)
    {
        int length = Encoding.UTF8.GetByteCount(value);
        Span<byte> bytes = length < 256 ? stackalloc byte[length + 1] : new byte[length + 1];
        Encoding.UTF8.GetBytes(value, bytes);
        bytes[length] = 0;
        fixed (byte* n = name)
        fixed (byte* v = bytes)
            write(pattern, n, v);
    }

    /// <summary>Reads a face's file, index, family, weight and slant from a font pattern.</summary>
    internal static bool Read(nint font, out FaceMatch match)
    {
        match = default;
        byte* file;
        int index = 0, slant = 0;
        double weight;
        fixed (byte* name = Fontconfig.File)
        {
            if (Fontconfig.PatternGetString(font, name, 0, &file) != Fontconfig.FcResultMatch || file == null)
                return false;
        }

        fixed (byte* name = Fontconfig.Index)
            Fontconfig.PatternGetInteger(font, name, 0, &index);
        fixed (byte* name = Fontconfig.Slant)
            Fontconfig.PatternGetInteger(font, name, 0, &slant);
        fixed (byte* name = Fontconfig.Weight)
        {
            weight = Fontconfig.PatternGetDouble(font, name, 0, &weight) == Fontconfig.FcResultMatch
                ? Fontconfig.WeightToOpenTypeDouble(weight)
                : 400;
        }

        byte* family;
        string familyName = "";
        fixed (byte* name = Fontconfig.Family)
        {
            if (Fontconfig.PatternGetString(font, name, 0, &family) == Fontconfig.FcResultMatch && family != null)
                familyName = Marshal.PtrToStringUTF8((nint)family) ?? "";
        }

        // fontconfig's 90-synthetic.conf marks a face it would embolden or slant itself by changing the reported weight
        // and slant; the text system does its own synthesis, so the face's real style is recovered.
        int embolden = 0;
        fixed (byte* name = Fontconfig.Embolden)
            Fontconfig.PatternGetBool(font, name, 0, &embolden);
        if (embolden != 0)
            weight = 400;
        double* matrix;
        fixed (byte* name = Fontconfig.Matrix)
        {
            if (Fontconfig.PatternGetMatrix(font, name, 0, &matrix) == Fontconfig.FcResultMatch && matrix != null && matrix[1] != 0)
                slant = Fontconfig.FcSlantRoman;
        }

        match = new FaceMatch(Marshal.PtrToStringUTF8((nint)file) ?? "", index & 0xFFFF, familyName, (float)weight, slant != Fontconfig.FcSlantRoman);
        return match.Path.Length > 0;
    }

    private static bool HasFamily(nint font, string family)
    {
        fixed (byte* name = Fontconfig.Family)
        {
            for (int i = 0; ; i++)
            {
                byte* value;
                if (Fontconfig.PatternGetString(font, name, i, &value) != Fontconfig.FcResultMatch || value == null)
                    return false;
                if (string.Equals(Marshal.PtrToStringUTF8((nint)value), family, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
    }

    private static bool IsGeneric(string family) =>
        family.Equals("sans-serif", StringComparison.OrdinalIgnoreCase) || family.Equals("serif", StringComparison.OrdinalIgnoreCase) ||
        family.Equals("monospace", StringComparison.OrdinalIgnoreCase) || family.Equals("system-ui", StringComparison.OrdinalIgnoreCase) ||
        family.Equals("emoji", StringComparison.OrdinalIgnoreCase) || family.Equals("cursive", StringComparison.OrdinalIgnoreCase) ||
        family.Equals("fantasy", StringComparison.OrdinalIgnoreCase);
}

/// <summary>An ordered fallback list from <c>FcFontSort</c>, owned by the <see cref="FontCatalog"/> that made it.</summary>
internal readonly unsafe struct FallbackList
{
    private readonly FcFontSet* _set;

    public FallbackList(FcFontSet* set) => _set = set;

    /// <summary>The number of faces.</summary>
    public int Count => _set == null ? 0 : _set->Count;

    /// <summary>Whether face <paramref name="i"/> has a glyph for a code point, by fontconfig's coverage of it.</summary>
    public bool Covers(int i, int codePoint)
    {
        nint charset;
        fixed (byte* name = Fontconfig.CharSet)
        {
            if (Fontconfig.PatternGetCharSet(_set->Fonts[i], name, 0, &charset) != Fontconfig.FcResultMatch)
                return false;
        }

        return Fontconfig.CharSetHasChar(charset, (uint)codePoint) != 0;
    }

    /// <summary>Face <paramref name="i"/>.</summary>
    public bool Read(int i, out FaceMatch match) => FontCatalog.Read(_set->Fonts[i], out match);
}
