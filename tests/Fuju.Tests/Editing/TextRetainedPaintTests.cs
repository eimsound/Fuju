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
    private const float Advance = 7;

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
    public void ALazilyShapedWrappedDocumentScrolledIntoUnshapedLines()
    {
        // Lines of varied length that wrap, so that shaping them as they come into view changes their height from the estimate.
        string text = string.Join('\n', Enumerable.Range(0, 5000).Select(i => "line " + i + new string('w', i % 97) + " end"));
        var document = new TextDocument(text);
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(document).Height(200)), 300, 300);
        Frames(ui);
        AssertSameAsFullRepaint(ui, "opened");
        ui.Window.Scroll(50, 50, 0, 20_000);
        Frames(ui);
        AssertSameAsFullRepaint(ui, "scrolled far into unshaped lines");
        ui.Window.Scroll(50, 50, 0, 150);
        Frames(ui);
        AssertSameAsFullRepaint(ui, "scrolled on by a little");
        ui.Window.Scroll(50, 50, 0, -400);
        Frames(ui);
        AssertSameAsFullRepaint(ui, "scrolled back");
        Assert.IsGreaterThan(10_000, area.ScrollOffset.Y);
    }

    [TestMethod]
    public void AHeadedTextAreaWithItsScrollBar()
    {
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(Lines(300)).Header("Notes").HelpText("Saved as you type").Height(240)));
        Frames(ui);
        AssertSameAsFullRepaint(ui, "opened");
        ui.Window.Scroll(50, 80, 0, 700);
        Frames(ui);
        AssertSameAsFullRepaint(ui, "scrolled, the bar's indicator shown");
        ui.Window.Move(new Point(area.Position.X + area.Size.Width - 6, area.Position.Y + 100));
        Frames(ui, 60);
        AssertSameAsFullRepaint(ui, "the pointer on the bar");
    }

    [TestMethod]
    public void AWheelScrolledTextArea()
    {
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(Lines(300)).Height(200)));
        Frames(ui);
        ui.Window.Scroll(50, 50, 0, 1000);
        Assert.IsTrue(ui.Window.Frame(), $"hit {ui.Host.HitTest(new Point(50, 50))?.GetType().Name} offset {area.ScrollOffset.Y} needs {area.NeedsLayout} pending {ui.Window.FramePending} chunks {area.Chunks.Count} layout {area.Editor.Layout.Height}");
        Assert.AreEqual(1000, area.ScrollOffset.Y);
        AssertSameAsFullRepaint(ui, "after a wheel scroll across chunks");
        ui.Window.Scroll(50, 50, 0, -330);
        ui.Window.Frame();
        AssertSameAsFullRepaint(ui, "scrolled back part of the way");
    }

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
    public void ACaretRevealScroll()
    {
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(Lines(300)).Height(200)));
        ui.Window.Click(area);
        Frames(ui);
        area.Select(area.Text.Length, area.Text.Length);
        ui.Window.Frame();
        Assert.IsGreaterThan(3000, area.ScrollOffset.Y, "the caret at the end is revealed");
        AssertSameAsFullRepaint(ui, "revealing the caret");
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
    public void ABlinkOffFrameAndACompositionUpdate()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("abc"), Text("below")));
        ui.Window.Click(field);
        for (int i = 0; i < 20 && field.CaretVisible; i++)
            ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        Assert.IsFalse(field.CaretVisible);
        AssertSameAsFullRepaint(ui, "the caret blinked off");

        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("\u4EEE\u540D", 0, 1);
        ui.Window.Frame();
        AssertSameAsFullRepaint(ui, "a composition update");
    }

    [TestMethod]
    public void ASelectionAcrossChunks()
    {
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(Lines(200)).Height(280)));
        ui.Window.Click(area);
        Frames(ui);
        area.Select(10, 700);
        ui.Window.Frame();
        AssertSameAsFullRepaint(ui, "a selection over two chunks");
        area.Select(10, 20);
        ui.Window.Frame();
        AssertSameAsFullRepaint(ui, "the selection shrinks back into one chunk");
    }

    [TestMethod]
    public void ASelectableTextSelectionAndAHoveredLink()
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("Select "), Span("this").Underline(), Hyperlink(" link", () => { })).Selectable()));
        ui.Settle();
        ((SelectableText)text.Behavior!).Select(2, 9);
        ui.Settle();
        AssertSameAsFullRepaint(ui, "a selection in text");
        Point link = UITest.CenterOf(ui.One<HyperlinkNode>());
        ui.Window.Move(link.X, link.Y);
        ui.Settle();
        AssertSameAsFullRepaint(ui, "a hovered link");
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

    [TestMethod]
    public void AFieldLinksAndSelectionWorkMirrored()
    {
        TextEditorNode field = null!;
        TextNode text = null!;
        int clicks = 0;
        using Harness ui = Harness.Open(() => Column(field = TextField("abc").Width(120), text = Text(Span("go "), Hyperlink("here", () => clicks++)).Selectable())
            .AlignItems(Align.Start), 300, 200);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();

        // The field and the text sit at the right; their text starts at the field's right edge.
        Assert.AreEqual(300 - 120, field.Position.X);
        float right = field.Position.X + field.Size.Width - field.ResolvedPadding.Right;
        MonoSprite lastGlyph = ui.Scene.MonoSprites.ToArray().Where(s => s.Bounds.Bottom <= field.Size.Height).OrderBy(s => s.Bounds.X).Last();
        Assert.AreEqual(right - TextEditorNode.CaretWidth, lastGlyph.Bounds.Right, 1, $"the text ends at the field's start edge, on the right: field {field.Position.X}+{field.Size.Width} glyphs {string.Join(",", ui.Scene.MonoSprites.ToArray().Select(s => s.Bounds.X + "/" + s.Bounds.Y))}");

        // The link is drawn and hit where its text is.
        HyperlinkNode link = ui.One<HyperlinkNode>();
        Assert.AreEqual(text.Size.Width - (4 * Advance), link.Position.X, "the Latin paragraph's link is at its end");
        ui.Window.Click(link);
        Assert.AreEqual(1, clicks);

        // The selection follows the glyphs.
        ((SelectableText)text.Behavior!).Select(0, 2);
        ui.Settle();
        AssertSameAsFullRepaint(ui, "mirrored selection");
    }
}
