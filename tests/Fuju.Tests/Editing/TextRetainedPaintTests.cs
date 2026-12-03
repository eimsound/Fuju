using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// Every kind of text change under retained paint: the frame built from replayed ranges equals a full repaint of the
/// same state at the same time. Also inherited text changes reaching a field, and text in a mirrored window.
/// </summary>
[TestClass]
public sealed class TextRetainedPaintTests
{
    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count && ui.Window.Frame(); i++)
        {
        }
    }

    /// <summary>
    /// What a frame draws, with each primitive's clip given by its rectangle rather than its index in the clip table
    /// (a replayed range may intern its clips in another order): equal descriptions draw equal pixels.
    /// </summary>
    private static List<string> Describe(Scene scene)
    {
        Rect[] clips = scene.Clips.ToArray().Select(c => c.Bounds).ToArray();
        string ClipOf(uint index) => index < clips.Length ? $"{clips[index].X},{clips[index].Y},{clips[index].Width},{clips[index].Height}" : "none";
        var items = new List<string>();
        foreach (Quad q in scene.Quads.ToArray())
            items.Add($"quad {q.Bounds.X},{q.Bounds.Y},{q.Bounds.Width},{q.Bounds.Height} {q.Background.R},{q.Background.G},{q.Background.B},{q.Background.A} clip {ClipOf(q.Clip)}");
        foreach (MonoSprite m in scene.MonoSprites.ToArray())
            items.Add($"sprite {m.Bounds.X},{m.Bounds.Y},{m.Bounds.Width},{m.Bounds.Height} {m.Color.R},{m.Color.G},{m.Color.B},{m.Color.A} clip {ClipOf(m.Clip)}");
        foreach (Underline u in scene.Underlines.ToArray())
            items.Add($"underline {u.Bounds.X},{u.Bounds.Y},{u.Bounds.Width},{u.Bounds.Height} {u.Color.R},{u.Color.G},{u.Color.B} clip {ClipOf(u.Clip)}");
        return items;
    }

    /// <summary>Asserts that the last frame draws what a full repaint at the same timestamp draws.</summary>
    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        List<string> retained = Describe(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference repaints everything");
        List<string> full = Describe(ui.Scene);
        string difference = "count " + full.Count + " vs " + retained.Count;
        for (int i = 0; i < Math.Min(full.Count, retained.Count); i++)
        {
            if (full[i] != retained[i])
            {
                difference = i + ": " + full[i] + " | " + retained[i];
                break;
            }
        }

        CollectionAssert.AreEqual(full, retained, what + ": first difference " + difference);
    }

    private static string Lines(int count) => string.Join('\n', Enumerable.Range(0, count).Select(i => "line " + i));

    [TestMethod]
    public void AChunkMovedByAWheelScrollReplaysAndOneScrolledIntoViewPaints()
    {
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(Lines(300)).Height(200)));
        Frames(ui);
        TextEditorNode.ChunkNode first = area.Chunks[0];
        Assert.AreEqual(1, area.Chunks.Count, "only the chunk in view is a node");
        float top = (float)area.Editor.Layout.ParagraphTop(TextEditorNode.ChunkSize);
        int firstPaints = first.PaintCount;

        // Within the first chunk: it moves and replays, and the clip it was cut short by gives back what it dropped.
        ui.Window.Scroll(50, 50, 0, 120);
        ui.Window.Frame();
        Assert.AreEqual(firstPaints, first.PaintCount, "the chunk only moved");
        AssertSameAsFullRepaint(ui, "scrolled inside the first chunk");

        // To where the second chunk shows: it was never painted, so it paints now.
        firstPaints = first.PaintCount;
        ui.Window.Scroll(50, 50, 0, top - 120 - 50);
        ui.Window.Frame();
        TextEditorNode.ChunkNode second = area.Chunks.Single(c => c.Index == 1);
        Assert.IsGreaterThan(0, second.PaintCount, "the chunk scrolled into view paints");
        Assert.AreSame(first, area.Chunks.Single(c => c.Index == 0), "the first chunk's node stays");
        Assert.AreEqual(firstPaints, first.PaintCount, "the chunk still in view only moved");
        AssertSameAsFullRepaint(ui, "scrolled to the second chunk");
    }

    [TestMethod]
    public void APageScrollerAroundATextAreaFollowsTheCaret()
    {
        TextEditorNode area = null!;
        ScrollViewNode page = null!;
        using Harness ui = Harness.Open(() => page = ScrollView(Column(area = TextArea(Lines(40)))), 400, 120);
        Frames(ui);
        Assert.IsGreaterThan(500, area.Size.Height, "the area grows with its text");
        area.Focus();
        area.Select(0, 0);
        Frames(ui);
        float before = page.ScrollOffset.Y;
        area.Select(area.Text.Length, area.Text.Length);
        Frames(ui);
        Assert.IsGreaterThan(before + 300, page.ScrollOffset.Y, "the page scrolled to the caret at the end");
        AssertSameAsFullRepaint(ui, "the page scrolled to the caret");
    }

    [TestMethod]
    public void AnInheritedFontSizeReachesAField()
    {
        var big = new Signal<bool>(false);
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("abc")).FontSize(() => big.Value ? 28f : 14f));
        Frames(ui);
        float caretHeight = field.CaretLayer.Size.Height;
        big.Value = true;
        Frames(ui);
        Assert.IsGreaterThan(caretHeight, field.CaretLayer.Size.Height, "the field lays out at the new size");
        Assert.AreEqual(3, ui.Scene.MonoSprites.Length);
        Assert.AreEqual(14, ui.Scene.MonoSprites[1].Bounds.X - ui.Scene.MonoSprites[0].Bounds.X, "glyphs at 28 px advance 14 px");
        AssertSameAsFullRepaint(ui, "after an inherited size change");
    }
}
