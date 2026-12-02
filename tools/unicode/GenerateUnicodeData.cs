// Generates Fuju's Unicode property tables and the conformance test data from the Unicode Character Database.
//
//   dotnet run --file tools/unicode/GenerateUnicodeData.cs            (from the repository root)
//     --cache <dir>   where downloaded UCD files are kept (default artifacts/unicode/<version>)
//     --offline       fail instead of downloading a missing file
//
// Every input file is pinned by version and checked against tools/unicode/ucd-<version>.sha256 before it is
// used; a file whose hash differs is rejected, so the output can only change when the version or the manifest
// is changed on purpose. Outputs, all committed:
//   src/Fuju/Typography/Unicode/Generated/*.g.cs       lookup tables (three-stage tries as static RVA data)
//   tests/Fuju.Tests/Typography/Unicode/Data/*.br      the Consortium's conformance tests, Brotli-compressed
// Running the generator twice gives byte-identical files.
//
// Table layout: a code point cp is looked up as
//   block = Stage1[cp >> (Bits2 + Bits3)]
//   leaf  = Stage2[(block << Bits2) + ((cp >> Bits3) & Mask2)]
//   value = Stage3[(leaf << Bits3) + (cp & Mask3)]
// with identical blocks shared. The block sizes are chosen per table to minimise its bytes.

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

const string Version = "18.0.0";
const string BaseUrl = "https://www.unicode.org/Public/" + Version + "/ucd/";
const int CodeSpace = 0x110000;

string root = Directory.GetCurrentDirectory();
if (!File.Exists(Path.Combine(root, "Fuju.slnx")))
{
    Console.Error.WriteLine("Run from the repository root.");
    return 64;
}

string cache = Path.Combine(root, "artifacts", "unicode", Version);
bool offline = false;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--cache": cache = Path.GetFullPath(args[++i]); break;
        case "--offline": offline = true; break;
        default: Console.Error.WriteLine("unknown option " + args[i]); return 64;
    }
}

var manifest = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (string line in File.ReadAllLines(Path.Combine(root, "tools", "unicode", $"ucd-{Version}.sha256")))
{
    if (line.Length == 0) continue;
    string[] parts = line.Split("  ", 2);
    manifest[parts[1]] = parts[0];
}

using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.ParseAdd("Fuju-UnicodeGenerator/1.0");

string Fetch(string relative)
{
    if (!manifest.TryGetValue(relative, out string? expected))
        throw new InvalidOperationException($"{relative} is not listed in the manifest.");
    string path = Path.Combine(cache, relative);
    if (!File.Exists(path))
    {
        if (offline) throw new InvalidOperationException($"{relative} is not in the cache {cache}.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Console.WriteLine("download " + BaseUrl + relative);
        byte[] data = http.GetByteArrayAsync(BaseUrl + relative).GetAwaiter().GetResult();
        File.WriteAllBytes(path + ".part", data);
        File.Move(path + ".part", path, overwrite: true);
    }

    string actual = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    if (actual != expected)
        throw new InvalidOperationException($"{relative}: SHA-256 {actual}, expected {expected}. Delete the cached file or fix the manifest.");
    return path;
}

// ---------------------------------------------------------------------------------------------------------
// Parsing. Each property file has lines "XXXX[..YYYY] ; value [; value] # comment" and may give defaults for
// unlisted code points in "# @missing: XXXX..YYYY; value" lines, which apply in file order before the data.

static IEnumerable<(int First, int Last, string[] Fields)> Records(string path, bool missingOnly = false)
{
    foreach (string raw in File.ReadLines(path))
    {
        string line = raw;
        bool missing = line.StartsWith("# @missing:", StringComparison.Ordinal);
        if (missing) line = line["# @missing:".Length..];
        else if (missingOnly) continue;
        int hash = line.IndexOf('#');
        if (hash >= 0) line = line[..hash];
        if (line.Trim().Length == 0) continue;
        if (missingOnly != missing) continue;
        string[] fields = line.Split(';');
        for (int i = 0; i < fields.Length; i++) fields[i] = fields[i].Trim();
        string range = fields[0];
        int dots = range.IndexOf("..", StringComparison.Ordinal);
        int first = Convert.ToInt32(dots < 0 ? range : range[..dots], 16);
        int last = dots < 0 ? first : Convert.ToInt32(range[(dots + 2)..], 16);
        yield return (first, last, fields[1..]);
    }
}

static int[] Property(string path, Func<string[], int?> map, int fallback)
{
    var values = new int[CodeSpace];
    Array.Fill(values, fallback);
    foreach (bool missing in new[] { true, false })
    {
        foreach (var (first, last, fields) in Records(path, missing))
        {
            int? value = map(fields);
            if (value is null) continue;
            for (int cp = first; cp <= last; cp++) values[cp] = value.Value;
        }
    }

    return values;
}

static Func<string[], int?> ByName(string[] names, string what) => fields =>
{
    int index = Array.IndexOf(names, fields[0]);
    if (index < 0) throw new InvalidOperationException($"unknown {what} value {fields[0]}");
    return index;
};

// Short names in the order of the enums in src/Fuju/Typography/Unicode (BidiClass, LineBreakClass, ...).
string[] bidiNames = ["L", "R", "AL", "EN", "ES", "ET", "AN", "CS", "NSM", "BN", "B", "S", "WS", "ON", "LRE", "LRO", "RLE", "RLO", "PDF", "LRI", "RLI", "FSI", "PDI"];
string[] bidiLongNames = ["Left_To_Right", "Right_To_Left", "Arabic_Letter", "European_Number", "European_Separator", "European_Terminator", "Arabic_Number", "Common_Separator", "Nonspacing_Mark", "Boundary_Neutral", "Paragraph_Separator", "Segment_Separator", "White_Space", "Other_Neutral", "Left_To_Right_Embedding", "Left_To_Right_Override", "Right_To_Left_Embedding", "Right_To_Left_Override", "Pop_Directional_Format", "Left_To_Right_Isolate", "Right_To_Left_Isolate", "First_Strong_Isolate", "Pop_Directional_Isolate"];
string[] lineBreakNames = ["BK", "CR", "LF", "CM", "NL", "SG", "WJ", "ZW", "GL", "SP", "ZWJ", "B2", "BA", "BB", "HY", "HH", "CB", "CL", "CP", "EX", "IN", "NS", "OP", "QU", "IS", "NU", "PO", "PR", "SY", "AI", "AL", "CJ", "EB", "EM", "H2", "H3", "HL", "ID", "JL", "JV", "JT", "RI", "SA", "XX", "AK", "AP", "AS", "VF", "VI"];
string[] graphemeNames = ["Other", "CR", "LF", "Control", "Extend", "ZWJ", "Regional_Indicator", "Prepend", "SpacingMark", "L", "V", "T", "LV", "LVT"];
string[] incbNames = ["None", "Linker", "Consonant", "Extend"];
string[] eawNames = ["N", "A", "H", "W", "F", "Na"];
string[] emojiNames = ["Emoji", "Emoji_Presentation", "Emoji_Modifier", "Emoji_Modifier_Base", "Emoji_Component", "Extended_Pictographic"];

// General_Category, only to derive the flags the algorithms need.
string[] gcNames = ["Cn", "Lu", "Ll", "Lt", "Lm", "Lo", "Mn", "Mc", "Me", "Nd", "Nl", "No", "Pc", "Pd", "Ps", "Pe", "Pi", "Pf", "Po", "Sm", "Sc", "Sk", "So", "Zs", "Zl", "Zp", "Cc", "Cf", "Cs", "Co"];
int[] gc = Property(Fetch("extracted/DerivedGeneralCategory.txt"), ByName(gcNames, "General_Category"), 0);
bool IsMark(int cp) => gc[cp] is 6 or 7 or 8;

int[] bidi = Property(Fetch("extracted/DerivedBidiClass.txt"), fields =>
{
    int i = Array.IndexOf(bidiNames, fields[0]);
    if (i < 0) i = Array.IndexOf(bidiLongNames, fields[0]);
    if (i < 0) throw new InvalidOperationException("unknown Bidi_Class " + fields[0]);
    return i;
}, 0);
int[] lineBreak = Property(Fetch("LineBreak.txt"), ByName(lineBreakNames, "Line_Break"), Array.IndexOf(lineBreakNames, "XX"));
int[] grapheme = Property(Fetch("auxiliary/GraphemeBreakProperty.txt"), ByName(graphemeNames, "Grapheme_Cluster_Break"), 0);
int[] eaw = Property(Fetch("EastAsianWidth.txt"), ByName(eawNames, "East_Asian_Width"), 0);
int[] incb = Property(Fetch("DerivedCoreProperties.txt"), fields => fields[0] == "InCB" ? Array.IndexOf(incbNames, fields[1]) : null, 0);
var emoji = new int[CodeSpace];
foreach (var (first, last, fields) in Records(Fetch("emoji/emoji-data.txt")))
{
    int bit = Array.IndexOf(emojiNames, fields[0]);
    if (bit < 0) throw new InvalidOperationException("unknown emoji property " + fields[0]);
    for (int cp = first; cp <= last; cp++) emoji[cp] |= 1 << bit;
}

bool IsExtPict(int cp) => (emoji[cp] & (1 << 5)) != 0;

// Scripts: Unknown, Common and Inherited first, then the others in order of their long names.
var scriptLong = new Dictionary<string, string>(StringComparer.Ordinal);   // short -> long
var scriptShortOfName = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (string raw in File.ReadLines(Fetch("PropertyValueAliases.txt")))
{
    if (!raw.StartsWith("sc ", StringComparison.Ordinal)) continue;
    string[] f = raw.Split('#')[0].Split(';');
    string shortName = f[1].Trim(), longName = f[2].Trim();
    scriptLong[shortName] = longName;
    for (int i = 1; i < f.Length; i++) scriptShortOfName[f[i].Trim()] = shortName;
}

var scriptOrder = new List<string> { "Zzzz", "Zyyy", "Zinh" };
foreach (var pair in scriptLong.OrderBy(p => p.Value, StringComparer.Ordinal))
    if (!scriptOrder.Contains(pair.Key)) scriptOrder.Add(pair.Key);
if (scriptOrder.Count > 255) throw new InvalidOperationException("more than 255 scripts");
int ScriptIndex(string name) => scriptOrder.IndexOf(scriptShortOfName.TryGetValue(name, out string? s) ? s : throw new InvalidOperationException("unknown script " + name));

int[] script = Property(Fetch("Scripts.txt"), fields => ScriptIndex(fields[0]), 0);

// Script_Extensions sets, numbered from 1 in order of first appearance; 0 means {Script}.
var scxSets = new List<byte[]>();
var scx = new int[CodeSpace];
foreach (var (first, last, fields) in Records(Fetch("ScriptExtensions.txt")))
{
    byte[] set = fields[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => (byte)ScriptIndex(n)).ToArray();
    int index = scxSets.FindIndex(s => s.AsSpan().SequenceEqual(set));
    if (index < 0) { scxSets.Add(set); index = scxSets.Count - 1; }
    for (int cp = first; cp <= last; cp++) scx[cp] = index + 1;
}

if (scxSets.Count > 127) throw new InvalidOperationException("more than 127 Script_Extensions sets; widen the script table");

// Bidi brackets (all in the BMP as of 18.0; checked) and mirroring (18.0 added supplementary-plane pairs).
var brackets = new SortedDictionary<int, (int Pair, bool Open)>();
foreach (var (first, _, fields) in Records(Fetch("BidiBrackets.txt")))
    brackets[first] = (Convert.ToInt32(fields[0], 16), fields[1] == "o");
var mirrors = new SortedDictionary<int, int>();
foreach (var (first, _, fields) in Records(Fetch("BidiMirroring.txt")))
    mirrors[first] = Convert.ToInt32(fields[0], 16);
if (brackets.Keys.Any(k => k > 0xFFFF) || brackets.Values.Any(v => v.Pair > 0xFFFF))
    throw new InvalidOperationException("bracket data outside the BMP; widen the arrays");

// ---------------------------------------------------------------------------------------------------------
// Packed per-code-point values.

const int LbComplexMark = 49, LbQuotationInitial = 50, LbQuotationFinal = 51;
int lbSA = Array.IndexOf(lineBreakNames, "SA"), lbQU = Array.IndexOf(lineBreakNames, "QU");
var bidiPacked = new int[CodeSpace];
var lbPacked = new int[CodeSpace];
var gcbPacked = new int[CodeSpace];
var scriptExtraPacked = new int[CodeSpace];
for (int cp = 0; cp < CodeSpace; cp++)
{
    bidiPacked[cp] = bidi[cp] | (brackets.ContainsKey(cp) ? 1 << 5 : 0) | (mirrors.ContainsKey(cp) ? 1 << 6 : 0);

    int lb = lineBreak[cp];
    if (lb == lbSA && (gc[cp] is 6 or 7)) lb = LbComplexMark;
    else if (lb == lbQU && gc[cp] == 16) lb = LbQuotationInitial;
    else if (lb == lbQU && gc[cp] == 17) lb = LbQuotationFinal;
    bool eastAsian = eaw[cp] is 2 or 3 or 4;   // H, W, F
    lbPacked[cp] = lb | (eastAsian ? 1 << 6 : 0) | (IsExtPict(cp) && gc[cp] == 0 ? 1 << 7 : 0);

    gcbPacked[cp] = grapheme[cp] | (IsExtPict(cp) ? 1 << 4 : 0) | (incb[cp] << 5);
    scriptExtraPacked[cp] = scx[cp] | (IsMark(cp) ? 1 << 7 : 0);
}

// ---------------------------------------------------------------------------------------------------------
// Output.

string outDir = Path.Combine(root, "src", "Fuju", "Typography", "Unicode", "Generated");
Directory.CreateDirectory(outDir);
var summary = new StringBuilder();

string Header(string sources, string usings = "") =>
    "// <auto-generated>\n" +
    $"// Generated by tools/unicode/GenerateUnicodeData.cs from the Unicode Character Database {Version}\n" +
    $"// ({sources}). Do not edit; change the generator and run it again.\n" +
    "// </auto-generated>\n\n" + usings +
    "namespace Fuju.Typography.Unicode;\n\n";

// Every array is emitted as ReadOnlySpan<byte>, multi-byte values little-endian, and read through PackedData:
// a ReadOnlySpan<ushort> or <uint> property compiles to RuntimeHelpers.CreateSpan, which the unoptimised JIT
// (Debug builds, Hot Reload) does not expand and which then allocates on every access.

void WriteTrie(string className, string summaryText, string sources, int[] values, int defaultValue)
{
    var trie = Trie.Build(values, 1);
    var sb = new StringBuilder(Header(sources, "using System.Runtime.CompilerServices;\nusing System.Runtime.InteropServices;\n\n"));
    sb.Append($"/// <summary>{summaryText}</summary>\n");
    sb.Append($"/// <remarks>Three-stage trie, {trie.TotalBytes:N0} bytes: stage 1 {trie.Stage1.Count} x {trie.Width1}, stage 2 {trie.Stage2.Count} x {trie.Width2}, stage 3 {trie.Stage3.Count} x 1.</remarks>\n");
    sb.Append($"internal static class {className}\n{{\n");
    sb.Append($"    private const int Bits2 = {trie.Bits2};\n    private const int Bits3 = {trie.Bits3};\n\n");
    sb.Append($"    /// <summary>The packed value for a code point; {defaultValue} outside the code space.</summary>\n");
    sb.Append("    [MethodImpl(MethodImplOptions.AggressiveInlining)]\n");
    sb.Append("    internal static byte Get(uint codePoint)\n    {\n");
    sb.Append($"        if (codePoint > 0x10FFFF)\n        {{\n            return {defaultValue};\n        }}\n\n");
    string Read(string array, int width, string index) => width == 1
        ? $"Unsafe.Add(ref MemoryMarshal.GetReference({array}), (nint)({index}))"
        : $"PackedData.Read16({array}, (nint)({index}))";
    sb.Append($"        nuint block = {Read("Stage1", trie.Width1, "codePoint >> (Bits2 + Bits3)")};\n");
    sb.Append($"        nuint leaf = {Read("Stage2", trie.Width2, "(block << Bits2) + ((codePoint >> Bits3) & ((1u << Bits2) - 1))")};\n");
    sb.Append($"        return {Read("Stage3", 1, "(leaf << Bits3) + (codePoint & ((1u << Bits3) - 1))")};\n    }}\n\n");
    AppendArray(sb, "private", "Stage1", trie.Width1, Longs(trie.Stage1));
    AppendArray(sb, "private", "Stage2", trie.Width2, Longs(trie.Stage2));
    AppendArray(sb, "private", "Stage3", 1, Longs(trie.Stage3));
    sb.Length -= 1;   // the blank line after the last array
    sb.Append("}\n");
    File.WriteAllText(Path.Combine(outDir, className + ".g.cs"), sb.ToString());
    summary.AppendLine($"{className,-22} {trie.TotalBytes,7:N0} bytes (bits {trie.Bits2}/{trie.Bits3})");

    for (int cp = 0; cp < CodeSpace; cp++)
        if (trie.Lookup(cp) != values[cp]) throw new InvalidOperationException($"{className}: trie mismatch at {cp:X4}");
}

static void AppendArray(StringBuilder sb, string visibility, string name, int width, IReadOnlyList<long> data)
{
    var bytes = new List<int>();
    foreach (long value in data)
    {
        if (value < 0 || (value >> (8 * width)) != 0) throw new InvalidOperationException($"{name}: {value} does not fit {width} bytes");
        for (int b = 0; b < width; b++) bytes.Add((int)((value >> (8 * b)) & 0xFF));
    }

    if (width > 1) sb.Append($"    // {data.Count} values of {width} bytes, little-endian.\n");
    sb.Append($"    {visibility} static ReadOnlySpan<byte> {name} =>\n    [\n");
    for (int i = 0; i < bytes.Count; i += 24)
    {
        sb.Append("        ");
        for (int j = i; j < Math.Min(i + 24, bytes.Count); j++)
        {
            sb.Append(bytes[j]);
            sb.Append(j + 1 < bytes.Count ? (j + 1 < Math.Min(i + 24, bytes.Count) ? ", " : ",") : "");
        }

        sb.Append('\n');
    }

    sb.Append("    ];\n\n");
}

static List<long> Longs(IEnumerable<int> values) => values.Select(v => (long)v).ToList();

WriteTrie("BidiClassTable", "Bidi_Class (bits 0-4, as <see cref=\"BidiClass\"/>), has a paired bracket (bit 5), has a mirroring glyph (bit 6).",
    "extracted/DerivedBidiClass.txt, BidiBrackets.txt, BidiMirroring.txt", bidiPacked, 0);
WriteTrie("LineBreakTable", "Line_Break (bits 0-5, as <see cref=\"LineBreakClass\"/> or one of the split values in <see cref=\"LineBreakTableValues\"/>), East_Asian_Width F, W or H (bit 6), unassigned Extended_Pictographic (bit 7).",
    "LineBreak.txt, EastAsianWidth.txt, emoji/emoji-data.txt, extracted/DerivedGeneralCategory.txt", lbPacked, Array.IndexOf(lineBreakNames, "XX"));
WriteTrie("GraphemeTable", "Grapheme_Cluster_Break (bits 0-3, as <see cref=\"GraphemeClusterBreak\"/>), Extended_Pictographic (bit 4), Indic_Conjunct_Break (bits 5-6, as <see cref=\"IndicConjunctBreak\"/>).",
    "auxiliary/GraphemeBreakProperty.txt, emoji/emoji-data.txt, DerivedCoreProperties.txt", gcbPacked, 0);
WriteTrie("ScriptTable", "Script, as <see cref=\"UnicodeScript\"/>.", "Scripts.txt, PropertyValueAliases.txt", script, 0);
WriteTrie("ScriptExtensionTable", "Script_Extensions set (bits 0-6, numbered from 1 in <see cref=\"ScriptTables\"/>; 0 means the set of the Script value alone), General_Category Mn, Mc or Me (bit 7).",
    "ScriptExtensions.txt, extracted/DerivedGeneralCategory.txt", scriptExtraPacked, 0);
WriteTrie("EastAsianWidthTable", "East_Asian_Width, as <see cref=\"EastAsianWidth\"/>.", "EastAsianWidth.txt", eaw, 0);
WriteTrie("EmojiTable", "Emoji (bit 0), Emoji_Presentation (1), Emoji_Modifier (2), Emoji_Modifier_Base (3), Emoji_Component (4), Extended_Pictographic (5).",
    "emoji/emoji-data.txt", emoji, 0);

// Brackets and mirroring: sorted arrays, searched only for code points whose Bidi_Class entry flags them.
{
    var sb = new StringBuilder(Header("BidiBrackets.txt, BidiMirroring.txt"));
    sb.Append("/// <summary>Bidi_Paired_Bracket, Bidi_Paired_Bracket_Type and Bidi_Mirroring_Glyph as sorted arrays.</summary>\n");
    int bytes = brackets.Count * 6 + mirrors.Count * 8;
    sb.Append($"/// <remarks>{bytes:N0} bytes. Brackets: {brackets.Count}; mirroring pairs: {mirrors.Count}.</remarks>\n");
    sb.Append("internal static class BidiPairTables\n{\n");
    sb.Append("    /// <summary>Code points with a paired bracket, ascending (16-bit values).</summary>\n");
    AppendArray(sb, "internal", "Brackets", 2, Longs(brackets.Keys));
    sb.Append("    /// <summary>The paired bracket of each entry of <see cref=\"Brackets\"/>, plus 0x10000 if it is an opening bracket (32-bit values).</summary>\n");
    AppendArray(sb, "internal", "BracketPairs", 4, Longs(brackets.Values.Select(v => v.Pair | (v.Open ? 0x10000 : 0))));
    sb.Append("    /// <summary>Code points with a Bidi_Mirroring_Glyph, ascending (32-bit values).</summary>\n");
    AppendArray(sb, "internal", "Mirrored", 4, Longs(mirrors.Keys));
    sb.Append("    /// <summary>The Bidi_Mirroring_Glyph of each entry of <see cref=\"Mirrored\"/> (32-bit values).</summary>\n");
    AppendArray(sb, "internal", "MirrorGlyphs", 4, Longs(mirrors.Values));
    sb.Length -= 1;
    sb.Append("}\n");
    File.WriteAllText(Path.Combine(outDir, "BidiPairTables.g.cs"), sb.ToString());
    summary.AppendLine($"{"BidiPairTables",-22} {bytes,7:N0} bytes");
}

// The Script enumeration, ISO 15924 codes and Script_Extensions sets.
{
    var sb = new StringBuilder(Header("Scripts.txt, ScriptExtensions.txt, PropertyValueAliases.txt"));
    sb.Append("/// <summary>A value of the Unicode Script property (UAX #24).</summary>\n");
    sb.Append("/// <remarks>\n/// The numeric values follow the long names alphabetically after <see cref=\"Unknown\"/>, <see cref=\"Common\"/> and\n");
    sb.Append($"/// <see cref=\"Inherited\"/>, as of Unicode {Version}; they are not stable across Unicode versions. Use\n");
    sb.Append("/// <see cref=\"UnicodeProperties.GetIso15924Code\"/> for an identifier that is.\n/// </remarks>\n");
    sb.Append("public enum UnicodeScript : byte\n{\n");
    for (int i = 0; i < scriptOrder.Count; i++)
    {
        string shortName = scriptOrder[i];
        string longName = scriptLong[shortName];
        string member = longName.Replace("_", "", StringComparison.Ordinal);
        sb.Append($"    /// <summary>{longName.Replace('_', ' ')} ({shortName}).</summary>\n");
        sb.Append($"    {member} = {i},\n");
        if (i + 1 < scriptOrder.Count) sb.Append('\n');
    }

    sb.Append("}\n\n");
    sb.Append("/// <summary>Per-script data: ISO 15924 codes and the Script_Extensions sets.</summary>\n");
    int scxBytes = scxSets.Sum(s => s.Length) + (scxSets.Count + 1) * 2 + scriptOrder.Count;
    sb.Append($"/// <remarks>{scriptOrder.Count * 4 + scxBytes:N0} bytes. Script_Extensions sets: {scxSets.Count}.</remarks>\n");
    sb.Append("internal static class ScriptTables\n{\n");
    sb.Append($"    /// <summary>The number of <see cref=\"UnicodeScript\"/> values.</summary>\n    internal const int ScriptCount = {scriptOrder.Count};\n\n");
    sb.Append($"    /// <summary>The largest number of scripts in one Script_Extensions set.</summary>\n    internal const int MaxExtensionCount = {scxSets.Max(x => x.Length)};\n\n");
    sb.Append("    /// <summary>The ISO 15924 code of each script as four ASCII bytes, first letter in the high byte (32-bit values).</summary>\n");
    AppendArray(sb, "internal", "Iso15924", 4, scriptOrder.Select(s => (long)(((uint)s[0] << 24) | ((uint)s[1] << 16) | ((uint)s[2] << 8) | s[3])).ToList());
    var offsets = new List<int> { 0 };
    var flat = new List<int>();
    foreach (byte[] set in scxSets) { flat.AddRange(set.Select(b => (int)b)); offsets.Add(flat.Count); }
    sb.Append("    /// <summary>Where set <c>n</c> (numbered from 1) starts in <see cref=\"ExtensionScripts\"/>: entry <c>n - 1</c>; it ends at entry <c>n</c> (16-bit values).</summary>\n");
    AppendArray(sb, "internal", "ExtensionOffsets", 2, Longs(offsets));
    sb.Append("    /// <summary>Every script value in order, so that a single script can be returned as a span.</summary>\n");
    AppendArray(sb, "internal", "Identity", 1, Enumerable.Range(0, scriptOrder.Count).Select(i => (long)i).ToList());
    sb.Append("    /// <summary>The scripts of each Script_Extensions set, in the order the data file lists them.</summary>\n");
    AppendArray(sb, "internal", "ExtensionScripts", 1, Longs(flat));
    sb.Length -= 1;
    sb.Append("}\n");
    File.WriteAllText(Path.Combine(outDir, "ScriptTables.g.cs"), sb.ToString());
    summary.AppendLine($"{"ScriptTables",-22} {scriptOrder.Count * 4 + scxBytes,7:N0} bytes ({scriptOrder.Count} scripts, {scxSets.Count} extension sets)");
}

// Conformance test data for the test project, compressed with Brotli (the base library can read it back).
string testData = Path.Combine(root, "tests", "Fuju.Tests", "Typography", "Unicode", "Data");
Directory.CreateDirectory(testData);
foreach (string relative in new[] { "BidiTest.txt", "BidiCharacterTest.txt", "auxiliary/LineBreakTest.txt", "auxiliary/GraphemeBreakTest.txt" })
{
    byte[] input = File.ReadAllBytes(Fetch(relative));
    byte[] output = new byte[BrotliEncoder.GetMaxCompressedLength(input.Length)];
    if (!BrotliEncoder.TryCompress(input, output, out int written, quality: 11, window: 24))
        throw new InvalidOperationException("Brotli compression failed");
    string target = Path.Combine(testData, Path.GetFileName(relative) + ".br");
    File.WriteAllBytes(target, output.AsSpan(0, written).ToArray());
    summary.AppendLine($"test data {Path.GetFileName(relative),-24} {input.Length,9:N0} -> {written,9:N0} bytes");
}

Console.Write(summary.ToString());
return 0;

/// <summary>A three-stage trie with shared blocks, sized by exhaustive search over the block sizes.</summary>
sealed class Trie
{
    public required int Bits2, Bits3, Width1, Width2;
    public required List<int> Stage1, Stage2, Stage3;

    public int TotalBytes => Stage1.Count * Width1 + Stage2.Count * Width2 + Stage3.Count * ValueBytes;
    public required int ValueBytes;

    public int Lookup(int cp)
    {
        int block = Stage1[cp >> (Bits2 + Bits3)];
        int leaf = Stage2[(block << Bits2) + ((cp >> Bits3) & ((1 << Bits2) - 1))];
        return Stage3[(leaf << Bits3) + (cp & ((1 << Bits3) - 1))];
    }

    public static Trie Build(int[] values, int valueBytes)
    {
        Trie? best = null;
        for (int bits3 = 2; bits3 <= 9; bits3++)
        {
            for (int bits2 = 2; bits2 <= 9; bits2++)
            {
                Trie t = BuildWith(values, valueBytes, bits2, bits3);
                if (best is null || t.TotalBytes < best.TotalBytes) best = t;
            }
        }

        return best!;
    }

    static Trie BuildWith(int[] values, int valueBytes, int bits2, int bits3)
    {
        int size3 = 1 << bits3, size2 = 1 << bits2;
        var stage3 = new List<int>();
        var leaves = new Dictionary<string, int>(StringComparer.Ordinal);
        var leafIndex = new int[values.Length >> bits3];
        for (int b = 0; b < leafIndex.Length; b++)
        {
            string key = string.Join(',', values.AsSpan(b * size3, size3).ToArray());
            if (!leaves.TryGetValue(key, out int index))
            {
                index = leaves.Count;
                leaves[key] = index;
                stage3.AddRange(values.AsSpan(b * size3, size3).ToArray());
            }

            leafIndex[b] = index;
        }

        var stage2 = new List<int>();
        var blocks = new Dictionary<string, int>(StringComparer.Ordinal);
        var stage1 = new List<int>();
        for (int b = 0; b < leafIndex.Length; b += size2)
        {
            int[] block = leafIndex.AsSpan(b, Math.Min(size2, leafIndex.Length - b)).ToArray();
            if (block.Length < size2) Array.Resize(ref block, size2);
            string key = string.Join(',', block);
            if (!blocks.TryGetValue(key, out int index))
            {
                index = blocks.Count;
                blocks[key] = index;
                stage2.AddRange(block);
            }

            stage1.Add(index);
        }

        if (valueBytes == 1 && stage3.Any(v => v > 255)) throw new InvalidOperationException("value does not fit a byte");
        int width2 = leaves.Count <= 256 ? 1 : 2;
        int width1 = blocks.Count <= 256 ? 1 : 2;
        if (leaves.Count > 65536 || blocks.Count > 65536) throw new InvalidOperationException("trie too large");
        return new Trie { Bits2 = bits2, Bits3 = bits3, Width1 = width1, Width2 = width2, Stage1 = stage1, Stage2 = stage2, Stage3 = stage3, ValueBytes = valueBytes };
    }
}
