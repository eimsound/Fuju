namespace Fuju.Android.Typography;

/// <summary>
/// Parses AOSP's <c>font_fallback.xml</c> / <c>fonts.xml</c> / <c>fonts_customization.xml</c> without pulling in
/// <c>System.Xml</c>, resolves family aliases and chooses primary and language/emoji fallback chains.
/// </summary>
internal sealed class AndroidFontsXml
{
    internal readonly struct FontEntry
    {
        public FontEntry(string path, int index, string family, int weight, bool italic, string? fallbackFor)
        {
            Path = path;
            Index = index;
            Family = family;
            Weight = weight;
            Italic = italic;
            FallbackFor = fallbackFor;
        }

        public string Path { get; }
        public int Index { get; }
        public string Family { get; }
        public int Weight { get; }
        public bool Italic { get; }
        public string? FallbackFor { get; }
    }

    internal sealed class FamilyGroup
    {
        public FamilyGroup(string? name, string? lang, List<FontEntry> fonts)
        {
            Name = name;
            Lang = lang;
            Fonts = fonts;
        }

        public string? Name { get; }
        public string? Lang { get; }
        public List<FontEntry> Fonts { get; }
    }

    private sealed class AliasEntry
    {
        public required string Name;
        public required string To;
        public int? Weight;
    }

    private readonly List<FamilyGroup> _families = [];
    private readonly Dictionary<string, FamilyGroup> _named = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AliasEntry> _aliases = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, bool> _fileExists;
    private readonly string[] _fontDirs;

    private static readonly string[] DefaultFontDirs = ["/system/fonts", "/product/fonts", "/system/product/fonts"];
    private static readonly string[] DefaultXmlFiles = ["/system/etc/font_fallback.xml", "/system/etc/fonts.xml", "/product/etc/fonts_customization.xml"];

    public AndroidFontsXml(Func<string, bool>? fileExists = null, string[]? fontDirs = null)
    {
        _fileExists = fileExists ?? File.Exists;
        _fontDirs = fontDirs ?? DefaultFontDirs;
    }

    public int FamilyCount => _families.Count;

    public static AndroidFontsXml LoadSystem()
    {
        var catalog = new AndroidFontsXml();
        foreach (string xmlPath in DefaultXmlFiles)
        {
            if (File.Exists(xmlPath))
                catalog.ParseXml(File.ReadAllText(xmlPath));
        }

        return catalog;
    }

    public void ParseXml(string xml)
    {
        var familyStack = new Stack<(string? Name, string? Lang, List<FontEntry> Fonts)>();
        bool insideFont = false;
        int fontWeight = 400;
        bool fontItalic = false;
        int fontIndex = 0;
        string? fontFallbackFor = null;
        int textStart = -1;

        int i = 0;
        int n = xml.Length;
        while (i < n)
        {
            int lt = xml.IndexOf('<', i);
            if (lt < 0)
                break;

            if (lt + 4 <= n && xml.AsSpan(lt, 4).SequenceEqual("<!--"))
            {
                int endComment = xml.IndexOf("-->", lt + 4, StringComparison.Ordinal);
                i = endComment < 0 ? n : endComment + 3;
                continue;
            }

            if (lt + 2 <= n && (xml[lt + 1] == '?' || xml[lt + 1] == '!'))
            {
                int endDecl = xml.IndexOf('>', lt + 2);
                i = endDecl < 0 ? n : endDecl + 1;
                continue;
            }

            if (insideFont && textStart >= 0)
            {
                string fileText = xml.Substring(textStart, lt - textStart).Trim();
                if (fileText.Length > 0 && familyStack.Count > 0)
                {
                    string? resolvedPath = ResolveFontPath(fileText);
                    if (resolvedPath is not null)
                    {
                        var top = familyStack.Peek();
                        string familyName = top.Name ?? "";
                        top.Fonts.Add(new FontEntry(resolvedPath, fontIndex, familyName, fontWeight, fontItalic, fontFallbackFor));
                    }
                }

                insideFont = false;
                textStart = -1;
            }

            int gt = FindTagEnd(xml, lt + 1);
            if (gt < 0)
                break;

            ReadOnlySpan<char> inner = xml.AsSpan(lt + 1, gt - lt - 1).Trim();
            i = gt + 1;
            if (inner.IsEmpty)
                continue;

            bool closing = inner[0] == '/';
            if (closing)
            {
                string tagName = ReadTagName(inner[1..]);
                if (tagName.Equals("family", StringComparison.OrdinalIgnoreCase) && familyStack.Count > 0)
                {
                    (string? famName, string? famLang, List<FontEntry> famFonts) = familyStack.Pop();
                    if (famFonts.Count > 0)
                        AddFamily(famName, famLang, famFonts);
                }

                insideFont = false;
                textStart = -1;
                continue;
            }

            bool selfClosing = inner[^1] == '/';
            if (selfClosing)
                inner = inner[..^1].TrimEnd();

            string name = ReadTagName(inner);
            ReadOnlySpan<char> attrs = inner[name.Length..];

            if (name.Equals("family", StringComparison.OrdinalIgnoreCase))
            {
                string? famName = GetAttribute(attrs, "name");
                string? famLang = GetAttribute(attrs, "lang");
                // Nested <family> inside <family> in font_fallback.xml inherits name/lang if omitted.
                if (familyStack.Count > 0)
                {
                    var parent = familyStack.Peek();
                    famName ??= parent.Name;
                    famLang ??= parent.Lang;
                }

                if (!selfClosing)
                    familyStack.Push((famName, famLang, []));
            }
            else if (name.Equals("font", StringComparison.OrdinalIgnoreCase) && familyStack.Count > 0)
            {
                fontWeight = ParseIntAttr(attrs, "weight", 400);
                fontItalic = string.Equals(GetAttribute(attrs, "style"), "italic", StringComparison.OrdinalIgnoreCase);
                fontIndex = ParseIntAttr(attrs, "index", 0);
                fontFallbackFor = GetAttribute(attrs, "fallbackFor");
                if (!selfClosing)
                {
                    insideFont = true;
                    textStart = i;
                }
            }
            else if (name.Equals("alias", StringComparison.OrdinalIgnoreCase))
            {
                string? aliasName = GetAttribute(attrs, "name");
                string? to = GetAttribute(attrs, "to");
                int? weight = TryParseIntAttr(attrs, "weight");
                if (!string.IsNullOrEmpty(aliasName) && !string.IsNullOrEmpty(to))
                {
                    _aliases.TryAdd(aliasName, new AliasEntry { Name = aliasName, To = to, Weight = weight });
                }
            }
        }
    }

    public bool Match(string? family, int weight, bool italic, out FontEntry match)
    {
        match = default;
        if (_families.Count == 0)
            return false;

        int targetWeight = weight;
        string requested = string.IsNullOrWhiteSpace(family) ? "sans-serif" : family;
        FamilyGroup? group = ResolveFamily(requested, ref targetWeight);
        bool matchedRequested = group is not null;
        if (group is null && family is not null)
            return false;
        group ??= ResolveFamily("sans-serif", ref targetWeight) ?? _families[0];
        if (group.Fonts.Count == 0)
            return false;

        match = PickBestFace(group.Fonts, targetWeight, italic, preferNonFallbackFor: null);
        return matchedRequested || family is null;
    }

    public List<FontEntry> BuildFallbackChain(string family, int weight, bool italic, string? language, bool colour)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<FontEntry>();
        var langBucket = new List<FontEntry>();
        var emojiBucket = new List<FontEntry>();
        var restBucket = new List<FontEntry>();

        int targetWeight = weight;
        FamilyGroup? primary = ResolveFamily(family, ref targetWeight);
        if (primary is not null && primary.Fonts.Count > 0)
            AddUnique(seen, result, PickBestFace(primary.Fonts, targetWeight, italic, null));

        foreach (FamilyGroup group in _families)
        {
            if (group.Fonts.Count == 0 || ReferenceEquals(group, primary))
                continue;

            FontEntry entry = PickBestFace(group.Fonts, weight, italic, family);
            bool isEmoji = IsEmojiGroup(group, entry);
            if (isEmoji)
                AddUnique(seen, emojiBucket, entry);
            else if (LanguageMatches(group.Lang, language))
                AddUnique(seen, langBucket, entry);
            else
                AddUnique(seen, restBucket, entry);
        }

        if (colour)
            result.AddRange(emojiBucket);
        result.AddRange(langBucket);
        result.AddRange(restBucket);
        if (!colour)
            result.AddRange(emojiBucket);
        return result;
    }

    private FamilyGroup? ResolveFamily(string name, ref int weight)
    {
        string current = name;
        for (int depth = 0; depth < 8; depth++)
        {
            if (_named.TryGetValue(current, out FamilyGroup? found))
                return found;
            if (!_aliases.TryGetValue(current, out AliasEntry? alias))
                return null;
            if (alias.Weight is { } w && weight == 400)
                weight = w;
            current = alias.To;
        }

        return _named.GetValueOrDefault(current);
    }

    private void AddFamily(string? name, string? lang, List<FontEntry> fonts)
    {
        var group = new FamilyGroup(name, lang, fonts);
        _families.Add(group);
        if (!string.IsNullOrEmpty(name))
        {
            if (_named.TryGetValue(name, out FamilyGroup? existing))
                existing.Fonts.AddRange(fonts);
            else
                _named[name] = group;
        }
    }

    private string? ResolveFontPath(string fileName)
    {
        if (fileName.StartsWith('/'))
            return _fileExists(fileName) ? fileName : null;
        foreach (string dir in _fontDirs)
        {
            string candidate = dir.EndsWith('/') ? dir + fileName : dir + "/" + fileName;
            if (_fileExists(candidate))
                return candidate;
        }

        return null;
    }

    private static FontEntry PickBestFace(List<FontEntry> fonts, int weight, bool italic, string? preferNonFallbackFor)
    {
        FontEntry best = fonts[0];
        int bestScore = int.MaxValue;
        for (int i = 0; i < fonts.Count; i++)
        {
            FontEntry f = fonts[i];
            int fallbackPenalty = preferNonFallbackFor is not null && f.FallbackFor is not null &&
                !f.FallbackFor.Equals(preferNonFallbackFor, StringComparison.OrdinalIgnoreCase) ? 100_000 : 0;
            int score = fallbackPenalty + (f.Italic == italic ? 0 : 10_000) + Math.Abs(f.Weight - weight);
            if (score < bestScore)
            {
                bestScore = score;
                best = f;
            }
        }

        return best;
    }

    private static void AddUnique(HashSet<string> seen, List<FontEntry> target, in FontEntry entry)
    {
        string key = entry.Path + "\0" + entry.Index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (seen.Add(key))
            target.Add(entry);
    }

    private static bool IsEmojiGroup(FamilyGroup group, in FontEntry entry)
    {
        if (group.Lang is not null && group.Lang.Contains("Zsye", StringComparison.OrdinalIgnoreCase))
            return true;
        return entry.Path.Contains("Emoji", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LanguageMatches(string? groupLang, string? requested)
    {
        if (string.IsNullOrEmpty(groupLang) || string.IsNullOrEmpty(requested))
            return false;

        string normalizedReq = NormalizeLang(requested);
        // Comma/space-separated BCP 47 tags in Android's lang="..." attribute (e.g. "ja", "zh-Hans", "zh-Hant,zh-Bopo").
        int start = 0;
        while (start < groupLang.Length)
        {
            while (start < groupLang.Length && (groupLang[start] == ',' || groupLang[start] == ' '))
                start++;
            if (start >= groupLang.Length)
                break;
            int end = start;
            while (end < groupLang.Length && groupLang[end] != ',' && groupLang[end] != ' ')
                end++;
            ReadOnlySpan<char> tag = groupLang.AsSpan(start, end - start);
            if (TagMatches(tag, normalizedReq))
                return true;
            start = end + 1;
        }

        return false;
    }

    private static string NormalizeLang(string lang)
    {
        if (lang.Equals("zh-cn", StringComparison.OrdinalIgnoreCase) || lang.Equals("zh_CN", StringComparison.OrdinalIgnoreCase))
            return "zh-Hans";
        if (lang.Equals("zh-tw", StringComparison.OrdinalIgnoreCase) || lang.Equals("zh_TW", StringComparison.OrdinalIgnoreCase)
            || lang.Equals("zh-hk", StringComparison.OrdinalIgnoreCase) || lang.Equals("zh_HK", StringComparison.OrdinalIgnoreCase))
            return "zh-Hant";
        return lang;
    }

    private static bool TagMatches(ReadOnlySpan<char> candidate, string requested)
    {
        if (candidate.Equals(requested, StringComparison.OrdinalIgnoreCase))
            return true;
        int dash = requested.IndexOf('-');
        return dash > 0 && candidate.Equals(requested.AsSpan(0, dash), StringComparison.OrdinalIgnoreCase);
    }

    private static int FindTagEnd(string xml, int start)
    {
        char quote = '\0';
        for (int i = start; i < xml.Length; i++)
        {
            char c = xml[i];
            if (quote != '\0')
            {
                if (c == quote)
                    quote = '\0';
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == '>')
            {
                return i;
            }
        }

        return -1;
    }

    private static string ReadTagName(ReadOnlySpan<char> span)
    {
        int i = 0;
        while (i < span.Length && !char.IsWhiteSpace(span[i]) && span[i] != '/')
            i++;
        return span[..i].ToString();
    }

    private static string? GetAttribute(ReadOnlySpan<char> attrs, string name)
    {
        int i = 0;
        while (i < attrs.Length)
        {
            while (i < attrs.Length && char.IsWhiteSpace(attrs[i]))
                i++;
            if (i >= attrs.Length)
                break;
            int keyStart = i;
            while (i < attrs.Length && attrs[i] != '=' && !char.IsWhiteSpace(attrs[i]))
                i++;
            ReadOnlySpan<char> key = attrs[keyStart..i];
            while (i < attrs.Length && char.IsWhiteSpace(attrs[i]))
                i++;
            if (i >= attrs.Length || attrs[i] != '=')
                continue;
            i++;
            while (i < attrs.Length && char.IsWhiteSpace(attrs[i]))
                i++;
            if (i >= attrs.Length)
                break;
            char q = attrs[i];
            if (q != '"' && q != '\'')
                continue;
            i++;
            int valStart = i;
            while (i < attrs.Length && attrs[i] != q)
                i++;
            ReadOnlySpan<char> val = attrs[valStart..i];
            if (i < attrs.Length)
                i++;
            if (key.Equals(name, StringComparison.OrdinalIgnoreCase))
                return val.ToString();
        }

        return null;
    }

    private static int ParseIntAttr(ReadOnlySpan<char> attrs, string name, int fallback) =>
        int.TryParse(GetAttribute(attrs, name), System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : fallback;

    private static int? TryParseIntAttr(ReadOnlySpan<char> attrs, string name) =>
        int.TryParse(GetAttribute(attrs, name), System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : null;
}
