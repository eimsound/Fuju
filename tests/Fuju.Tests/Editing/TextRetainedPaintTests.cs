using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>Chunk reuse, caret scrolling and inherited font changes in a text editor.</summary>
[TestClass]
public sealed class TextRetainedPaintTests
{
    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count && ui.Window.Frame(); i++)
        {
        }
    }

    private static string Lines(int count) => string.Join('\n', Enumerable.Range(0, count).Select(i => "line " + i));

    [TestMethod]
    public void AChunkMovedByAWheelScrollReplaysAndOneScrolledIntoViewPaints()
    {
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(Lines(300)).Height(200)));
        TextEditorNode.ChunkNode first = area.Chunks[0];
        Assert.AreEqual(1, area.Chunks.Count, "only the chunk in view is a node");
        float top = (float)area.Editor.Layout.ParagraphTop(TextEditorNode.ChunkSize);
        int firstPaints = first.PaintCount;

        // Scrolling within a chunk moves it without repainting it.
        ui.Window.Scroll(50, 50, 0, 120);
        ui.Window.Frame();
        Assert.AreEqual(firstPaints, first.PaintCount, "the chunk only moved");

        // To where the second chunk shows: it was never painted, so it paints now.
        ui.Window.Scroll(50, 50, 0, top - 120 - 50);
        ui.Window.Frame();
        TextEditorNode.ChunkNode second = area.Chunks.Single(c => c.Index == 1);
        Assert.IsGreaterThan(0, second.PaintCount, "the chunk scrolled into view paints");
        Assert.AreSame(first, area.Chunks.Single(c => c.Index == 0), "the first chunk's node stays");
        Assert.AreEqual(firstPaints, first.PaintCount, "the chunk still in view only moved");
    }

    [TestMethod]
    public void APageScrollerAroundATextAreaFollowsTheCaret()
    {
        TextEditorNode area = null!;
        ScrollViewNode page = null!;
        using Harness ui = Harness.Open(() => page = ScrollView(Column(area = TextArea(Lines(40)))), 400, 120);
        Assert.IsGreaterThan(500, area.Size.Height, "the area grows with its text");
        area.Focus();
        area.Select(0, 0);
        Frames(ui);
        float before = page.ScrollOffset.Y;
        area.Select(area.Text.Length, area.Text.Length);
        Frames(ui);
        Assert.IsGreaterThan(before + 300, page.ScrollOffset.Y, "the page scrolled to the caret at the end");
    }

    [TestMethod]
    public void AnInheritedFontSizeReachesAField()
    {
        var big = new Signal<bool>(false);
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("abc")).FontSize(() => big.Value ? 28f : 14f));
        float caretHeight = field.CaretLayer.Size.Height;
        big.Value = true;
        Frames(ui);
        Assert.IsGreaterThan(caretHeight, field.CaretLayer.Size.Height, "the field lays out at the new size");
        Assert.AreEqual(3, ui.Scene.MonoSprites.Length);
        Assert.AreEqual(14, ui.Scene.MonoSprites[1].Bounds.X - ui.Scene.MonoSprites[0].Bounds.X, "glyphs at 28 px advance 14 px");
    }
}
