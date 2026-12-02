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
}
