// Brings Microsoft's Fluent UI System Icons into Fuju: fetches the pinned release, verifies it, and generates what the
// framework ships from it. Run from the repository root:
//
//   dotnet run --file tools/icons/fluent-icons.cs -- fetch       download and verify the pinned release into the cache
//   dotnet run --file tools/icons/fluent-icons.cs -- generate    fetch if needed, then write every generated file:
//       src/Fuju/Glyphs.cs                                 the built-in controls' glyphs (the core)
//       src/Fuju.Icons.Fluent/Generated/*.g.cs             every icon of the set (the Fuju.Icons.Fluent package)
//       src/Fuju.Icons.Fluent/Generated/excluded.txt       the icons left out, with the reason
//       tests/Fuju.Icons.Fluent.Tests/Generated/*.g.cs     the catalogue the tests walk
//     --check-names <file>  also compare the names with a list (one per line), such as the sized exports of the
//                           @fluentui/react-icons package of the same release, and print the differences
//
// Source: https://github.com/microsoft/fluentui-system-icons, tag 1.1.347 (MIT License, Copyright (c) 2020 Microsoft
// Corporation; see THIRD-PARTY-NOTICES). The release is pinned by commit, and verified by the SHA-256 of the files
// taken from it (a sorted manifest of path and SHA-256 per file), so a re-compressed archive of the same commit is
// still accepted; the archive's own SHA-256 at the time of pinning is recorded and checked first.
//
// What is taken: assets/<group>/SVG/*.svg, assets/<group>/<locale or LTR or RTL>/SVG/*.svg and assets/<group>/metadata.json,
// with the official build's filter (importer/generate.js: files ending _regular, _filled, _light, _mono or _color;
// so the 56 files ending _ltr.svg/_rtl.svg after the style, which no official package ships, are not taken). Names
// follow the official exports of @fluentui/react-icons (importer/icon-name.js): ic_fluent_add_20_regular is
// Add20Regular, a locale variant TextBold16Regular_ko, a directional directory's variant ..._ltr. Mirroring in
// right-to-left layout comes from the group's metadata.json, directionType "mirror", as the official packages do it.
//
// The cache is artifacts/fluent-icons/<version>/ (artifacts/ is not committed; the archive is about 72 MB, the files
// taken about 29 MB). Generated files are committed, so building needs neither the network nor the cache.

using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

const string Version = "1.1.347";
const string Commit = "6c2c9075cf8952ef48369b2475233b6e9761efed";
const string ArchiveUrl = "https://codeload.github.com/microsoft/fluentui-system-icons/tar.gz/" + Commit;
const string ArchiveSha256 = "0a725d0b136a1194622a30f3eccbc048e4f685a576d40212251c43df07c94273";
const string ContentSha256 = "6a081fcd3256c98a65838bfe73a77dff199dad5a7acdd997308969970cc9aede";

// The vector path type of the core, written in full in generated code.
const string PathType = "global::Fuju.VectorPath";

// Coordinates are stored as multiples of 1/Precision of a view-box unit: 1/1024, a tenth of the rounding Microsoft's
// own web packages apply (two decimals), and at most 1/2048 unit (0.001 px at 32 px for a 16 px icon) from the source.
const int Precision = 1024;

if (!File.Exists("Fuju.slnx"))
{
    Console.Error.WriteLine("Run from the repository root.");
    return 64;
}

string command = args.Length > 0 ? args[0] : "generate";
string cache = Path.Combine("artifacts", "fluent-icons", Version);
string? checkNames = null;
for (int i = 1; i < args.Length; i++)
{
    if (args[i] == "--check-names") checkNames = args[++i];
    else if (args[i] == "--cache") cache = args[++i];
}

switch (command)
{
    case "fetch":
        return await Fetch(cache) ? 0 : 1;
    case "generate":
        if (!await Fetch(cache)) return 1;
        return Generate(cache, checkNames);
    default:
        Console.Error.WriteLine("usage: fluent-icons.cs fetch | generate [--check-names <file>]");
        return 64;
}

// ---------------------------------------------------------------------------------------------------------------------
// Fetching and verification

static async Task<bool> Fetch(string cache)
{
    string marker = Path.Combine(cache, "verified.txt");
    string assets = Path.Combine(cache, "assets");
    if (File.Exists(marker) && File.ReadAllText(marker).Trim() == ContentSha256 && ContentHash(assets) == ContentSha256)
        return true;

    Directory.CreateDirectory(cache);
    string archive = Path.Combine(cache, "source.tar.gz");
    if (!File.Exists(archive))
    {
        Console.WriteLine($"Downloading {ArchiveUrl}");
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("fuju-icons-tool");
        using var response = await http.GetAsync(ArchiveUrl, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        string partial = archive + ".partial";
        await using (var file = File.Create(partial))
            await response.Content.CopyToAsync(file);
        File.Move(partial, archive, true);
    }

    string archiveHash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(archive)));
    if (archiveHash != ArchiveSha256)
        Console.WriteLine($"note: the archive's SHA-256 is {archiveHash}, not the pinned {ArchiveSha256}; checking its contents");

    if (Directory.Exists(assets))
        Directory.Delete(assets, true);
    Extract(archive, assets);
    string content = ContentHash(assets);
    if (content != ContentSha256)
    {
        Console.Error.WriteLine($"error: the contents' SHA-256 is {content}, not the pinned {ContentSha256}. Not using them.");
        Directory.Delete(assets, true);
        return false;
    }

    File.WriteAllText(marker, content + "\n");
    Console.WriteLine($"Fluent UI System Icons {Version} ({Commit[..7]}) verified in {cache}");
    return true;
}

static bool IsTaken(string relative)
{
    // relative: <group>/metadata.json, <group>/SVG/<file> or <group>/<sub>/SVG/<file>
    string[] parts = relative.Split('/');
    string name = parts[^1];
    if (name.StartsWith('.') || name.StartsWith('_'))
        return false;
    if (parts.Length == 2 && name == "metadata.json")
        return true;
    if (parts.Length is not (3 or 4) || parts[^2] != "SVG" || !name.StartsWith("ic_fluent_"))
        return false;
    return name.EndsWith("_regular.svg") || name.EndsWith("_filled.svg") || name.EndsWith("_light.svg") ||
           name.EndsWith("_mono.svg") || name.EndsWith("_color.svg");
}

static void Extract(string archive, string assets)
{
    using var file = File.OpenRead(archive);
    using var gzip = new GZipStream(file, CompressionMode.Decompress);
    using var tar = new TarReader(gzip);
    string root = Path.GetFullPath(assets) + Path.DirectorySeparatorChar;
    while (tar.GetNextEntry() is { } entry)
    {
        if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
            continue;
        string[] parts = entry.Name.Split('/');
        if (parts.Length < 3 || parts[1] != "assets")
            continue;
        string relative = string.Join('/', parts[2..]);
        if (parts.Any(p => p is ".." or "." or "") || !IsTaken(relative))
            continue;
        string target = Path.GetFullPath(Path.Combine(assets, relative));
        if (!target.StartsWith(root, StringComparison.Ordinal))
            continue;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        entry.ExtractToFile(target, true);
    }
}

static string ContentHash(string assets)
{
    if (!Directory.Exists(assets))
        return "";
    var lines = new List<string>();
    foreach (string path in Directory.EnumerateFiles(assets, "*", SearchOption.AllDirectories))
    {
        string relative = Path.GetRelativePath(assets, path).Replace('\\', '/');
        lines.Add(relative + "\t" + Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))));
    }

    lines.Sort(StringComparer.Ordinal);
    return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n")));
}

// ---------------------------------------------------------------------------------------------------------------------
// Reading the set

static List<Icon> ReadIcons(string cache, out List<(string File, string Reason)> excluded)
{
    string assets = Path.Combine(cache, "assets");
    var icons = new List<Icon>();
    excluded = [];
    foreach (string group in Directory.GetDirectories(assets).Order(StringComparer.Ordinal))
    {
        string groupName = Path.GetFileName(group);
        string? direction = null, description = null, metaName = null;
        string metadataPath = Path.Combine(group, "metadata.json");
        if (File.Exists(metadataPath))
        {
            string json = File.ReadAllText(metadataPath);
            direction = JsonString(json, "directionType");
            description = JsonString(json, "description");
            metaName = JsonString(json, "name");
        }

        foreach (string file in Directory.EnumerateFiles(group, "*.svg", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(group, file).Replace('\\', '/');
            string[] parts = relative.Split('/');
            string stem = Path.GetFileNameWithoutExtension(parts[^1]);
            string npmPath = (parts.Length == 3 ? parts[0] + "/" : "") + stem["ic_fluent_".Length..];
            var id = IconName.Parse(npmPath);
            string export = IconName.Export(npmPath);
            bool mirrored = id.Direction is null && direction == "mirror";
            string official = (parts.Length == 3 ? parts[0] + "/" : "") + stem;
            Shape? shape = SvgShape.Read(File.ReadAllText(file), id.Style, out string? reason);
            if (shape is null)
            {
                excluded.Add((official, reason!));
                continue;
            }

            icons.Add(new Icon(export, official, metaName ?? groupName, int.Parse(id.Size, CultureInfo.InvariantCulture), id.Style,
                id.Qualifier, mirrored, description, groupName + "/" + relative, shape));
        }
    }

    var duplicates = icons.GroupBy(i => i.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
    if (duplicates.Count > 0)
        throw new InvalidOperationException("duplicate names: " + string.Join(", ", duplicates));
    icons.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
    return icons;
}

static string? JsonString(string json, string key)
{
    var match = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
    return match.Success ? Regex.Unescape(match.Groups[1].Value) : null;
}

// ---------------------------------------------------------------------------------------------------------------------
// Generation

static int Generate(string cache, string? checkNames)
{
    List<Icon> icons = ReadIcons(cache, out var excluded);
    var byOfficial = icons.ToDictionary(i => i.Official);

    if (checkNames is not null)
    {
        var expected = File.ReadAllLines(checkNames).Select(l => l.Trim()).Where(l => l.Length > 0).ToHashSet();
        var ours = icons.Select(i => i.Name).Concat(excluded.Select(e => IconName.Export(NpmPath(e.File)))).ToHashSet();
        var missing = ours.Where(n => !expected.Contains(n)).Order().ToList();
        Console.WriteLine($"names: {ours.Count} ours, {expected.Count} in the list, {missing.Count} of ours not in the list");
        foreach (string name in missing.Take(50)) Console.WriteLine("  not in the list: " + name);
    }

    // The package.
    string packageDir = Path.Combine("src", "Fuju.Icons.Fluent", "Generated");
    if (Directory.Exists(packageDir))
        foreach (string old in Directory.GetFiles(packageDir, "*.g.cs")) File.Delete(old);
    Directory.CreateDirectory(packageDir);
    long dataBytes = 0;
    foreach (var bucket in icons.GroupBy(i => i.Name[0]))
    {
        var sb = new StringBuilder();
        sb.Append(Header("the Fuju.Icons.Fluent package"));
        sb.Append("namespace Fuju;\n\npublic static partial class FluentIcons\n{\n");
        foreach (Icon icon in bucket)
        {
            byte[] data = icon.Shape.IsColor ? Encoder.EncodeColor(icon.Shape, Precision) : Encoder.Encode(icon.Shape, Precision);
            string decode = icon.Shape.IsColor ? "FromEncodedColor" : "FromEncoded";
            dataBytes += data.Length;
            sb.Append("    /// <summary>").Append(Summary(icon)).Append("</summary>\n");
            // Each icon keeps its path in a static of a holder class of its own: a static field per icon in FluentIcons
            // itself would make every application that reads one icon allocate the class's statics for all of them
            // (8 bytes each), since a class's statics are laid out and allocated as a whole.
            sb.Append("    public static ").Append(PathType).Append(' ').Append(icon.Name).Append(" => _").Append(icon.Name).Append(".Value;\n\n");
            sb.Append("    private static class _").Append(icon.Name).Append(" { internal static readonly ").Append(PathType)
              .Append(" Value = ").Append(PathType).Append('.').Append(decode).Append('(').Append(Literal(data)).Append(", ")
              .Append(icon.Shape.ViewBoxArgument(PathType)).Append(icon.Mirrored ? ", true" : "").Append("); }\n\n");
        }

        sb.Append("}\n");
        File.WriteAllText(Path.Combine(packageDir, $"FluentIcons.{bucket.Key}.g.cs"), sb.ToString());
    }

    var report = new StringBuilder();
    report.Append($"# Icons of Fluent UI System Icons {Version} ({Commit}) not in Fuju.Icons.Fluent, with the reason.\n");
    report.Append("# Generated by tools/icons/fluent-icons.cs. Multi-colour and gradient icons are supported natively in Fuju.\n");
    report.Append("# Not listed: the 56 files of the repository whose name ends in _ltr.svg or _rtl.svg after the style (such as\n");
    report.Append("# ic_fluent_text_number_list_20_regular_ltr.svg), which the official build (importer/generate.js) does not take and no\n");
    report.Append("# official package ships; their drawings are published under other names (TextNumberListLtr20Regular).\n");
    if (excluded.Count == 0)
        report.Append("\n(None: all official SVG exports are included.)\n");
    foreach (var group in excluded.GroupBy(e => e.Reason).OrderByDescending(g => g.Count()))
    {
        report.Append($"\n## {group.Key} ({group.Count()})\n");
        foreach (var e in group.OrderBy(e => e.File, StringComparer.Ordinal)) report.Append(e.File).Append('\n');
    }

    File.WriteAllText(Path.Combine(packageDir, "excluded.txt"), report.ToString());

    // The catalogue: every icon by name, for an application that lists or looks icons up at run time.
    WriteCatalogue(packageDir, icons);

    // The tests' catalogue: every icon with its official name, size and whether it mirrors.
    string testsDir = Path.Combine("tests", "Fuju.Icons.Fluent.Tests", "Generated");
    Directory.CreateDirectory(testsDir);
    var catalogue = new StringBuilder();
    catalogue.Append(Header("the tests of the Fuju.Icons.Fluent package"));
    catalogue.Append("namespace Fuju.Icons.Fluent.Tests;\n\ninternal static partial class Catalogue\n{\n");
    catalogue.Append($"    public const int Count = {icons.Count};\n\n    public const string Version = \"{Version}\";\n\n");
    // Arrays and bucketed switch statements rather than an iterator of lambdas or one huge switch expression
    // (which drives Roslyn's pattern-matching DecisionDagBuilder into OOM at 20k+ arms).
    catalogue.Append("    private static readonly string[] Names =\n    [\n");
    foreach (Icon icon in icons) catalogue.Append($"        \"{icon.Name}\",\n");
    catalogue.Append("    ];\n\n    private static readonly string[] Officials =\n    [\n");
    foreach (Icon icon in icons) catalogue.Append($"        \"{icon.Official}\",\n");
    catalogue.Append("    ];\n\n    private static readonly int[] Sizes =\n    [\n");
    foreach (Icon icon in icons) catalogue.Append($"        {icon.Size},\n");
    catalogue.Append("    ];\n\n    private static readonly bool[] Mirrored =\n    [\n");
    foreach (Icon icon in icons) catalogue.Append($"        {(icon.Mirrored ? "true" : "false")},\n");
    const int bucketSize = 512;
    int bucketCount = (icons.Count + bucketSize - 1) / bucketSize;
    catalogue.Append("    ];\n\n    private static global::Fuju.VectorPath Get(int index)\n    {\n        switch (index >> 9)\n        {\n");
    for (int b = 0; b < bucketCount; b++) catalogue.Append($"            case {b}: return Get{b}(index);\n");
    catalogue.Append("            default: throw new ArgumentOutOfRangeException(nameof(index));\n        }\n    }\n\n");
    for (int b = 0; b < bucketCount; b++)
    {
        int start = b * bucketSize;
        int end = Math.Min(start + bucketSize, icons.Count);
        catalogue.Append($"    private static global::Fuju.VectorPath Get{b}(int index)\n    {{\n        switch (index)\n        {{\n");
        for (int i = start; i < end; i++) catalogue.Append($"            case {i}: return FluentIcons.{icons[i].Name};\n");
        catalogue.Append("            default: throw new ArgumentOutOfRangeException(nameof(index));\n        }\n    }\n\n");
    }
    catalogue.Append("    public static IEnumerable<(string Name, string Official, int Size, bool Mirrored, Func<global::Fuju.VectorPath> Get)> All()\n    {\n");
    catalogue.Append("        for (int i = 0; i < Count; i++)\n        {\n            int index = i;\n");
    catalogue.Append("            yield return (Names[i], Officials[i], Sizes[i], Mirrored[i], () => Get(index));\n        }\n    }\n}\n");
    File.WriteAllText(Path.Combine(testsDir, "Catalogue.g.cs"), catalogue.ToString());

    // The core's glyphs.
    var glyphs = new StringBuilder();
    glyphs.Append(Header("the core (the built-in controls' glyphs)"));
    glyphs.Append(GlyphsPreamble.Text);
    foreach (var glyph in ControlGlyph.All)
    {
        Icon icon = byOfficial[glyph.Official];
        byte[] data = Encoder.Encode(icon.Shape, Precision);
        // Mirroring is the control's decision, as WinUI sets MirroredWhenRightToLeft per template, not the set's metadata
        // (which marks Arrow Up, but not Arrow Down, "mirror").
        bool mirrored = glyph.Mirrored;
        glyphs.Append("\n    /// <summary>").Append(glyph.Summary).Append("</summary>\n");
        glyphs.Append("    /// <remarks>Fluent UI System Icons <c>").Append(icon.Official).Append("</c> (<c>FluentIcons.").Append(icon.Name)
              .Append("</c>), on its ").Append(icon.Size).Append(" by ").Append(icon.Size).Append(" view box").Append(mirrored ? ", mirrored in a right-to-left layout" : "")
              .Append('.').Append(glyph.WinUI.Length > 0 ? " " + glyph.WinUI : "").Append("</remarks>\n");
        glyphs.Append("    public static ").Append(PathType).Append(' ').Append(glyph.Name).Append(" => field ??= ").Append(PathType)
              .Append(".FromEncoded(").Append(Literal(data)).Append(", ").Append(icon.Shape.ViewBoxArgument(PathType)).Append(mirrored ? ", true" : "").Append(");\n");
    }

    // The centre lines of the glyphs the controls animate (a check drawn on, a chevron turned), derived from the
    // official outlines: each is the outline of a polyline stroked with round caps and joins, so its arcs' centres are
    // the polyline's points and their radius half the stroke's width. The controls stroke these lines while a glyph
    // moves; tests/Fuju.Tests checks that the stroked line rasterises as the glyph does.
    var (check, checkHalf) = CentreLine.Of(byOfficial["ic_fluent_checkmark_12_regular"].Shape);
    var (down, downHalf) = CentreLine.Of(byOfficial["ic_fluent_chevron_down_12_regular"].Shape);
    var (up, _) = CentreLine.Of(byOfficial["ic_fluent_chevron_up_12_regular"].Shape);
    // ChevronUp is ChevronDown turned half a turn about a point: the midpoint of corresponding points.
    double pivotX = (down[0] + up[^2]) / 2, pivotY = (down[1] + up[^1]) / 2;
    for (int i = 0; i < down.Length; i += 2)
    {
        double tx = 2 * pivotX - down[i], ty = 2 * pivotY - down[i + 1];
        int j = down.Length - 2 - i;
        if (Math.Abs(tx - up[j]) > 1e-3 || Math.Abs(ty - up[j + 1]) > 1e-3)
            throw new InvalidOperationException("ChevronUp is not ChevronDown turned about a point");
    }

    glyphs.Append("\n    /// <summary>\n    /// The centre line of <see cref=\"Checkmark\"/> (x, y pairs, from its short end), which stroked ").Append(Number(2 * checkHalf))
          .Append(" unit wide with\n    /// round ends and joins is the check mark: the outline of <c>ic_fluent_checkmark_12_regular</c> is that stroke. Derived from it by\n")
          .Append("    /// tools/icons/fluent-icons.cs, for animating it (a check box's check mark being drawn).\n    /// </summary>\n")
          .Append("    public static ReadOnlySpan<float> CheckmarkLine => s_checkmarkLine;\n\n    private static readonly float[] s_checkmarkLine = [").Append(string.Join(", ", check.Select(v => Number(v) + "f"))).Append("]; // A field: a span of floats made from a literal is an array on every read.\n");
    glyphs.Append("\n    /// <summary>Half the width of the strokes of <see cref=\"CheckmarkLine\"/> and <see cref=\"ChevronDownLine\"/>, in glyph units.</summary>\n")
          .Append("    public const float LineHalfWidth = ").Append(Number(checkHalf)).Append("f;\n");
    if (Math.Abs(checkHalf - downHalf) > 1e-3)
        throw new InvalidOperationException("the check mark and the chevron have strokes of different widths");
    glyphs.Append("\n    /// <summary>\n    /// The centre line of <see cref=\"ChevronDown\"/> (x, y pairs, from the left), derived from\n")
          .Append("    /// <c>ic_fluent_chevron_down_12_regular</c> as <see cref=\"CheckmarkLine\"/> is, for animating it (an expander's chevron turning).\n    /// </summary>\n")
          .Append("    public static ReadOnlySpan<float> ChevronDownLine => s_chevronDownLine;\n\n    private static readonly float[] s_chevronDownLine = [").Append(string.Join(", ", down.Select(v => Number(v) + "f"))).Append("];\n");
    glyphs.Append("\n    /// <summary>The point <see cref=\"ChevronDown\"/> turns half a turn about to become <see cref=\"ChevronUp\"/>, in glyph units.</summary>\n")
          .Append("    public static Point ChevronTurnCentre => new(").Append(Number(pivotX)).Append("f, ").Append(Number(pivotY)).Append("f);\n");
    glyphs.Append("}\n");
    File.WriteAllText(Path.Combine("src", "Fuju", "Glyphs.cs"), glyphs.ToString());

    var styles = icons.GroupBy(i => i.Style).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}");
    var sizes = icons.GroupBy(i => i.Size).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}");
    Console.WriteLine($"{icons.Count} icons generated ({icons.Select(i => i.Group).Distinct().Count()} names; {string.Join(", ", styles)}; sizes {string.Join(", ", sizes)})");
    Console.WriteLine($"{icons.Count(i => i.Mirrored)} mirror in right-to-left layout, {icons.Count(i => i.Shape.IsColor)} are colour/multi-colour, {icons.Count(i => !i.Shape.IsColor && i.Shape.Layers.Count > 1)} monochrome have more than one layer");
    Console.WriteLine($"{excluded.Count} left out" + (excluded.Count > 0 ? $": {string.Join(", ", excluded.GroupBy(e => e.Reason).Select(g => $"{g.Key} {g.Count()}"))}" : ""));
    Console.WriteLine($"encoded geometry: {dataBytes:N0} bytes");
    return 0;
}

static string Number(double v) => Math.Round(v, 4).ToString(CultureInfo.InvariantCulture);

static string NpmPath(string official)
{
    int slash = official.IndexOf('/');
    return slash < 0 ? official["ic_fluent_".Length..] : official[..(slash + 1)] + official[(slash + 1 + "ic_fluent_".Length)..];
}

// The opt-in catalogue, FluentIconCatalog: names, lookup by name and enumeration. It carries its own copy of every icon's
// data rather than calling the FluentIcons properties, so an application that uses it keeps one data table (no holder
// class and no switch per icon), and one that does not use it keeps nothing of it: nothing else refers to the class.
//   FluentIconCatalog.g.cs       the class, the record table and the names
//   FluentIconCatalog.<b>.g.cs   the data of the icons whose name starts with <b>, one blob per bucket
// A record is 12 bytes: bucket, data offset (3, little-endian), data length (2), view box side (0 for a rectangle,
// looked up in a switch), flags (bit 0 = mirrored in right-to-left layout, bit 1 = encoded colour path), name offset (3), name length.
static void WriteCatalogue(string packageDir, List<Icon> icons)
{
    List<Icon> sorted = icons.OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
    var buckets = sorted.Select(i => i.Name[0]).Distinct().OrderBy(c => c).ToList();
    var blobs = buckets.ToDictionary(b => b, _ => new List<byte>());
    var names = new StringBuilder();
    var records = new List<byte>(sorted.Count * 12);
    var rectangles = new List<(int Index, Icon Icon)>();
    for (int index = 0; index < sorted.Count; index++)
    {
        Icon icon = sorted[index];
        if (icon.Name.Any(c => c > 127 || c == '\n')) throw new InvalidOperationException("Icon names must be ASCII: " + icon.Name);
        byte[] data = icon.Shape.IsColor ? Encoder.EncodeColor(icon.Shape, Precision) : Encoder.Encode(icon.Shape, Precision);
        List<byte> blob = blobs[icon.Name[0]];
        int offset = blob.Count;
        if (offset >= 1 << 24 || data.Length >= 1 << 16) throw new InvalidOperationException("The catalogue's record cannot hold " + icon.Name);
        blob.AddRange(data);
        int nameOffset = names.Length;
        if (nameOffset >= 1 << 24 || icon.Name.Length > 255) throw new InvalidOperationException("The catalogue's record cannot hold the name " + icon.Name);
        names.Append(icon.Name);
        bool square = icon.Shape.Width == icon.Shape.Height && icon.Shape.Width == Math.Floor(icon.Shape.Width) && icon.Shape.Width is > 0 and < 256;
        if (!square) rectangles.Add((index, icon));
        records.Add((byte)buckets.IndexOf(icon.Name[0]));
        records.Add((byte)offset); records.Add((byte)(offset >> 8)); records.Add((byte)(offset >> 16));
        records.Add((byte)data.Length); records.Add((byte)(data.Length >> 8));
        records.Add(square ? (byte)icon.Shape.Width : (byte)0);
        records.Add((byte)((icon.Mirrored ? 1 : 0) | (icon.Shape.IsColor ? 2 : 0)));
        records.Add((byte)nameOffset); records.Add((byte)(nameOffset >> 8)); records.Add((byte)(nameOffset >> 16));
        records.Add((byte)icon.Name.Length);
    }

    var sb = new StringBuilder();
    sb.Append(Header("the Fuju.Icons.Fluent package"));
    sb.Append("namespace Fuju;\n\npublic static partial class FluentIconCatalog\n{\n");
    sb.Append($"    /// <summary>The number of icons: {sorted.Count.ToString("N0", CultureInfo.InvariantCulture)} in Fluent UI System Icons {Version}.</summary>\n");
    sb.Append($"    public const int Count = {sorted.Count};\n\n");
    sb.Append("    private static global::System.ReadOnlySpan<byte> Records =>\n    [\n");
    for (int i = 0; i < records.Count; i += 12)
    {
        sb.Append("        ");
        for (int k = 0; k < 12; k++) sb.Append(records[i + k]).Append(k == 11 ? ",\n" : ", ");
    }

    sb.Append("    ];\n\n");
    sb.Append("    private static global::System.ReadOnlySpan<byte> Names => ").Append(Literal(Encoding.ASCII.GetBytes(names.ToString()))).Append(";\n\n");
    sb.Append("    private static global::System.ReadOnlySpan<byte> DataOf(int bucket) => bucket switch\n    {\n");
    for (int b = 0; b < buckets.Count; b++) sb.Append($"        {b} => Data{buckets[b]},\n");
    sb.Append("        _ => default,\n    };\n\n");
    sb.Append("    private static global::Fuju.Rect RectangleViewBoxOf(int index) => index switch\n    {\n");
    foreach ((int index, Icon icon) in rectangles)
        sb.Append($"        {index} => new global::Fuju.Rect(0, 0, {icon.Shape.Width.ToString(CultureInfo.InvariantCulture)}f, {icon.Shape.Height.ToString(CultureInfo.InvariantCulture)}f),\n");
    sb.Append("        _ => default,\n    };\n}\n");
    File.WriteAllText(Path.Combine(packageDir, "FluentIconCatalog.g.cs"), sb.ToString());

    foreach (char b in buckets)
    {
        var part = new StringBuilder();
        part.Append(Header("the Fuju.Icons.Fluent package"));
        part.Append("namespace Fuju;\n\npublic static partial class FluentIconCatalog\n{\n");
        part.Append($"    private static global::System.ReadOnlySpan<byte> Data{b} => ").Append(Literal(blobs[b].ToArray())).Append(";\n}\n");
        File.WriteAllText(Path.Combine(packageDir, $"FluentIconCatalog.{b}.g.cs"), part.ToString());
    }
}

static string Header(string what) =>
    $"// <auto-generated>\n// Generated by tools/icons/fluent-icons.cs for {what} from Fluent UI System Icons {Version}\n" +
    $"// (https://github.com/microsoft/fluentui-system-icons, commit {Commit}),\n" +
    "// Copyright (c) 2020 Microsoft Corporation, MIT License (see THIRD-PARTY-NOTICES). Do not edit: run the tool.\n// </auto-generated>\n\n";

static string Summary(Icon icon)
{
    string style = icon.Style;
    string qualifier = icon.Qualifier is { Length: > 0 } q ? $", {q.Replace('_', '-')} variant" : "";
    string mirrored = icon.Mirrored ? "; mirrored in a right-to-left layout" : "";
    return $"{Xml(icon.Group)}, {icon.Size} px, {style}{qualifier}: <c>{icon.Official}</c>{mirrored}.";
}

static string Xml(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

static string Literal(byte[] data)
{
    var sb = new StringBuilder(data.Length + 4);
    sb.Append('"');
    foreach (byte b in data)
    {
        if (b == '\\') sb.Append("\\\\");
        else sb.Append((char)b);
    }

    return sb.Append("\"u8").ToString();
}

// ---------------------------------------------------------------------------------------------------------------------
// Types

record Icon(string Name, string Official, string Group, int Size, string Style, string Qualifier, bool Mirrored,
    string? Description, string SourceFile, Shape Shape);

record Command(char Verb, double[] Coordinates);

record Layer(byte Alpha, List<Command> Commands);

record StopSpec(double Offset, byte R, byte G, byte B, byte A);

record PaintSpec(byte Kind, byte R, byte G, byte B, byte A, double Opacity, double P0, double P1, double P2, double P3, double P4, double P5, List<StopSpec>? Stops);

record DropShadowSpec(double Dx, double Dy, double Sigma, byte R, byte G, byte B, byte A);

record ColorLayer(bool EvenOdd, List<Command> Commands, List<PaintSpec> Paints, DropShadowSpec? Shadow);

record Shape(List<Layer> Layers, double Width, double Height, bool IsColor = false, List<ColorLayer>? ColorShapes = null)
{
    /// <summary>The view box argument of Path.FromEncoded: the size of a square box, or a rectangle (a few files of the set).</summary>
    public string ViewBoxArgument(string pathType) => Width == Height ? Number(Width)
        : $"new global::Fuju.Rect(0, 0, {Number(Width)}, {Number(Height)})";

    static string Number(double v) => v.ToString(CultureInfo.InvariantCulture);
}

/// <summary>The controls' glyphs: the name in <c>Glyphs</c>, the official icon, and what WinUI draws there.</summary>
record ControlGlyph(string Name, string Official, bool Mirrored, string Summary, string WinUI)
{
    public static readonly ControlGlyph[] All =
    [
        new("SortAscending", "ic_fluent_arrow_sort_up_lines_16_regular", false, "An arrow up beside lines growing longer, for a column sorted in ascending order.",
            "WinUI: TableView's SortIndicator (controls/dev/SortIndicator/SortIndicator.xaml), whose path is this icon's, at 16 px."),
        new("SortDescending", "ic_fluent_arrow_sort_down_lines_16_regular", false, "An arrow down beside lines growing shorter, for a column sorted in descending order.",
            "WinUI: TableView's SortIndicator flips the ascending path vertically (GlyphFlip.ScaleY -1), which is this icon, at 16 px."),
        new("ToastInfo", "ic_fluent_info_20_filled", false, "A filled circle with an \"i\" cut out, for an informational toast.",
            "Fluent UI's toast (react-toast ToastTitle): InfoFilled, the 20 px drawing, shown 16 px wide."),
        new("ToastSuccess", "ic_fluent_checkmark_circle_20_filled", false, "A filled circle with a check mark cut out, for a success toast.",
            "Fluent UI's toast (react-toast ToastTitle): CheckmarkCircleFilled, the 20 px drawing, shown 16 px wide."),
        new("ToastWarning", "ic_fluent_warning_20_filled", false, "A filled triangle with an exclamation mark cut out, for a warning toast.",
            "Fluent UI's toast (react-toast ToastTitle): WarningFilled, the 20 px drawing, shown 16 px wide."),
        new("ToastError", "ic_fluent_diamond_dismiss_20_filled", false, "A filled diamond with a cross cut out, for an error toast.",
            "Fluent UI's toast (react-toast ToastTitle): DiamondDismissFilled, the 20 px drawing, shown 16 px wide."),
        new("ValidationError", "ic_fluent_diamond_dismiss_12_filled", false, "A filled diamond with a cross cut out, beside a text box's error message.",
            "Fluent 2's Field (react-field useField.tsx): DiamondDismiss12Filled for validationState error, 12 px."),
        new("ValidationWarning", "ic_fluent_warning_12_filled", false, "A filled triangle with an exclamation mark cut out, beside a text box's warning message.",
            "Fluent 2's Field (react-field useField.tsx): Warning12Filled for validationState warning, 12 px."),
        new("ValidationSuccess", "ic_fluent_checkmark_circle_12_filled", false, "A filled circle with a check mark cut out, beside a text box's success message.",
            "Fluent 2's Field (react-field useField.tsx): CheckmarkCircle12Filled for validationState success, 12 px."),
        new("Checkmark", "ic_fluent_checkmark_12_regular", false, "A check mark, for a checked check box or a selected menu item.",
            "WinUI: CheckBox and ToggleMenuFlyoutItem, Segoe Fluent Icons U+E73E CheckMark at 12 px."),
        new("Dash", "ic_fluent_subtract_12_regular", false, "A short horizontal dash, for an indeterminate check box.",
            "WinUI: CheckBox indeterminate, U+E9AE DashKey at 12 px."),
        new("ChevronDown", "ic_fluent_chevron_down_12_regular", false, "A chevron pointing down, for a closed combo box or an expander that opens downwards.",
            "WinUI: ComboBox and Expander, U+E70D ChevronDown at 12 px."),
        new("ChevronUp", "ic_fluent_chevron_up_12_regular", false, "A chevron pointing up.",
            "WinUI: Expander, U+E70E ChevronUp at 12 px."),
        new("ChevronStart", "ic_fluent_chevron_left_12_regular", true, "A chevron pointing towards the start of the reading direction: left, or right in a right-to-left layout.",
            "WinUI: U+E76B ChevronLeft at 12 px."),
        new("ChevronEnd", "ic_fluent_chevron_right_12_regular", true, "A chevron pointing towards the end of the reading direction: right, or left in a right-to-left layout.",
            "WinUI: submenu chevrons, U+E76C ChevronRight / U+E974 ChevronRightMed at 12 px."),
        new("Close", "ic_fluent_dismiss_16_regular", false, "A diagonal cross, for closing or dismissing.",
            "WinUI: InfoBar close button, Symbol.Cancel (U+E711) in a 16 px box."),
        new("Clear", "ic_fluent_dismiss_12_regular", false, "A small diagonal cross, for a text box's clear button and a tab's close button.",
            "WinUI: TextBox and AutoSuggestBox delete button, U+E894 Clear at 12 px; TabView close button, U+E711 Cancel at 12 px."),
        new("Add", "ic_fluent_add_12_regular", false, "A plus sign, for adding.",
            "WinUI: TabView add button, U+E710 Add at 12 px."),
        new("More", "ic_fluent_more_horizontal_16_regular", false, "Three dots in a row, for a menu of more commands.",
            "WinUI: CommandBar, U+E712 More (the open set has no 12 px size)."),
        new("Search", "ic_fluent_search_16_regular", false, "A magnifying glass, for searching.",
            "WinUI: AutoSuggestBox query icon, Symbol.Find (U+E721)."),
        new("Dot", "ic_fluent_circle_12_filled", false, "A filled circle, for a selected radio menu item.",
            "WinUI: RadioMenuFlyoutItem, U+E915 RadioBullet at 12 px (a radio button's dot is an ellipse, not a glyph)."),
        new("CaretUp", "ic_fluent_caret_up_12_filled", false, "A solid triangle pointing up, for a scroll bar's line-up button.",
            "WinUI: ScrollBar, U+EDDB CaretUpSolid8 at 8 px (the open set's smallest caret is 12 px)."),
        new("CaretDown", "ic_fluent_caret_down_12_filled", false, "A solid triangle pointing down, for a scroll bar's line-down button.",
            "WinUI: ScrollBar, U+EDDC CaretDownSolid8 at 8 px."),
        new("CaretStart", "ic_fluent_caret_left_12_filled", true, "A solid triangle pointing towards the start of the reading direction, for a scroll bar's line-left button and a tab strip's scroll button.",
            "WinUI: ScrollBar and TabView scroll buttons, U+EDD9 CaretLeftSolid8 at 8 px, mirrored in right-to-left layout."),
        new("CaretEnd", "ic_fluent_caret_right_12_filled", true, "A solid triangle pointing towards the end of the reading direction, for a scroll bar's line-right button and a tab strip's scroll button.",
            "WinUI: ScrollBar and TabView scroll buttons, U+EDDA CaretRightSolid8 at 8 px, mirrored in right-to-left layout."),
        new("Reveal", "ic_fluent_eye_12_regular", false, "An eye, for a password box's reveal button.",
            "WinUI: PasswordBox reveal button, U+F78D RevealPasswordMedium at 12 px."),
        new("InfoBadge", "ic_fluent_info_16_filled", false, "A filled circle with an \"i\" cut out, for an informational message.",
            "WinUI: InfoBar, U+F13F StatusCircleInfo over U+F136 StatusCircleOuter at 16 px."),
        new("SuccessBadge", "ic_fluent_checkmark_circle_16_filled", false, "A filled circle with a check mark cut out, for a success message.",
            "WinUI: InfoBar, U+F13E StatusCircleCheckmark over U+F136 at 16 px."),
        new("WarningBadge", "ic_fluent_error_circle_16_filled", false, "A filled circle with an exclamation mark cut out, for a warning.",
            "WinUI: InfoBar, U+F13C StatusCircleExclamation over U+F136 at 16 px."),
        new("ErrorBadge", "ic_fluent_dismiss_circle_16_filled", false, "A filled circle with a cross cut out, for an error.",
            "WinUI: InfoBar, U+F13D StatusCircleErrorX over U+F136 at 16 px."),
        new("Back", "ic_fluent_arrow_left_16_regular", true, "An arrow pointing towards the start of the reading direction, for a back button.",
            ""),
        new("Navigation", "ic_fluent_navigation_16_regular", false, "Three horizontal bars, for toggling a navigation pane.",
            ""),
        new("Settings", "ic_fluent_settings_16_regular", false, "A gear, for a settings navigation item.",
            ""),
        new("WindowMinimize", "ic_fluent_subtract_16_regular", false, "A horizontal line, for a window's minimise button.",
            ""),
        new("WindowMaximize", "ic_fluent_maximize_16_regular", false, "A square outline, for a window's maximise button.",
            ""),
        new("WindowRestore", "ic_fluent_square_multiple_16_regular", false, "Two overlapping squares, for a window's restore button.",
            ""),
        new("Calendar", "ic_fluent_calendar_16_regular", true, "A calendar page, for a calendar date picker.",
            ""),
        new("Clock", "ic_fluent_clock_16_regular", false, "A clock face, for a time picker.",
            ""),
        new("Person", "ic_fluent_person_24_regular", false, "A silhouette of a person, for a person picture without a photo or initials.",
            ""),
    ];
}

/// <summary>The official names (importer/icon-name.js of the pinned release, with lodash's camelCase).</summary>
static class IconName
{
    public readonly record struct Id(string Base, string Size, string Style, string Qualifier, string? Direction);

    public static Id Parse(string file)
    {
        string[] parts = file.Split('/');
        string stem = parts[^1];
        var match = Regex.Match(stem, "^(.*)_(\\d+)_(filled|regular|light|color)(?:_([a-z][a-z0-9_]*))?$");
        if (!match.Success)
            throw new FormatException("Invalid icon name: " + file);
        string? locale = null, direction = null;
        foreach (string part in parts[..^1])
        {
            if (Regex.IsMatch(part, "^(LTR|RTL)$", RegexOptions.IgnoreCase)) direction = part.ToLowerInvariant();
            else if (Regex.IsMatch(part, "^[a-z]{2,3}(?:[-_][a-z0-9]+)*$")) locale = part.Replace('-', '_');
            else throw new FormatException("Unsupported icon directory: " + part);
        }

        string qualifier = match.Groups[4].Success ? match.Groups[4].Value : string.Join('_', new[] { locale, direction }.Where(s => s is not null));
        Match suffix = Regex.Match(qualifier, "(?:^|_)(ltr|rtl)$");
        string? dir = direction ?? (suffix.Success ? suffix.Groups[1].Value : null);
        return new Id(match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value, qualifier, dir);
    }

    public static string Export(string file)
    {
        Id id = Parse(file);
        string source = file.Split('/')[^1];
        string name = UpperFirst(CamelCase(id.Qualifier.Length > 0 ? $"{id.Base}_{id.Size}_{id.Style}" : source));
        return name + (id.Qualifier.Length > 0 ? "_" + CamelCase(id.Qualifier) : "");
    }

    // lodash's words() on lower-case ASCII with digits and separators: ordinals (1st, 2nd, 3rd, 4th...) stay one word,
    // other runs of letters and of digits are words of their own.
    static readonly Regex Words = new("\\d*(?:1st|2nd|3rd|(?![123])\\dth)(?=\\b|[A-Z_])|[a-z]+|\\d+");

    static string CamelCase(string s)
    {
        var sb = new StringBuilder();
        foreach (Match w in Words.Matches(s))
        {
            string word = w.Value.ToLowerInvariant();
            sb.Append(sb.Length == 0 ? word : UpperFirst(word));
        }

        return sb.ToString();
    }

    static string UpperFirst(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

/// <summary>Reads an official SVG into layers of path commands, or colour/gradient shapes, or says why it cannot be represented.</summary>
static class SvgShape
{
    // The colours the monochrome icons are drawn in: the foreground. Anything else is a second colour.
    static readonly HashSet<string> Foreground = new(StringComparer.OrdinalIgnoreCase) { "#212121", "#242424" };

    // 4/3 * (sqrt(2) - 1) for quarter-circle cubic Bezier approximation.
    const double Kappa = 0.5522847498307936;

    public static Shape? Read(string text, string style, out string? reason)
    {
        XElement svg = XElement.Parse(text);
        XNamespace ns = svg.Name.Namespace;
        string[] box = (svg.Attribute("viewBox")?.Value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (box.Length != 4 || box[0] != "0" || box[1] != "0")
        {
            reason = "view box not at the origin";
            return null;
        }

        double size = double.Parse(box[2], CultureInfo.InvariantCulture);
        double height = double.Parse(box[3], CultureInfo.InvariantCulture);
        if (style != "color" && TryReadMonochrome(svg, ns, size, height, out Shape? mono))
        {
            reason = null;
            return mono;
        }

        return ReadColor(svg, ns, size, height, out reason);
    }

    static bool TryReadMonochrome(XElement svg, XNamespace ns, double size, double height, out Shape? shape)
    {
        shape = null;
        var layers = new List<(double Alpha, List<Command> Commands, Bounds Box)>();
        bool ok = true;

        void Walk(XElement element, double alpha)
        {
            foreach (XElement child in element.Elements())
            {
                if (!ok) return;
                string tag = child.Name.LocalName;
                double opacity = alpha * Number(child, "opacity");
                switch (tag)
                {
                    case "defs":
                        continue;
                    case "g":
                        string? clip = child.Attribute("clip-path")?.Value;
                        if (clip is not null && !ClipIsWholeBox(svg, ns, clip, size, height)) { ok = false; return; }
                        if (child.Attribute("fill") is { } gf && gf.Value != "none") { ok = false; return; }
                        Walk(child, opacity);
                        continue;
                    case "path":
                    case "rect":
                        if (child.Attribute("stroke") is { } stroke && stroke.Value != "none") { ok = false; return; }
                        if (child.Attribute("transform") is not null || child.Attribute("clip-path") is not null || child.Attribute("mask") is not null) { ok = false; return; }
                        string fill = child.Attribute("fill")?.Value ?? "#000000";
                        if (fill == "none") continue;
                        if (!Foreground.Contains(fill)) { ok = false; return; }
                        if (child.Attribute("fill-rule")?.Value == "evenodd") { ok = false; return; }
                        opacity *= Number(child, "fill-opacity");
                        List<Command> commands;
                        if (tag == "path")
                        {
                            string d = child.Attribute("d")?.Value ?? "";
                            commands = PathData.Parse(d);
                        }
                        else
                        {
                            if (child.Attribute("rx") is not null || child.Attribute("ry") is not null) { ok = false; return; }
                            double x = Number(child, "x", 0), y = Number(child, "y", 0), w = Number(child, "width", 0), h = Number(child, "height", 0);
                            commands = [new('M', [x, y]), new('L', [x + w, y]), new('L', [x + w, y + h]), new('L', [x, y + h]), new('Z', [])];
                        }

                        if (commands.Count > 0)
                            layers.Add((opacity, commands, Bounds.Of(commands)));
                        continue;
                    default:
                        ok = false;
                        return;
                }
            }
        }

        try { Walk(svg, 1); }
        catch (FormatException) { return false; }

        if (!ok || layers.Count == 0)
            return false;

        // Paths of one colour are painted one over another, so where two overlap their windings must not cancel:
        // each SVG path is a layer of its own, except that consecutive paths whose boxes do not overlap the layer's
        // are joined (their union is then exactly the union of their fills).
        var merged = new List<Layer>();
        List<Command>? current = null;
        Bounds currentBox = default;
        byte currentAlpha = 0;
        foreach (var (alphaValue, commands, b) in layers)
        {
            byte a = (byte)Math.Clamp(Math.Round(alphaValue * 255), 0, 255);
            if (current is not null && a == currentAlpha && !currentBox.Overlaps(b))
            {
                current.AddRange(commands);
                currentBox = currentBox.Union(b);
                continue;
            }

            current = [.. commands];
            currentBox = b;
            currentAlpha = a;
            merged.Add(new Layer(a, current));
        }

        shape = new Shape(merged, size, height);
        return true;
    }

    static Shape? ReadColor(XElement svg, XNamespace ns, double size, double height, out string? reason)
    {
        reason = null;
        var paints = new Dictionary<string, PaintSpec>(StringComparer.Ordinal);
        var shadows = new Dictionary<string, DropShadowSpec>(StringComparer.Ordinal);
        string? failure = null;

        foreach (XElement defs in svg.Elements().Where(e => e.Name.LocalName == "defs"))
        {
            foreach (XElement def in defs.Elements())
            {
                string tag = def.Name.LocalName;
                string? id = def.Attribute("id")?.Value;
                if (id is null) continue;
                switch (tag)
                {
                    case "linearGradient":
                        if (!TryReadLinearGradient(def, out PaintSpec? lin, out failure))
                        {
                            reason = failure;
                            return null;
                        }
                        paints[id] = lin!;
                        break;
                    case "radialGradient":
                        if (!TryReadRadialGradient(def, out PaintSpec? rad, out failure))
                        {
                            reason = failure;
                            return null;
                        }
                        paints[id] = rad!;
                        break;
                    case "filter":
                        if (!TryReadDropShadowFilter(def, out DropShadowSpec? shadow, out failure))
                        {
                            reason = failure;
                            return null;
                        }
                        if (shadow is not null)
                            shadows[id] = shadow;
                        break;
                    case "clipPath":
                        break;
                    default:
                        reason = "defs element <" + tag + ">";
                        return null;
                }
            }
        }

        var collected = new List<ColorLayer>();
        string rootFill = svg.Attribute("fill")?.Value ?? "#000000";

        void Walk(XElement element, double alpha, string inheritedFill, DropShadowSpec? activeShadow)
        {
            foreach (XElement child in element.Elements())
            {
                if (failure is not null) return;
                string tag = child.Name.LocalName;
                double opacity = alpha * Number(child, "opacity");
                switch (tag)
                {
                    case "defs":
                        continue;
                    case "g":
                        string? clip = child.Attribute("clip-path")?.Value;
                        if (clip is not null && !ClipIsWholeBox(svg, ns, clip, size, height))
                        {
                            failure = "clip path smaller than the view box";
                            return;
                        }

                        DropShadowSpec? gShadow = activeShadow;
                        if (child.Attribute("filter")?.Value is { } filterRef)
                        {
                            if (ExtractUrlId(filterRef) is not { } fid || !shadows.TryGetValue(fid, out gShadow))
                            {
                                failure = "unsupported filter " + filterRef;
                                return;
                            }
                        }

                        if (child.Attribute("transform") is not null || child.Attribute("mask") is not null)
                        {
                            failure = "transform or mask on group";
                            return;
                        }

                        string gf = child.Attribute("fill")?.Value ?? inheritedFill;
                        Walk(child, opacity, gf, gShadow);
                        continue;
                    case "path":
                    case "rect":
                    case "circle":
                    case "ellipse":
                        if (child.Attribute("transform") is not null || child.Attribute("clip-path") is not null || child.Attribute("mask") is not null)
                        {
                            failure = "transform, clip or mask on a shape";
                            return;
                        }

                        bool evenOdd = child.Attribute("fill-rule")?.Value == "evenodd";
                        List<Command> commands = ReadGeometry(tag, child, ref evenOdd, out failure);
                        if (failure is not null)
                            return;

                        string fill = child.Attribute("fill")?.Value ?? inheritedFill;
                        if (fill != "none" && commands.Count > 0)
                        {
                            double fillAlpha = opacity * Number(child, "fill-opacity");
                            if (!TryResolvePaint(fill, fillAlpha, paints, out PaintSpec? spec, out failure))
                                return;
                            collected.Add(new ColorLayer(evenOdd, commands, [spec!], activeShadow));
                        }

                        string? stroke = child.Attribute("stroke")?.Value;
                        if (stroke is not null && stroke != "none" && commands.Count > 0)
                        {
                            double strokeWidth = Number(child, "stroke-width", 1);
                            double strokeAlpha = opacity * Number(child, "stroke-opacity");
                            if (!TryStrokeCircularLoop(commands, strokeWidth, out List<Command>? outline))
                            {
                                failure = "unsupported stroke on " + tag;
                                return;
                            }

                            if (!TryResolvePaint(stroke, strokeAlpha, paints, out PaintSpec? strokeSpec, out failure))
                                return;
                            collected.Add(new ColorLayer(true, outline!, [strokeSpec!], activeShadow));
                        }
                        continue;
                    default:
                        failure = "element <" + tag + ">";
                        return;
                }
            }
        }

        try { Walk(svg, 1, rootFill, null); }
        catch (FormatException e) { failure = "path data: " + e.Message; }

        if (failure is null && collected.Count == 0)
            failure = "nothing drawn";
        if (failure is not null)
        {
            reason = failure;
            return null;
        }

        // Collapse consecutive layers that share identical geometry and fill rule (and have no drop shadow) into stacked paints.
        var merged = new List<ColorLayer>(collected.Count);
        foreach (ColorLayer layer in collected)
        {
            if (merged.Count > 0 && layer.Shadow is null)
            {
                ColorLayer prev = merged[^1];
                if (prev.Shadow is null && prev.EvenOdd == layer.EvenOdd && SameCommands(prev.Commands, layer.Commands))
                {
                    prev.Paints.AddRange(layer.Paints);
                    continue;
                }
            }

            merged.Add(layer);
        }

        return new Shape([], size, height, IsColor: true, ColorShapes: merged);
    }

    static List<Command> ReadGeometry(string tag, XElement child, ref bool evenOdd, out string? failure)
    {
        failure = null;
        switch (tag)
        {
            case "path":
            {
                string d = child.Attribute("d")?.Value ?? "";
                return PathData.Parse(d);
            }

            case "rect":
            {
                double x = Number(child, "x", 0), y = Number(child, "y", 0), w = Number(child, "width", 0), h = Number(child, "height", 0);
                if (w <= 0 || h <= 0) return [];
                double? rxAttr = OptionalNumber(child, "rx");
                double? ryAttr = OptionalNumber(child, "ry");
                if (rxAttr is null && ryAttr is null)
                    return [new('M', [x, y]), new('L', [x + w, y]), new('L', [x + w, y + h]), new('L', [x, y + h]), new('Z', [])];
                double rx = Math.Clamp(rxAttr ?? ryAttr!.Value, 0, w / 2);
                double ry = Math.Clamp(ryAttr ?? rxAttr!.Value, 0, h / 2);
                if (rx <= 0 || ry <= 0)
                    return [new('M', [x, y]), new('L', [x + w, y]), new('L', [x + w, y + h]), new('L', [x, y + h]), new('Z', [])];
                double kx = rx * Kappa, ky = ry * Kappa;
                return
                [
                    new('M', [x + rx, y]),
                    new('L', [x + w - rx, y]),
                    new('C', [x + w - rx + kx, y, x + w, y + ry - ky, x + w, y + ry]),
                    new('L', [x + w, y + h - ry]),
                    new('C', [x + w, y + h - ry + ky, x + w - rx + kx, y + h, x + w - rx, y + h]),
                    new('L', [x + rx, y + h]),
                    new('C', [x + rx - kx, y + h, x, y + h - ry + ky, x, y + h - ry]),
                    new('L', [x, y + ry]),
                    new('C', [x, y + ry - ky, x + rx - kx, y, x + rx, y]),
                    new('Z', []),
                ];
            }

            case "circle":
            {
                double cx = Number(child, "cx", 0), cy = Number(child, "cy", 0), r = Number(child, "r", 0);
                return r > 0 ? EllipseCommands(cx, cy, r, r) : [];
            }

            case "ellipse":
            {
                double cx = Number(child, "cx", 0), cy = Number(child, "cy", 0), rx = Number(child, "rx", 0), ry = Number(child, "ry", 0);
                return rx > 0 && ry > 0 ? EllipseCommands(cx, cy, rx, ry) : [];
            }

            default:
                failure = "geometry <" + tag + ">";
                return [];
        }
    }

    static List<Command> EllipseCommands(double cx, double cy, double rx, double ry)
    {
        double kx = rx * Kappa, ky = ry * Kappa;
        return
        [
            new('M', [cx + rx, cy]),
            new('C', [cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry]),
            new('C', [cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy]),
            new('C', [cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry]),
            new('C', [cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy]),
            new('Z', []),
        ];
    }

    static bool TryStrokeCircularLoop(List<Command> commands, double strokeWidth, out List<Command>? outline)
    {
        outline = null;
        if (strokeWidth <= 0 || commands.Count < 4 || commands.Any(c => c.Verb is not ('M' or 'C' or 'Z')))
            return false;
        Bounds b = Bounds.Of(commands);
        double w = b.MaxX - b.MinX, h = b.MaxY - b.MinY;
        if (w <= 0 || Math.Abs(w - h) > 1e-2)
            return false;
        double cx = (b.MinX + b.MaxX) / 2, cy = (b.MinY + b.MaxY) / 2;
        double rOuter = w / 2 + strokeWidth / 2;
        double rInner = Math.Max(0, w / 2 - strokeWidth / 2);
        outline = EllipseCommands(cx, cy, rOuter, rOuter);
        if (rInner > 0)
            outline.AddRange(EllipseCommands(cx, cy, rInner, rInner));
        return true;
    }

    static bool TryReadLinearGradient(XElement e, out PaintSpec? spec, out string? failure)
    {
        spec = null;
        if ((e.Attribute("gradientUnits")?.Value ?? "objectBoundingBox") != "userSpaceOnUse")
        {
            failure = "unsupported gradientUnits on linearGradient";
            return false;
        }
        if ((e.Attribute("spreadMethod")?.Value ?? "pad") != "pad")
        {
            failure = "unsupported spreadMethod on linearGradient";
            return false;
        }
        double x1 = Number(e, "x1", 0), y1 = Number(e, "y1", 0), x2 = Number(e, "x2", 1), y2 = Number(e, "y2", 0);
        if (e.Attribute("gradientTransform")?.Value is { } gt)
        {
            if (!TryParseTransform(gt, out Matrix2D m, out failure))
                return false;
            (x1, y1) = m.Apply(x1, y1);
            (x2, y2) = m.Apply(x2, y2);
        }

        if (!TryReadStops(e, out List<StopSpec> stops, out failure))
            return false;
        spec = new PaintSpec(1, 0, 0, 0, 255, 1.0, x1, y1, x2, y2, 0, 0, stops);
        return true;
    }

    static bool TryReadRadialGradient(XElement e, out PaintSpec? spec, out string? failure)
    {
        spec = null;
        if ((e.Attribute("gradientUnits")?.Value ?? "objectBoundingBox") != "userSpaceOnUse")
        {
            failure = "unsupported gradientUnits on radialGradient";
            return false;
        }
        if ((e.Attribute("spreadMethod")?.Value ?? "pad") != "pad")
        {
            failure = "unsupported spreadMethod on radialGradient";
            return false;
        }
        double cx = Number(e, "cx", 0), cy = Number(e, "cy", 0), r = Number(e, "r", 0);
        Matrix2D m = Matrix2D.Identity;
        if (e.Attribute("gradientTransform")?.Value is { } gt && !TryParseTransform(gt, out m, out failure))
            return false;
        // Map unit circle (0,0,r=1) -> (cx + r*u, cy + r*v) and compose with gradientTransform.
        Matrix2D total = Matrix2D.Multiply(m, new Matrix2D(r, 0, 0, r, cx, cy));
        if (!TryReadStops(e, out List<StopSpec> stops, out failure))
            return false;
        spec = new PaintSpec(2, 0, 0, 0, 255, 1.0, total.A, total.B, total.C, total.D, total.E, total.F, stops);
        return true;
    }

    static bool TryReadStops(XElement e, out List<StopSpec> stops, out string? failure)
    {
        failure = null;
        stops = [];
        foreach (XElement child in e.Elements())
        {
            if (child.Name.LocalName != "stop")
            {
                failure = "unexpected child <" + child.Name.LocalName + "> in gradient";
                return false;
            }
            string offsetStr = child.Attribute("offset")?.Value ?? "0";
            double offset = offsetStr.EndsWith('%')
                ? double.Parse(offsetStr[..^1], CultureInfo.InvariantCulture) / 100.0
                : double.Parse(offsetStr, CultureInfo.InvariantCulture);
            offset = Math.Clamp(offset, 0, 1);
            string colorStr = child.Attribute("stop-color")?.Value ?? "#000000";
            if (!TryParseColor(colorStr, out byte r, out byte g, out byte b, out byte a))
            {
                failure = "unsupported stop-color " + colorStr;
                return false;
            }
            double stopOpacity = Number(child, "stop-opacity", 1);
            byte finalA = (byte)Math.Clamp(Math.Round(a * stopOpacity), 0, 255);
            stops.Add(new StopSpec(offset, r, g, b, finalA));
        }

        if (stops.Count == 0)
        {
            failure = "gradient has no stops";
            return false;
        }
        return true;
    }

    static bool TryReadDropShadowFilter(XElement e, out DropShadowSpec? shadow, out string? failure)
    {
        failure = null;
        shadow = null;
        double dx = 0, dy = 0, sigma = 0;
        double r = 0, g = 0, b = 0, a = 0;
        bool hasBlur = false, hasColor = false;
        foreach (XElement child in e.Elements())
        {
            string tag = child.Name.LocalName;
            switch (tag)
            {
                case "feFlood":
                case "feBlend":
                    continue;
                case "feOffset":
                    dx = Number(child, "dx", 0);
                    dy = Number(child, "dy", 0);
                    continue;
                case "feGaussianBlur":
                    sigma = Number(child, "stdDeviation", 0);
                    hasBlur = true;
                    continue;
                case "feColorMatrix":
                    if (child.Attribute("in")?.Value == "SourceAlpha")
                        continue; // hardAlpha preprocessing
                    double[] vals = [.. Regex.Matches(child.Attribute("values")?.Value ?? "", "[-+]?(?:\\d+\\.?\\d*|\\.\\d+)(?:[eE][-+]?\\d+)?")
                        .Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))];
                    if (vals.Length == 20)
                    {
                        r = vals[4]; g = vals[9]; b = vals[14]; a = vals[18];
                        hasColor = true;
                    }
                    continue;
                default:
                    failure = "unsupported filter primitive <" + tag + ">";
                    return false;
            }
        }

        if (!hasBlur || !hasColor)
        {
            failure = "incomplete drop-shadow filter";
            return false;
        }

        shadow = new DropShadowSpec(
            dx, dy, sigma,
            (byte)Math.Clamp(Math.Round(r * 255), 0, 255),
            (byte)Math.Clamp(Math.Round(g * 255), 0, 255),
            (byte)Math.Clamp(Math.Round(b * 255), 0, 255),
            (byte)Math.Clamp(Math.Round(a * 255), 0, 255));
        return true;
    }

    static bool TryResolvePaint(string fill, double opacity, Dictionary<string, PaintSpec> paints, out PaintSpec? spec, out string? failure)
    {
        failure = null;
        spec = null;
        if (ExtractUrlId(fill) is { } id)
        {
            if (!paints.TryGetValue(id, out PaintSpec? g))
            {
                failure = "missing gradient #" + id;
                return false;
            }
            spec = g with { Opacity = g.Opacity * Math.Clamp(opacity, 0, 1) };
            return true;
        }

        if (!TryParseColor(fill, out byte r, out byte gCol, out byte b, out byte a))
        {
            failure = "unsupported fill " + fill;
            return false;
        }
        byte finalA = (byte)Math.Clamp(Math.Round(a * opacity), 0, 255);
        spec = new PaintSpec(0, r, gCol, b, finalA, 1.0, 0, 0, 0, 0, 0, 0, null);
        return true;
    }

    static bool TryParseColor(string value, out byte r, out byte g, out byte b, out byte a)
    {
        value = value.Trim();
        r = g = b = 0; a = 255;
        if (value.Equals("white", StringComparison.OrdinalIgnoreCase)) { r = g = b = 255; return true; }
        if (value.Equals("black", StringComparison.OrdinalIgnoreCase)) { return true; }
        if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) { a = 0; return true; }
        if (value.StartsWith('#'))
        {
            string hex = value[1..];
            if (hex.Length == 3)
            {
                r = (byte)(Convert.ToByte(hex[0..1], 16) * 17);
                g = (byte)(Convert.ToByte(hex[1..2], 16) * 17);
                b = (byte)(Convert.ToByte(hex[2..3], 16) * 17);
                return true;
            }
            if (hex.Length == 6)
            {
                r = Convert.ToByte(hex[0..2], 16);
                g = Convert.ToByte(hex[2..4], 16);
                b = Convert.ToByte(hex[4..6], 16);
                return true;
            }
            if (hex.Length == 8)
            {
                r = Convert.ToByte(hex[0..2], 16);
                g = Convert.ToByte(hex[2..4], 16);
                b = Convert.ToByte(hex[4..6], 16);
                a = Convert.ToByte(hex[6..8], 16);
                return true;
            }
        }

        return false;
    }

    static bool TryParseTransform(string text, out Matrix2D matrix, out string? failure)
    {
        failure = null;
        matrix = Matrix2D.Identity;
        foreach (Match m in Regex.Matches(text, "([A-Za-z]+)\\s*\\(([^)]*)\\)"))
        {
            string op = m.Groups[1].Value;
            double[] args = [.. Regex.Matches(m.Groups[2].Value, "[-+]?(?:\\d+\\.?\\d*|\\.\\d+)(?:[eE][-+]?\\d+)?")
                .Select(n => double.Parse(n.Value, CultureInfo.InvariantCulture))];
            Matrix2D next;
            switch (op)
            {
                case "translate":
                    next = new Matrix2D(1, 0, 0, 1, args[0], args.Length > 1 ? args[1] : 0);
                    break;
                case "scale":
                    next = new Matrix2D(args[0], 0, 0, args.Length > 1 ? args[1] : args[0], 0, 0);
                    break;
                case "rotate":
                {
                    double rad = args[0] * Math.PI / 180.0;
                    double cos = Math.Cos(rad), sin = Math.Sin(rad);
                    next = new Matrix2D(cos, sin, -sin, cos, 0, 0);
                    if (args.Length >= 3)
                    {
                        next = Matrix2D.Multiply(
                            new Matrix2D(1, 0, 0, 1, args[1], args[2]),
                            Matrix2D.Multiply(next, new Matrix2D(1, 0, 0, 1, -args[1], -args[2])));
                    }
                    break;
                }
                case "matrix" when args.Length == 6:
                    next = new Matrix2D(args[0], args[1], args[2], args[3], args[4], args[5]);
                    break;
                default:
                    failure = "unsupported gradientTransform " + op;
                    return false;
            }

            matrix = Matrix2D.Multiply(matrix, next);
        }

        return true;
    }

    static bool SameCommands(List<Command> a, List<Command> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].Verb != b[i].Verb || a[i].Coordinates.Length != b[i].Coordinates.Length) return false;
            for (int j = 0; j < a[i].Coordinates.Length; j++)
                if (Math.Abs(a[i].Coordinates[j] - b[i].Coordinates[j]) > 1e-6) return false;
        }
        return true;
    }

    static string? ExtractUrlId(string reference)
    {
        var match = Regex.Match(reference.Trim(), "^url\\(#(.+)\\)$");
        return match.Success ? match.Groups[1].Value : null;
    }

    static double Number(XElement e, string name, double fallback = 1) =>
        e.Attribute(name) is { } a ? double.Parse(a.Value, CultureInfo.InvariantCulture) : fallback;

    static double? OptionalNumber(XElement e, string name) =>
        e.Attribute(name) is { } a ? double.Parse(a.Value, CultureInfo.InvariantCulture) : null;

    static bool ClipIsWholeBox(XElement svg, XNamespace ns, string reference, double width, double height)
    {
        if (ExtractUrlId(reference) is not { } id) return false;
        XElement? clip = svg.Descendants(ns + "clipPath").FirstOrDefault(c => (string?)c.Attribute("id") == id);
        var shapes = clip?.Elements().ToList();
        if (shapes is not { Count: 1 } || shapes[0].Name.LocalName != "rect" || shapes[0].Attribute("transform") is not null)
            return false;
        XElement r = shapes[0];
        return Number(r, "x", 0) <= 0 && Number(r, "y", 0) <= 0 && Number(r, "width", 0) >= width && Number(r, "height", 0) >= height;
    }

    readonly record struct Matrix2D(double A, double B, double C, double D, double E, double F)
    {
        public static Matrix2D Identity => new(1, 0, 0, 1, 0, 0);

        public static Matrix2D Multiply(Matrix2D m1, Matrix2D m2) => new(
            m1.A * m2.A + m1.C * m2.B,
            m1.B * m2.A + m1.D * m2.B,
            m1.A * m2.C + m1.C * m2.D,
            m1.B * m2.C + m1.D * m2.D,
            m1.A * m2.E + m1.C * m2.F + m1.E,
            m1.B * m2.E + m1.D * m2.F + m1.F);

        public (double X, double Y) Apply(double x, double y) => (A * x + C * y + E, B * x + D * y + F);
    }
}

readonly record struct Bounds(double MinX, double MinY, double MaxX, double MaxY)
{
    public static Bounds Of(List<Command> commands)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (Command c in commands)
            for (int i = 0; i + 1 < c.Coordinates.Length; i += 2)
            {
                minX = Math.Min(minX, c.Coordinates[i]); maxX = Math.Max(maxX, c.Coordinates[i]);
                minY = Math.Min(minY, c.Coordinates[i + 1]); maxY = Math.Max(maxY, c.Coordinates[i + 1]);
            }

        return new Bounds(minX, minY, maxX, maxY);
    }

    // Control points bound the curves, so boxes that do not overlap mean shapes that do not overlap.
    public bool Overlaps(Bounds o) => MinX < o.MaxX && o.MinX < MaxX && MinY < o.MaxY && o.MinY < MaxY;

    public Bounds Union(Bounds o) => new(Math.Min(MinX, o.MinX), Math.Min(MinY, o.MinY), Math.Max(MaxX, o.MaxX), Math.Max(MaxY, o.MaxY));
}

/// <summary>SVG path data to absolute moves, lines, quadratic and cubic curves and closes.</summary>
static class PathData
{
    static readonly Regex Token = new("[MmLlHhVvCcSsQqTtAaZz]|[-+]?(?:\\d+\\.?\\d*|\\.\\d+)(?:[eE][-+]?\\d+)?");

    public static List<Command> Parse(string d)
    {
        var tokens = Token.Matches(d).Select(m => m.Value).ToList();
        var result = new List<Command>();
        int i = 0;
        char cmd = ' ';
        double x = 0, y = 0, sx = 0, sy = 0, cx = 0, cy = 0; // current, contour start, last control point
        char previous = ' ';
        double Next() => i < tokens.Count && !char.IsLetter(tokens[i][0]) ? double.Parse(tokens[i++], CultureInfo.InvariantCulture)
            : throw new FormatException("missing number");
        while (i < tokens.Count)
        {
            if (char.IsLetter(tokens[i][0])) cmd = tokens[i++][0];
            else if (cmd == ' ') throw new FormatException("data does not start with a command");
            bool rel = char.IsLower(cmd);
            double ox = rel ? x : 0, oy = rel ? y : 0;
            switch (char.ToUpperInvariant(cmd))
            {
                case 'M':
                    x = ox + Next(); y = oy + Next(); sx = x; sy = y;
                    result.Add(new('M', [x, y]));
                    cmd = rel ? 'l' : 'L';
                    previous = 'M';
                    continue;
                case 'L': x = ox + Next(); y = oy + Next(); result.Add(new('L', [x, y])); break;
                case 'H': x = ox + Next(); result.Add(new('L', [x, y])); break;
                case 'V': y = oy + Next(); result.Add(new('L', [x, y])); break;
                case 'C':
                {
                    double x1 = ox + Next(), y1 = oy + Next(), x2 = ox + Next(), y2 = oy + Next();
                    x = ox + Next(); y = oy + Next();
                    result.Add(new('C', [x1, y1, x2, y2, x, y])); cx = x2; cy = y2;
                    previous = 'C';
                    continue;
                }
                case 'S':
                {
                    double x1 = previous == 'C' ? 2 * x - cx : x, y1 = previous == 'C' ? 2 * y - cy : y;
                    double x2 = ox + Next(), y2 = oy + Next();
                    x = ox + Next(); y = oy + Next();
                    result.Add(new('C', [x1, y1, x2, y2, x, y])); cx = x2; cy = y2;
                    previous = 'C';
                    continue;
                }
                case 'Q':
                {
                    double x1 = ox + Next(), y1 = oy + Next();
                    x = ox + Next(); y = oy + Next();
                    result.Add(new('Q', [x1, y1, x, y])); cx = x1; cy = y1;
                    previous = 'Q';
                    continue;
                }
                case 'T':
                {
                    double x1 = previous == 'Q' ? 2 * x - cx : x, y1 = previous == 'Q' ? 2 * y - cy : y;
                    x = ox + Next(); y = oy + Next();
                    result.Add(new('Q', [x1, y1, x, y])); cx = x1; cy = y1;
                    previous = 'Q';
                    continue;
                }
                case 'Z':
                    result.Add(new('Z', [])); x = sx; y = sy;
                    previous = 'Z';
                    // A command letter must follow; a number here would be an error.
                    if (i < tokens.Count && !char.IsLetter(tokens[i][0])) throw new FormatException("number after Z");
                    continue;
                case 'A':
                    throw new FormatException("arcs are not used by the set and not supported here");
                default:
                    throw new FormatException("unknown command " + cmd);
            }

            previous = 'L';
        }

        return result;
    }
}

/// <summary>
/// The encoding <c>Path.FromEncoded</c> reads (described there): unsigned integers in groups of five bits, low group first,
/// each written as a byte 63 + group (+ 32 when another group follows), so every byte is a printable ASCII character
/// and the data is a UTF-8 literal. Layer count; per layer its alpha and command count; every command (one byte each,
/// 0 move, 1 line, 2 quadratic, 3 cubic, 4 close); then every coordinate, x and y in turn, as the zigzag-coded
/// difference from the previous x or y, in units of 1/precision. The precision is the first number.
/// </summary>
static class Encoder
{
    public static byte[] Encode(Shape shape, int precision)
    {
        var bytes = new List<byte>();
        void Put(uint v)
        {
            do
            {
                uint group = v & 31;
                v >>= 5;
                if (v != 0) group |= 32;
                bytes.Add((byte)(63 + group));
            } while (v != 0);
        }

        Put((uint)precision);
        Put((uint)shape.Layers.Count);
        foreach (Layer layer in shape.Layers)
        {
            Put(layer.Alpha);
            Put((uint)layer.Commands.Count);
        }

        foreach (Layer layer in shape.Layers)
            foreach (Command c in layer.Commands)
                bytes.Add((byte)(63 + c.Verb switch { 'M' => 0, 'L' => 1, 'Q' => 2, 'C' => 3, _ => 4 }));
        long px = 0, py = 0;
        foreach (Layer layer in shape.Layers)
            foreach (Command c in layer.Commands)
                for (int i = 0; i < c.Coordinates.Length; i += 2)
                {
                    long qx = (long)Math.Round(c.Coordinates[i] * precision), qy = (long)Math.Round(c.Coordinates[i + 1] * precision);
                    Put(ZigZag(qx - px));
                    Put(ZigZag(qy - py));
                    px = qx;
                    py = qy;
                }

        return [.. bytes];
    }

    public static byte[] EncodeColor(Shape shape, int precision)
    {
        var bytes = new List<byte>();
        void Put(uint v)
        {
            do
            {
                uint group = v & 31;
                v >>= 5;
                if (v != 0) group |= 32;
                bytes.Add((byte)(63 + group));
            } while (v != 0);
        }

        void PutCoord(double v) => Put(ZigZag((long)Math.Round(v * precision)));

        List<ColorLayer> layers = shape.ColorShapes!;
        Put((uint)precision);
        Put((uint)layers.Count);
        foreach (ColorLayer layer in layers)
        {
            uint flags = (layer.EvenOdd ? 1u : 0u) | (layer.Shadow is not null ? 2u : 0u);
            Put(flags);
            Put((uint)layer.Commands.Count);
            Put((uint)layer.Paints.Count);
            if (layer.Shadow is { } sh)
            {
                PutCoord(sh.Dx);
                PutCoord(sh.Dy);
                Put((uint)Math.Max(0, Math.Round(sh.Sigma * precision)));
                Put(sh.R); Put(sh.G); Put(sh.B); Put(sh.A);
            }

            foreach (PaintSpec p in layer.Paints)
            {
                Put(p.Kind);
                switch (p.Kind)
                {
                    case 0:
                        Put(p.R); Put(p.G); Put(p.B); Put(p.A);
                        break;
                    case 1:
                        Put((uint)Math.Clamp(Math.Round(p.Opacity * 255), 0, 255));
                        PutCoord(p.P0); PutCoord(p.P1); PutCoord(p.P2); PutCoord(p.P3);
                        PutStops(p.Stops!);
                        break;
                    case 2:
                        Put((uint)Math.Clamp(Math.Round(p.Opacity * 255), 0, 255));
                        PutCoord(p.P0); PutCoord(p.P1); PutCoord(p.P2); PutCoord(p.P3); PutCoord(p.P4); PutCoord(p.P5);
                        PutStops(p.Stops!);
                        break;
                }
            }
        }

        foreach (ColorLayer layer in layers)
            foreach (Command c in layer.Commands)
                bytes.Add((byte)(63 + c.Verb switch { 'M' => 0, 'L' => 1, 'Q' => 2, 'C' => 3, _ => 4 }));

        long px = 0, py = 0;
        foreach (ColorLayer layer in layers)
            foreach (Command c in layer.Commands)
                for (int i = 0; i < c.Coordinates.Length; i += 2)
                {
                    long qx = (long)Math.Round(c.Coordinates[i] * precision), qy = (long)Math.Round(c.Coordinates[i + 1] * precision);
                    Put(ZigZag(qx - px));
                    Put(ZigZag(qy - py));
                    px = qx;
                    py = qy;
                }

        return [.. bytes];

        void PutStops(List<StopSpec> stops)
        {
            Put((uint)stops.Count);
            foreach (StopSpec st in stops)
            {
                Put((uint)Math.Clamp(Math.Round(st.Offset * 65535), 0, 65535));
                Put(st.R); Put(st.G); Put(st.B); Put(st.A);
            }
        }
    }

    static uint ZigZag(long v) => checked((uint)((v << 1) ^ (v >> 63)));
}

static class GlyphsPreamble
{
    public const string Text = """
namespace Fuju;

/// <summary>
/// The icons the built-in controls draw, as paths for <c>UI.Icon</c>: <c>Icon(Glyphs.Checkmark)</c>. Each is an icon of
/// Microsoft's Fluent UI System Icons, generated from the official release (see the remarks of each).
/// </summary>
/// <remarks>
/// <para>
/// Each is the icon of the open set that corresponds, by name and metaphor, to the Segoe Fluent Icons glyph WinUI's
/// control draws (Microsoft documents no glyph-by-glyph mapping between the two sets), at the size WinUI draws it,
/// on that size's own view box: the set draws each size separately, so a 12 px glyph is the 12 px drawing. The whole
/// set is in the Fuju.Icons.Fluent package (<c>FluentIcons</c>).
/// </para>
/// <para>
/// <see cref="ChevronStart"/>, <see cref="ChevronEnd"/>, <see cref="CaretStart"/> and <see cref="CaretEnd"/> point
/// towards the start and the end of the reading direction: they are the left and right icons with
/// <c>MirroredWhenRightToLeft</c> set, as WinUI's templates set it on those glyphs, so an icon mirrors them in a
/// right-to-left layout. The others keep their shape in both directions.
/// </para>
/// <para>Each path is decoded the first time it is read; an application's binary holds only the glyphs it reads.</para>
/// </remarks>
public static class Glyphs
{
""";
}

/// <summary>The centre line of an outline that is a polyline stroked with round caps and joins.</summary>
static class CentreLine
{
    /// <summary>
    /// The polyline's points (from the end further left) and half the stroke's width: the centres of the outline's
    /// circular arcs, the two caps (half a turn each) at the ends and the round joins between, in order.
    /// </summary>
    public static (double[] Points, double HalfWidth) Of(Shape shape)
    {
        if (shape.Layers.Count != 1)
            throw new InvalidOperationException("a centre line needs an outline of one layer");
        var arcs = new List<(double X, double Y, double R, double Turn)>();
        double x = 0, y = 0;
        foreach (Command c in shape.Layers[0].Commands)
        {
            double[] p = c.Coordinates;
            if (c.Verb == 'C')
            {
                // The centre: where the normals at both ends meet.
                double t0x = p[0] - x, t0y = p[1] - y, t1x = p[4] - p[2], t1y = p[5] - p[3];
                double det = t0x * t1y - t0y * t1x;
                if (Math.Abs(det) > 1e-9)
                {
                    var centre = Intersect(x, y, -t0y, t0x, p[4], p[5], -t1y, t1x);
                    double r0 = Math.Sqrt((x - centre.X) * (x - centre.X) + (y - centre.Y) * (y - centre.Y));
                    double r1 = Math.Sqrt((p[4] - centre.X) * (p[4] - centre.X) + (p[5] - centre.Y) * (p[5] - centre.Y));
                    double turn = Math.Abs(Math.Atan2(t0x * t1y - t0y * t1x, t0x * t1x + t0y * t1y));
                    if (Math.Abs(r0 - r1) < 1e-3)
                        arcs.Add((centre.X, centre.Y, r0, turn));
                }
            }

            if (c.Coordinates.Length >= 2)
            {
                x = p[^2];
                y = p[^1];
            }
        }

        // Join consecutive arcs about one centre (a cap is drawn as two quarter turns), the last with the first.
        var points = new List<(double X, double Y, double R, double Turn)>();
        foreach (var arc in arcs)
        {
            if (points.Count > 0 && Near(points[^1], arc))
                points[^1] = (points[^1].X, points[^1].Y, points[^1].R, points[^1].Turn + arc.Turn);
            else
                points.Add(arc);
        }

        if (points.Count > 1 && Near(points[0], points[^1]))
        {
            points[0] = (points[0].X, points[0].Y, points[0].R, points[0].Turn + points[^1].Turn);
            points.RemoveAt(points.Count - 1);
        }

        double radius = points[0].R;
        if (points.Any(p => Math.Abs(p.R - radius) > 1e-3))
            throw new InvalidOperationException("the outline's arcs have different radii");
        var caps = points.Where(p => Math.Abs(p.Turn - Math.PI) < 1e-2).OrderBy(p => p.X).ToList();
        var joins = points.Where(p => Math.Abs(p.Turn - Math.PI) >= 1e-2).ToList();
        if (caps.Count != 2 || joins.Count > 1)
            throw new InvalidOperationException($"expected two round caps and at most one round join, found {caps.Count} and {joins.Count}");
        var line = new List<double> { caps[0].X, caps[0].Y };
        foreach (var j in joins) { line.Add(j.X); line.Add(j.Y); }
        line.Add(caps[1].X);
        line.Add(caps[1].Y);
        return ([.. line.Select(v => Math.Round(v, 4))], Math.Round(radius, 4));

        static bool Near((double X, double Y, double R, double Turn) a, (double X, double Y, double R, double Turn) b) =>
            Math.Abs(a.X - b.X) < 1e-3 && Math.Abs(a.Y - b.Y) < 1e-3;
    }

    static (double X, double Y) Intersect(double ax, double ay, double adx, double ady, double bx, double by, double bdx, double bdy)
    {
        // a + s ad = b + t bd
        double det = adx * (-bdy) - ady * (-bdx);
        double s = ((bx - ax) * (-bdy) - (by - ay) * (-bdx)) / det;
        return (ax + s * adx, ay + s * ady);
    }
}
