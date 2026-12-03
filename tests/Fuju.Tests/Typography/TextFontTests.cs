using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Tests.TestFonts;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// The text properties added for applications: fonts of their own (<see cref="FontFamily.FromBytes"/>), a node-level
/// slant (<c>.Italic()</c>) and the language of text (<c>.Language(...)</c>, <see cref="Window.Language"/>).
/// </summary>
[TestClass]
public sealed class TextFontTests
{
    private static int s_unique;

    private static void Record(TestPlatform platform) => ((TestTextSystem)platform.TextSystem).Runs = [];

    private static string NewFamily() => "Core Test Face " + Interlocked.Increment(ref s_unique).ToString(System.Globalization.CultureInfo.InvariantCulture);

    // ---- Reading font files ----

    [TestMethod]
    public void AFontFilesFacesAreReadFromItsOwnTables()
    {
        FontFaceInfo[] faces = FontFaceInfo.Read(TestFontBuilder.Face("Brand Sans", 700, italic: true));
        Assert.HasCount(1, faces);
        Assert.AreEqual(new FontFaceInfo(0, "Brand Sans", "Brand Sans", 700, true, false), faces[0]);

        FontFaceInfo[] collection = FontFaceInfo.Read(TestFontBuilder.Collection(new("One", 400, false, 500), new("Two", 300, false, 500)));
        Assert.HasCount(2, collection);
        Assert.AreEqual("One", collection[0].Family);
        Assert.AreEqual(1, collection[1].Index);
        Assert.AreEqual(300, collection[1].Weight);
    }

    [TestMethod]
    public void DataThatIsNotAFontIsRefusedWithTheReason()
    {
        Assert.ThrowsExactly<ArgumentException>(() => FontFaceInfo.Read(new byte[8]));
        Assert.ThrowsExactly<ArgumentException>(() => FontFaceInfo.Read(new byte[64]));
        var woff = new byte[64];
        "wOF2"u8.CopyTo(woff);
        var error = Assert.ThrowsExactly<ArgumentException>(() => FontFamily.FromBytes(woff));
        StringAssert.Contains(error.Message, "WOFF");
    }

    // ---- Loading a font ----

    [TestMethod]
    public void ALoadedFontsFamilyReachesTheTextSystemBeforeTheTextThatUsesItResolves()
    {
        string name = NewFamily();
        FontFamily family = FontFamily.FromBytes(TestFontBuilder.Face(name));
        CollectionAssert.AreEqual(new[] { name }, family.Names.ToArray());

        using var ui = Harness.Open(() => Text("Brand").Font(family));
        Assert.IsTrue(ui.Text.AddedFaces.Exists(f => f.Family == name), "the text system was given the font");
    }

    [TestMethod]
    public void LoadingTheSameFontAgainLoadsNothing()
    {
        byte[] data = TestFontBuilder.Face(NewFamily());
        FontFamily.FromBytes(data);
        int count = LoadedFonts.Count;
        FontFamily again = FontFamily.FromBytes(data);
        Assert.AreEqual(count, LoadedFonts.Count);
        Assert.HasCount(1, again.Names);
    }

    [TestMethod]
    public void AFontLoadsFromAnEmbeddedResourceAndFromAFile()
    {
        var missing = Assert.ThrowsExactly<ArgumentException>(() => FontFamily.FromResource(typeof(TextFontTests).Assembly, "No.Such.Font.ttf"));
        StringAssert.Contains(missing.Message, "No.Such.Font.ttf");

        string name = NewFamily();
        string path = Path.Combine(Path.GetTempPath(), "fuju-font-" + Environment.ProcessId + ".ttf");
        File.WriteAllBytes(path, TestFontBuilder.Face(name));
        try
        {
            CollectionAssert.AreEqual(new[] { name }, FontFamily.FromFile(path).Names.ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- Italic ----

    [TestMethod]
    public void ItalicOnAContainerSlantsTheTextInsideAndFollowsAFunction()
    {
        var slanted = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(Text("Quote")).Italic(() => slanted.Value), configure: Record);
        Assert.AreEqual(4, ui.Text.Runs![^1].Font.Value, "the test text system's italic face");

        ui.Text.Runs.Clear();
        slanted.Value = false;
        ui.Settle();
        Assert.AreEqual(1, ui.Text.Runs[^1].Font.Value, "upright again");
    }

    [TestMethod]
    public void ItalicOnATextNodeIsItsOwnAndASpanCanTurnItOff()
    {
        using var ui = Harness.Open(() => Column(Text("Own").Italic(), Text(Span("a"), Span("b").Italic(false)).Italic()), configure: Record);
        int[] fonts = ui.Text.Runs!.ConvertAll(r => r.Font.Value).ToArray();
        CollectionAssert.AreEqual(new[] { 4, 4, 1 }, fonts);
    }

    // ---- Language ----

    [TestMethod]
    public void TheLanguageOfASubtreeReachesTheTextSystemAndAFunctionChangesIt()
    {
        var language = new Signal<string?>("ja");
        using var ui = Harness.Open(() => Column(Text("直"), Text("直").Language("zh-Hant")).Language(() => language.Value), configure: Record);
        CollectionAssert.AreEqual(new[] { "ja", "zh-Hant" }, ui.Text.Runs!.ConvertAll(r => r.Language).ToArray());

        ui.Text.Runs.Clear();
        language.Value = "ko";
        ui.Settle();
        CollectionAssert.AreEquivalent(new[] { "ko", "zh-Hant" }, ui.Text.Runs.ConvertAll(r => r.Language).ToArray(), "the inheriting text takes the new language; the other keeps its own");
    }

    [TestMethod]
    public void TheWindowsLanguageIsTheDefaultAndPopupsTakeTheLanguageWhereTheyAreDeclared()
    {
        using var ui = Harness.Open(new Window("Test", new Size(300, 200), () => Column(
            Text("Window"),
            Column(Column().Width(10).Height(10), ShowPopup(() => true, () => Text("Popup"))).Language("zh-Hans")))
        { Language = "ja_JP" }, Record);
        ui.Pump();
        List<string?> languages = ui.Text.Runs!.ConvertAll(r => r.Language);
        CollectionAssert.Contains(languages, "ja-JP", "the window's language, normalised");
        CollectionAssert.Contains(languages, "zh-Hans", "the popup's language comes from its declaration");
    }

    [TestMethod]
    public void ALanguageTagIsCheckedAndNormalised()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Text("x").Language("ja jp"));
        Assert.ThrowsExactly<ArgumentException>(() => new Window("x", () => Text("x")) { Language = "日本" });
        Assert.IsNull(new Window("x", () => Text("x")) { Language = " " }.Language);
        Assert.AreEqual("zh-TW", new Window("x", () => Text("x")) { Language = "zh_TW" }.Language);
    }

    [TestMethod]
    public void FontFaceInfoParsesCffVariableNamesFallbacksBadInputsAndTextLanguageNormalizesSubtags()
    {
        // CFF ('OTTO') + 'fvar' + name IDs 16/21 overriding 1.
        byte[] cffName = BuildNameTable(platformId: 3, encodingId: 1, langId: 0x409,
            (1, "Legacy Family"), (16, "Typographic Family"), (21, "WWS Family"));
        byte[] ottoVarFont = BuildMinimalSfnt(0x4F54544Fu, ("fvar", [0, 1]), ("name", cffName), ("OS/2", BuildOs2(600, 1)));
        FontFaceInfo[] ottoFaces = FontFaceInfo.Read(ottoVarFont);
        Assert.HasCount(1, ottoFaces);
        Assert.AreEqual(new FontFaceInfo(0, "Typographic Family", "WWS Family", 600, true, true), ottoFaces[0]);

        // Mac Roman fallback (platform 1, encoding 0, lang 0) + missing OS/2 falling back to head.macStyle italic and weight 400.
        byte[] macName = BuildNameTable(platformId: 1, encodingId: 0, langId: 0, (1, "Mac Sans"));
        byte[] headItalic = new byte[54];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(headItalic.AsSpan(44), 2);
        byte[] macFont = BuildMinimalSfnt(0x00010000u, ("head", headItalic), ("name", macName));
        FontFaceInfo[] macFaces = FontFaceInfo.Read(macFont);
        Assert.AreEqual(new FontFaceInfo(0, "Mac Sans", "Mac Sans", 400, true, false), macFaces[0]);

        // Truncated table directory throws ArgumentException cleanly.
        byte[] truncated = new byte[20];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(truncated, 0x00010000u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(truncated.AsSpan(4), 5);
        Assert.ThrowsExactly<ArgumentException>(() => FontFaceInfo.Read(truncated));

        // Out-of-bounds TTC offset throws ArgumentException cleanly.
        byte[] badTtc = new byte[20];
        "ttcf"u8.CopyTo(badTtc);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(badTtc.AsSpan(4), 1);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(badTtc.AsSpan(8), 1);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(badTtc.AsSpan(12), 100);
        Assert.ThrowsExactly<ArgumentException>(() => FontFaceInfo.Read(badTtc));

        // TextLanguage normalization & length limit.
        Assert.AreEqual("zh-Hant-TW", TextLanguage.Normalize("ZH_hant_tw"));
        Assert.AreEqual("en-US", TextLanguage.Normalize(" EN_us "));
        Assert.IsNull(TextLanguage.Normalize("   "));
        Assert.ThrowsExactly<ArgumentException>(() => TextLanguage.Normalize("en-" + new string('a', 35)));
    }

    private static byte[] BuildOs2(int weight, int fsSelection)
    {
        var data = new byte[64];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(4), (ushort)weight);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(62), (ushort)fsSelection);
        return data;
    }

    private static byte[] BuildNameTable(int platformId, int encodingId, int langId, params (int NameId, string Text)[] records)
    {
        using var str = new MemoryStream();
        var entries = new (int Id, int Offset, int Length)[records.Length];
        for (int i = 0; i < records.Length; i++)
        {
            byte[] encoded = platformId == 3
                ? System.Text.Encoding.BigEndianUnicode.GetBytes(records[i].Text)
                : System.Text.Encoding.ASCII.GetBytes(records[i].Text);
            entries[i] = (records[i].NameId, (int)str.Position, encoded.Length);
            str.Write(encoded);
        }

        int storageOffset = 6 + records.Length * 12;
        var table = new byte[storageOffset + (int)str.Length];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(2), (ushort)records.Length);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(4), (ushort)storageOffset);
        for (int i = 0; i < entries.Length; i++)
        {
            Span<byte> r = table.AsSpan(6 + i * 12, 12);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(r, (ushort)platformId);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(r[2..], (ushort)encodingId);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(r[4..], (ushort)langId);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(r[6..], (ushort)entries[i].Id);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(r[8..], (ushort)entries[i].Length);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(r[10..], (ushort)entries[i].Offset);
        }

        str.Position = 0;
        str.ReadExactly(table.AsSpan(storageOffset));
        return table;
    }

    private static byte[] BuildMinimalSfnt(uint sfntVersion, params (string Tag, byte[] Data)[] tables)
    {
        Array.Sort(tables, static (a, b) => string.CompareOrdinal(a.Tag, b.Tag));
        int dirEnd = 12 + tables.Length * 16;
        using var ms = new MemoryStream();
        var hdr = new byte[dirEnd];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(hdr, sfntVersion);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(hdr.AsSpan(4), (ushort)tables.Length);
        ms.Write(hdr);
        for (int i = 0; i < tables.Length; i++)
        {
            int offset = (int)ms.Position;
            ms.Write(tables[i].Data);
            while (ms.Position % 4 != 0)
                ms.WriteByte(0);
            Span<byte> rec = hdr.AsSpan(12 + i * 16, 16);
            System.Text.Encoding.ASCII.GetBytes(tables[i].Tag, rec[..4]);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(rec[8..], (uint)offset);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(rec[12..], (uint)tables[i].Data.Length);
        }

        byte[] result = ms.ToArray();
        hdr.CopyTo(result, 0);
        return result;
    }
}
