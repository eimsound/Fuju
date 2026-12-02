using Fuju.HarfRust;

namespace Fuju.Android.Typography;

/// <summary>Android system font catalog backed by AOSP's <c>font_fallback.xml</c> / <c>fonts.xml</c>.</summary>
internal sealed class AndroidFontCatalog : IFontCatalog
{
    private readonly AndroidFontsXml _xml;
    private readonly string[]? _scannedFiles;

    private AndroidFontCatalog(AndroidFontsXml xml, string[]? scannedFiles)
    {
        _xml = xml;
        _scannedFiles = scannedFiles;
    }

    public static AndroidFontCatalog Open(out string? unavailableReason)
    {
        AndroidFontsXml xml = AndroidFontsXml.LoadSystem();
        string[]? scanned = null;
        if (xml.FamilyCount == 0 && Directory.Exists("/system/fonts"))
        {
            scanned = Directory.GetFiles("/system/fonts", "*.tt*");
            Array.Sort(scanned, StringComparer.OrdinalIgnoreCase);
        }

        unavailableReason = xml.FamilyCount == 0 && (scanned is null || scanned.Length == 0)
            ? "No Android system fonts were found."
            : null;
        return new AndroidFontCatalog(xml, scanned);
    }

    public bool Match(string? family, int weight, bool italic, out FaceMatch match)
    {
        if (_xml.Match(family, weight, italic, out AndroidFontsXml.FontEntry found))
        {
            match = new FaceMatch(found.Path, found.Index, found.Family.Length > 0 ? found.Family : family ?? "sans-serif", found.Weight, found.Italic);
            return true;
        }

        if (_scannedFiles is { Length: > 0 } && family is null)
        {
            match = new FaceMatch(_scannedFiles[0], 0, "sans-serif", 400, false);
            return true;
        }

        match = default;
        return false;
    }

    public IFallbackList Sort(string family, int weight, bool italic, string? language, bool colour)
    {
        List<AndroidFontsXml.FontEntry> entries = _xml.BuildFallbackChain(family, weight, italic, language, colour);
        if (entries.Count == 0 && _scannedFiles is { Length: > 0 })
        {
            foreach (string file in _scannedFiles)
                entries.Add(new AndroidFontsXml.FontEntry(file, 0, Path.GetFileNameWithoutExtension(file), 400, false, null));
        }

        return new AndroidFallbackList(entries);
    }

    public void Dispose()
    {
    }
}

internal sealed class AndroidFallbackList(List<AndroidFontsXml.FontEntry> entries) : IFallbackList
{
    public int Count => entries.Count;

    public bool Covers(int index, int codePoint) => true;

    public bool Read(int index, out FaceMatch match)
    {
        if ((uint)index >= (uint)entries.Count)
        {
            match = default;
            return false;
        }

        AndroidFontsXml.FontEntry entry = entries[index];
        match = new FaceMatch(entry.Path, entry.Index, entry.Family, entry.Weight, entry.Italic);
        return true;
    }
}
