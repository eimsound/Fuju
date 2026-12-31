using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Semantic paint sink (<see cref="IPaintSink"/>): sink-backed windows never touch <see cref="IRenderer"/>,
/// retained frames equal full repaints, dirty propagation paints only changed paths, dropped children repaint
/// when restored, glyphs carry source text, popups own separate sinks and new bitmap pixels reach the sink without repainting.
/// </summary>
[TestClass]
public sealed class PaintSinkTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly Color Green = Color.Rgb(0, 160, 0);
    private static readonly Color White = Color.Rgb(255, 255, 255);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static void AssertSameAsFullRepaint(Harness ui)
    {
        RecordingPaintSink sink = ui.Window.RecordingSink!;
        string retained = sink.Describe();
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime());
        Assert.AreEqual(0, sink.RetainedNodeCount, "the reference frame repaints everything");
        Assert.AreEqual(retained, sink.Describe());
    }

    [TestMethod]
    public void SinkWindowMountsAndPaintsWithoutTouchingRenderer()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
            Column(Text("Hello"), Stack().Width(40).Height(20).Background(Red)));

        Assert.ThrowsExactly<NotSupportedException>(() => _ = ui.Window.Renderer);
        RecordingPaintSink sink = ui.Window.RecordingSink!;
        Assert.IsGreaterThanOrEqualTo(1, sink.FrameCount);
        Assert.IsGreaterThanOrEqualTo(1, sink.FullFrameCount);
        StringAssert.Contains(sink.Describe(), "FillQuad");
        StringAssert.Contains(sink.Describe(), "DrawGlyphs");
    }

    [TestMethod]
    public void CanvasTextDrawnOnABaselineIsTheTextOfTheBoxAboveIt()
    {
        TextLine line = default, empty = default;
        string Drawn(Action<CanvasContext> draw)
        {
            using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => Canvas(draw).Width(100).Height(60));
            return ui.Window.RecordingSink!.Describe();
        }

        string box = Drawn(c =>
        {
            line = c.MeasureTextLine("Ab", 20);
            empty = c.MeasureTextLine("", 20);
            c.DrawText("Ab", new Point(3, 40 - line.Baseline), Red, 20);
        });
        Assert.AreEqual(16, line.Baseline, 0.001f, "the ascent of 20 px");
        Assert.AreEqual(line, empty);
        Assert.IsTrue(line.Middle > 0 && line.Middle < line.Baseline);
        StringAssert.Contains(box, "DrawGlyphs");
        Assert.AreEqual(box, Drawn(c => Assert.AreEqual(c.MeasureText("Ab", 20), c.DrawTextOnBaseline("Ab", new Point(3, 40), Red, 20))));
    }

    [TestMethod]
    public void RetainedFramesMatchFullRepaintAcrossStateChanges()
    {
        AppTheme.Mode = ThemeMode.Light;
        var color = Red;
        var items = new List<Node>();
        var list = new EditableColumn();
        var scroll = new RetainedPaintTests.ScrollBox();
        TextNode label = null!;
        StackLayout box = null!;
        StackLayout extra = null!;
        StackLayout hoverCard = null!;
        Node root = null!;

        using var ui = Harness.Open(
            new TestOptions { PaintsIntoSink = true },
            () =>
            {
                box = Stack(label = Text("Initial")).Width(80).Height(30).Background(() => color);
                extra = Stack().Width(30).Height(20).Background(Blue);
                hoverCard = Stack(Text("Hover"))
                    .Width(80).Height(30).Background(White)
                    .Hover(s => s.Background(Green).Scale(1.25f))
                    .Transition(StyleProperties.Scale, Motion.Milliseconds(64));
                for (int i = 0; i < 10; i++)
                {
                    var item = Stack().Width(60).Height(20).Background(Red);
                    items.Add(item);
                    list.Add(item);
                }

                scroll.Add(list);
                root = Column(
                    box,
                    extra,
                    hoverCard,
                    Stack(scroll).Clip().Width(80).Height(60))
                    .Padding(8).Gap(4);
                return root;
            });

        RecordingPaintSink sink = ui.Window.RecordingSink!;

        // Colour change.
        color = Green;
        box.InvalidateOwnPaint();
        ui.Settle();
        AssertSameAsFullRepaint(ui);

        // Text change.
        label.Content = "Updated text";
        ui.Settle();
        AssertSameAsFullRepaint(ui);

        // Child remove & add.
        list.Remove(items[^1]);
        ui.Settle();
        AssertSameAsFullRepaint(ui);
        list.Add(items[^1]);
        ui.Settle();
        AssertSameAsFullRepaint(ui);

        // Visibility hide & show.
        extra.IsVisible = false;
        ui.Settle();
        Assert.IsFalse(sink.Holds(extra));
        AssertSameAsFullRepaint(ui);
        extra.IsVisible = true;
        ui.Settle();
        Assert.IsTrue(sink.Holds(extra));
        AssertSameAsFullRepaint(ui);

        // Scroll offset change.
        scroll.Offset = 45;
        ui.Settle();
        AssertSameAsFullRepaint(ui);

        // Hover state style & scale transition mid-flight + settled.
        Point cardCenter = UITest.CenterOf(hoverCard);
        ui.Window.Move(cardCenter);
        Assert.IsTrue(ui.Window.Frame());
        AssertSameAsFullRepaint(ui);
        ui.Settle();
        AssertSameAsFullRepaint(ui);

        // Theme switch.
        AppTheme.Mode = ThemeMode.Dark;
        ui.Settle();
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    public void DeepLeafChangeRepaintsOnlyAncestorsAndRetainsSiblings()
    {
        StackLayout target = null!;
        StackLayout sibling1 = null!;
        StackLayout sibling2 = null!;
        ColumnLayout parent = null!;
        ColumnLayout root = null!;

        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
        {
            target = Stack().Width(20).Height(20).Background(Red);
            sibling1 = Stack().Width(20).Height(20).Background(Blue);
            sibling2 = Stack().Width(20).Height(20).Background(Green);
            parent = Column(target, sibling1);
            root = Column(parent, sibling2);
            return root;
        });

        RecordingPaintSink sink = ui.Window.RecordingSink!;
        target.Background(White);
        ui.Settle();

        Assert.AreEqual(3, sink.PaintedNodeCount, "root, parent and target");
        Assert.AreEqual(2, sink.RetainedNodeCount, "sibling1 and sibling2 are retained");
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    public void AFrameWhosePaintingThrewIsFollowedByAFullFrame()
    {
        var thrower = new ThrowingNode();
        StackLayout box = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
            Column(Column(thrower, Stack().Width(20).Height(20).Background(Blue)), box = Stack().Width(20).Height(20).Background(Red)));
        RecordingPaintSink sink = ui.Window.RecordingSink!;

        thrower.Throws = true;
        thrower.InvalidateOwnPaint();
        Assert.ThrowsExactly<InvalidOperationException>(() => ui.Window.Frame());

        thrower.Throws = false;
        box.Background(Green);
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(sink.LastFrame.IsFull, "the frame after one that threw paints everything");
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    public void SkippedChildReappearingRepaintsCleanlyWithNoMissingOrStaleNodes()
    {
        var tab0Child = Stack(Text("Tab A")).Width(80).Height(30).Background(Red);
        var tab1Child = Stack(Text("Tab B")).Width(80).Height(30).Background(Blue);
        var host = new ContentSwitchContainer(tab0Child, tab1Child);

        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
            Column(host, Stack().Width(40).Height(10).Background(Green)));

        RecordingPaintSink sink = ui.Window.RecordingSink!;
        Assert.IsTrue(sink.Holds(tab0Child));
        Assert.IsFalse(sink.Holds(tab1Child));

        host.ShowSecond = true;
        ui.Settle();
        Assert.IsFalse(sink.Holds(tab0Child), "skipped child must be dropped when parent paints without it");
        Assert.IsTrue(sink.Holds(tab1Child));
        AssertSameAsFullRepaint(ui);

        host.ShowSecond = false;
        ui.Settle();
        Assert.IsTrue(sink.Holds(tab0Child), "clean returning child must fail RetainNode and repaint afresh");
        Assert.IsFalse(sink.Holds(tab1Child));
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    public void AGradientMovesWithTheTextItFills()
    {
        var sink = new KeepingNothingSink();
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(80, 40, c =>
        {
            c.Translate(7, 11);
            c.DrawGlyphs([new ShapedGlyph { Glyph = 'a' }], new Point(2, 20), 14,
                PaintBrush.LinearGradient(new Point(2, 0), new Point(30, 5), [new GradientStop(0, Red), new GradientStop(1, Green)]));
            c.Translate(-7, -11);
        }));
        ui.Host.AttachSink(sink);
        ui.Host.InvalidatePaint();
        ui.Settle();

        Assert.AreEqual((new Point(9, 31), new Point(9, 11), new Point(37, 16)), sink.GradientRuns.Single());
    }

    [TestMethod]
    public void GlyphRunsCarryTheFeaturesTheyWereShapedWith()
    {
        TextNode text = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true },
            () => Column(text = Text("12")).FontFeatures(FontFeatures.TabularFigures));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(text), "features=pnum=0,tnum=1", "so that a sink drawing the text itself draws the glyphs measured");
    }

    [TestMethod]
    public void GlyphRunsCarrySourceTextForPlainRichEllipsisRtlAndEffects()
    {
        TextNode plain = null!;
        TextNode rich = null!;
        TextNode ellipsis = null!;
        TextNode rtl = null!;
        TextNode revealed = null!;

        using var ui = Harness.Open(
            new TestOptions { PaintsIntoSink = true },
            () =>
            {
                plain = Text("Plain ASCII");
                rich = Text(
                    Span("First ").Color(Red),
                    Span("Second").Color(Blue));
                ellipsis = Text("This text is definitely too long to fit here").Width(60).MaxLines(1);
                rtl = Text("مرحبا بكم");
                revealed = Text("Reveal me");
                return Column(plain, rich, ellipsis, rtl, revealed).Width(200);
            });

        RecordingPaintSink sink = ui.Window.RecordingSink!;

        CollectionAssert.AreEqual(new[] { "Plain ASCII" }, sink.TextOf(plain).ToArray());

        string richJoined = string.Concat(sink.TextOf(rich));
        Assert.AreEqual("First Second", richJoined);

        string ellipsisJoined = string.Concat(sink.TextOf(ellipsis));
        StringAssert.EndsWith(ellipsisJoined, "\u2026");

        string rtlJoined = string.Concat(sink.TextOf(rtl));
        Assert.AreEqual("مرحبا بكم", rtlJoined);

        // Mid-way through a reveal effect splitting runs into cluster runs preserves source characters.
        revealed.Reveal(0, 6, TextEffects.Fade(new Motion(TimeSpan.FromMilliseconds(160))));
        ui.Window.Frame();
        ui.Window.Frame();
        string revealedJoined = string.Concat(sink.TextOf(revealed));
        Assert.AreEqual("Reveal me", revealedJoined);
    }

    [TestMethod]
    public void FluentControlsEmitPathsShadowsLayersAndImagesToSink()
    {
        ImageNode image = null!;
        using var ui = Harness.Open(
            new TestOptions { PaintsIntoSink = true, ImageDecoder = new FakeImageDecoder() },
            () => Column(
                Icon(Glyphs.Checkmark),
                ProgressRing(() => 0.5f),
                Stack().Width(40).Height(20).Background(White).Style(new Style().Shadow(Elevation.ForDepth(16, false))),
                Stack(Stack().Width(20).Height(20).Background(Red)).Opacity(0.5f),
                image = Image(ImageSource.FromBytes(FakeImageDecoder.Encode(4, 4, Blue)))
                    .Width(20).Height(20))
                .Padding(12).Gap(8));

        ui.PumpUntil(() => image.LoadState == ImageLoadState.Loaded);
        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, "DrawPath");
        StringAssert.Contains(dump, "DrawShadow");
        StringAssert.Contains(dump, "PushLayer");
        StringAssert.Contains(ui.Window.RecordingSink.Describe(image), "DrawImage");
    }

    [TestMethod]
    public void PopupOwnsItsOwnPaintSink()
    {
        Node button = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
            Column(button = Button("File").MenuFlyout(MenuFlyoutItem("Open", () => { }))));

        RecordingPaintSink windowSink = ui.Window.RecordingSink!;
        ui.Window.Click(UITest.CenterOf(button));
        ui.Settle();

        Assert.HasCount(1, ui.Window.Popups);
        TestPopup popup = ui.Window.Popups[0];
        Assert.ThrowsExactly<NotSupportedException>(() => _ = popup.Renderer);
        RecordingPaintSink popupSink = popup.RecordingSink!;
        Assert.IsGreaterThan(0, popupSink.FrameCount);
        StringAssert.Contains(popupSink.Describe(), "Open");
        Assert.IsFalse(windowSink.Describe().Contains("Open", StringComparison.Ordinal));
    }

    [TestMethod]
    public void BitmapUpdateDrawsAFrameThatRetainsTheNodeAndDisposeRepaintsIt()
    {
        byte[] initial = [255, 0, 0, 255];
        byte[] updated = [0, 255, 0, 255];
        using var bitmap = new Bitmap(1, 1, initial);
        var node = new CustomBitmapNode(bitmap);

        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => Column(node, Stack().Width(10).Height(10).Background(Red)));
        RecordingPaintSink sink = ui.Window.RecordingSink!;
        int v0 = bitmap.Version;
        StringAssert.Contains(sink.Describe(node), $"DrawImage 1x1 v{v0}");

        bitmap.Update(updated);
        Assert.AreNotEqual(v0, bitmap.Version);
        Assert.IsTrue(ui.Window.Frame(), "a window that drew the bitmap draws a frame");
        Assert.IsFalse(sink.LastFrame.IsFull);
        StringAssert.Contains(sink.Describe(node), $"DrawImage 1x1 v{bitmap.Version}");

        bitmap.Dispose();
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsFalse(sink.Describe(node).Contains("DrawImage", StringComparison.Ordinal));
    }

    [TestMethod]
    public void BitmapUpdateAndDisposeDrawAFrameOnlyWhileTheSinkHoldsANodeThatDrawsIt()
    {
        using var bitmap = new Bitmap(1, 1, [255, 0, 0, 255]);
        var dropped = new CustomBitmapNode(bitmap);
        var retained = new CustomBitmapNode(null);
        var switcher = new ContentSwitchContainer(dropped, Stack().Width(10).Height(10).Background(Red));
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => Column(switcher, retained));
        RecordingPaintSink sink = ui.Window.RecordingSink!;
        Assert.IsTrue(sink.Holds(dropped));

        // Its parent paints without it: the node is still mounted, but the sink no longer holds it.
        switcher.ShowSecond = true;
        ui.Settle();
        Assert.IsFalse(sink.Holds(dropped));
        bitmap.Update([0, 255, 0, 255]);
        Assert.IsFalse(ui.Window.Frame(), "a window whose sink holds nothing that draws the bitmap draws no frame");

        // Another node draws it and is then retained: new pixels reach the sink through it.
        retained.Bitmap = bitmap;
        ui.Settle();
        bitmap.Update([0, 0, 255, 255]);
        Assert.IsTrue(ui.Window.Frame(), "a window whose sink holds a node that draws the bitmap draws a frame");
        Assert.AreEqual(0, sink.PaintedNodeCount);
        Assert.AreEqual(1, sink.RefreshedImageCount);
        bitmap.Update([255, 255, 255, 255]);
        Assert.IsTrue(ui.Window.Frame(), "and goes on doing so while the node is retained");
        Assert.AreEqual(0, sink.PaintedNodeCount);
        Assert.AreEqual(1, sink.RefreshedImageCount);

        // Disposing it repaints a window only while its sink holds it drawn, as a scene window's atlas does.
        retained.Bitmap = null;
        ui.Settle();
        bitmap.Dispose();
        Assert.IsFalse(ui.Window.Frame(), "a window whose sink holds nothing that draws a disposed bitmap draws no frame");
    }

    [TestMethod]
    public void ANodePaintedOnlyForAChangeInsideItIsSentAsUnchanged()
    {
        var offset = new Signal<float>(0);
        var gap = new Signal<float>(0);
        MarkingNode marker = null!;
        Node moving = null!;
        Node column = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
        {
            Node marked = Stack().Width(10).Height(10).Background(Green);
            marker = new MarkingNode(Row(Stack().Width(() => gap.Value).Height(10), marked).Width(100).Height(10), marked);
            moving = Stack().Width(10).Height(10).Background(Red).Translate(() => new Point(offset.Value, 0));
            return column = Column(marker, moving);
        });
        RecordingPaintSink sink = ui.Window.RecordingSink!;

        // A child's transform changes: the node around it comes again with its own commands unchanged, which the sink
        // checks, and the child with its transform inside it.
        offset.Value = 5;
        ui.Settle();
        Assert.AreEqual(2, sink.PaintedNodeCount);
        Assert.IsFalse(sink.ContentChanged(column));
        Assert.IsTrue(sink.ContentChanged(moving));
        StringAssert.Contains(sink.Describe(moving), "PushTransform m=(1,0,0,1,5,0)");

        // A node inside the marker moves, and the marker paints where it is: the marker comes changed.
        gap.Value = 20;
        ui.Settle();
        Assert.AreEqual(4, sink.PaintedNodeCount, "the column, the marker, the row and the gap");
        Assert.IsTrue(sink.ContentChanged(marker));

        // The marker's own paint changes.
        marker.Color = Blue;
        ui.Settle();
        Assert.AreEqual(2, sink.PaintedNodeCount);
        Assert.IsFalse(sink.ContentChanged(column));
        Assert.IsTrue(sink.ContentChanged(marker));
    }

    [TestMethod]
    public void ANodeSendsTheSameCommandsWhereverItIsInTheWindow()
    {
        var gap = new Signal<float>(820);
        StackLayout inside = null!;
        UnderliningNode underlining = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true, Scale = 1.25f }, () =>
        {
            inside = Stack().Width(10).Height(10).Background(Red);
            underlining = new UnderliningNode(inside);
            return Column(Stack().Width(10).Height(() => gap.Value), underlining);
        });
        RecordingPaintSink sink = ui.Window.RecordingSink!;

        // Moved far down, then painted again only for its child: what it sends is what it sent where it was, which the
        // sink checks.
        for (int i = 0; i < 40; i++)
        {
            gap.Value = 2864 + (i * 97.6f);
            ui.Settle();
            inside.Background((i & 1) == 0 ? Blue : Red);
            ui.Settle();
            Assert.IsFalse(sink.ContentChanged(underlining));
        }
    }

    [TestMethod]
    public void ANodeTheSinkDoesNotRetainIsBegunAsChangedWithWhatIsInsideIt()
    {
        StackLayout dropped = null!;
        StackLayout inner = null!;
        StackLayout leaf = null!;
        StackLayout changing = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
        {
            leaf = Stack().Width(10).Height(10).Background(Green);
            inner = Stack(leaf).Padding(2);
            dropped = Stack(inner).Padding(2).Background(Blue);
            changing = Stack().Width(10).Height(10).Background(Red);
            return Column(dropped, changing);
        });
        var sink = new DroppingSink(ui.Window.RecordingSink!);
        ui.Host.AttachSink(sink);
        ui.Host.InvalidatePaint();
        ui.Settle();

        // The sink drops the node with everything inside it; a change beside it paints their parent again.
        sink.Dropped.Add(dropped);
        sink.Dropped.Add(inner);
        sink.Dropped.Add(leaf);
        changing.Background(White);
        ui.Settle();

        Assert.IsFalse(sink.LastBegun[ui.Root], "the column is painted only for a change inside it");
        Assert.IsTrue(sink.LastBegun[dropped]);
        Assert.IsTrue(sink.LastBegun[inner]);
        Assert.IsTrue(sink.LastBegun[leaf]);
    }

    [TestMethod]
    public void AWindowPaintingIntoASinkDoesNotKeepANodeRemovedBeforeItsNextFrame()
    {
        using var bitmap = new Bitmap(1, 1, [255, 0, 0, 255]);
        EditableColumn column = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => column = new EditableColumn());
        ui.Host.AttachSink(new KeepingNothingSink());
        ui.Host.InvalidatePaint();
        ui.Settle();

        WeakReference<Node> removed = AddDrawRemove(ui, column, bitmap);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(removed.TryGetTarget(out _), "a node removed from the window is not kept until the window paints again");

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference<Node> AddDrawRemove(Harness ui, EditableColumn column, Bitmap bitmap)
        {
            var node = new CustomBitmapNode(bitmap);
            column.Add(node);
            ui.Settle();
            column.Remove(node);
            return new WeakReference<Node>(node);
        }
    }

    [TestMethod]
    public void AWindowPaintingIntoASinkDoesNotKeepTheBitmapsItDrew()
    {
        var node = new CustomBitmapNode(null);
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => node);

        WeakReference<Bitmap> drawn = DrawOnce(ui, node);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(drawn.TryGetTarget(out _), "the window holds no bitmap it no longer draws");

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference<Bitmap> DrawOnce(Harness ui, CustomBitmapNode node)
        {
            var bitmap = new Bitmap(1, 1, [255, 0, 0, 255]);
            node.Bitmap = bitmap;
            ui.Settle();
            Assert.IsTrue(ui.Window.RecordingSink!.Describe(node).Contains("DrawImage", StringComparison.Ordinal));
            node.Bitmap = null;
            ui.Settle();
            return new WeakReference<Bitmap>(bitmap);
        }
    }

    private sealed class EditableColumn : Fuju.Layout
    {
        public void Add(Node child) => AddChild(child);

        public void Remove(Node child) => RemoveChildAt(IndexOfChild(child));

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            float y = 0;
            float maxW = 0;
            for (int i = 0; i < children.Count; i++)
            {
                Size s = children[i].Measure(new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity));
                children[i].Place(0, y);
                y += s.Height + 4;
                maxW = MathF.Max(maxW, s.Width);
            }

            return new Size(maxW, y);
        }
    }

    private sealed class ContentSwitchContainer : Fuju.Layout
    {
        private readonly Node _first;
        private readonly Node _second;
        private bool _showSecond;

        public ContentSwitchContainer(Node first, Node second)
        {
            _first = first;
            _second = second;
            AddChild(first);
            AddChild(second);
        }

        public bool ShowSecond
        {
            get => _showSecond;
            set
            {
                if (_showSecond == value)
                    return;
                _showSecond = value;
                InvalidateOwnPaint();
            }
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            children[0].Measure(constraints);
            children[0].Place(0, 0);
            children[1].Measure(constraints);
            children[1].Place(0, 0);
            return new Size(100, 40);
        }

        protected internal override void PaintChildren(PaintContext context) =>
            (_showSecond ? _second : _first).PaintTree(context);
    }

    /// <summary>Paints a mark under a node inside its content, wherever that node is.</summary>
    private sealed class MarkingNode : Fuju.Layout
    {
        private readonly Node _marked;
        private Color _color = Red;

        public MarkingNode(Node content, Node marked)
        {
            _marked = marked;
            AddChild(content);
        }

        public Color Color
        {
            get => _color;
            set
            {
                _color = value;
                InvalidateOwnPaint();
            }
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            children[0].Measure(constraints);
            children[0].Place(0, 0);
            return new Size(100, 20);
        }

        protected override void PaintContent(PaintContext context) =>
            context.FillRect(new Rect(_marked.BoundsInWindow.X - BoundsInWindow.X, 12, 10, 2), _color);
    }

    /// <summary>A sink that keeps no reference to what it is sent.</summary>
    private sealed class KeepingNothingSink : IPaintSink
    {
        /// <summary>The fill rule and number of coordinates of each layer of the paths clipped to.</summary>
        public List<(FillRule Rule, int Coordinates)> ClipLayers { get; } = [];

        /// <summary>Where the baseline and the ends of the linear gradient of each run filled with one are.</summary>
        public List<(Point Baseline, Point Start, Point End)> GradientRuns { get; } = [];

        public int MaxImageSize => 8192;

        public void BeginFrame(in PaintFrame frame) { }

        public void EndFrame() { }

        public void BeginNode(Node node, Point origin, Size size, bool contentChanged) { }

        public void EndNode() { }

        public bool RetainNode(Node node, Point origin) => true;

        public void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii) { }

        public void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow) { }

        public void DrawUnderline(Rect bounds, Color color, bool wavy) { }

        public void DrawGlyphs(in PaintGlyphRun run)
        {
            if (run.HasBrush)
                GradientRuns.Add((run.BaselineOrigin, run.Brush.GradientStart, run.Brush.GradientEnd));
        }

        public void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest) { }

        public void DrawPath(in PaintPath path, in PaintBrush brush) { }

        public void PushClip(Rect bounds, CornerRadii cornerRadii) { }

        public void PushClip(in PaintPath path)
        {
            for (int i = 0; i < path.LayerCount; i++)
            {
                PaintPath layer = path.GetLayer(i);
                ClipLayers.Add((layer.FillRule, layer.Coordinates.Length));
            }
        }

        public void PopClip() { }

        public void PushLayer(in PaintLayer layer) { }

        public void PopLayer() { }

        public void PushTransform(in PaintTransform transform) { }

        public void PopTransform() { }

        public void PlaceTextField(IPlatformNativeTextField field, Rect bounds) { }
    }

    /// <summary>A recording sink that does not retain the nodes in <see cref="Dropped"/>, as a sink that dropped them.</summary>
    private sealed class DroppingSink(RecordingPaintSink inner) : IPaintSink
    {
        public HashSet<Node> Dropped { get; } = [];

        /// <summary>The <c>contentChanged</c> each node was last begun with.</summary>
        public Dictionary<Node, bool> LastBegun { get; } = [];

        public int MaxImageSize => inner.MaxImageSize;

        public void BeginFrame(in PaintFrame frame) => inner.BeginFrame(frame);

        public void EndFrame() => inner.EndFrame();

        public void BeginNode(Node node, Point origin, Size size, bool contentChanged)
        {
            LastBegun[node] = contentChanged;
            inner.BeginNode(node, origin, size, contentChanged);
        }

        public void EndNode() => inner.EndNode();

        public bool RetainNode(Node node, Point origin) => !Dropped.Contains(node) && inner.RetainNode(node, origin);

        public void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii) =>
            inner.FillQuad(bounds, background, borderColor, borderWidths, cornerRadii);

        public void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow) => inner.DrawShadow(bounds, cornerRadii, shadow);

        public void DrawUnderline(Rect bounds, Color color, bool wavy) => inner.DrawUnderline(bounds, color, wavy);

        public void DrawGlyphs(in PaintGlyphRun run) => inner.DrawGlyphs(run);

        public void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest) =>
            inner.DrawImage(bitmap, source, bounds, cornerRadii, tint, nearest);

        public void DrawPath(in PaintPath path, in PaintBrush brush) => inner.DrawPath(path, brush);

        public void PushClip(Rect bounds, CornerRadii cornerRadii) => inner.PushClip(bounds, cornerRadii);

        public void PushClip(in PaintPath path) => inner.PushClip(path);

        public void PopClip() => inner.PopClip();

        public void PushLayer(in PaintLayer layer) => inner.PushLayer(layer);

        public void PopLayer() => inner.PopLayer();

        public void PushTransform(in PaintTransform transform) => inner.PushTransform(transform);

        public void PopTransform() => inner.PopTransform();

        public void PlaceTextField(IPlatformNativeTextField field, Rect bounds) => inner.PlaceTextField(field, bounds);
    }

    /// <summary>Draws an underline at a fraction of a pixel under its content.</summary>
    private sealed class UnderliningNode : Fuju.Layout
    {
        public UnderliningNode(Node content) => AddChild(content);

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            children[0].Measure(constraints);
            children[0].Place(0.8f, 0.8f);
            return new Size(20, 20);
        }

        protected override void PaintContent(PaintContext context) => context.DrawUnderline(0.3f, 16.9f, 10, 1, Green);
    }

    private sealed class ThrowingNode : Node
    {
        public bool Throws { get; set; }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(20, 20));

        protected override void PaintContent(PaintContext context)
        {
            if (Throws)
                throw new InvalidOperationException("Painting failed.");
            context.FillRect(new Rect(0, 0, 20, 20), Red);
        }
    }

    [TestMethod]
    public void PathClipsReachPaintSinkWithNormalizedPaintPathAndReplayCleanly()
    {
        var shape = new Signal<VectorPath>(VectorPath.Parse("M0 0 L40 20 L0 40 Z"));
        Node clipped = null!;

        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
        {
            clipped = Stack(Stack().Width(20).Height(20).Background(Red))
                .Width(40).Height(40)
                .Clip(() => Shapes.Path(shape.Value));
            return Column(Stack().Width(10).Height(10).Background(Blue), clipped).Padding(8);
        });

        RecordingPaintSink sink = ui.Window.RecordingSink!;
        string first = sink.Describe();
        StringAssert.Contains(first, "PushClipPath");
        StringAssert.Contains(first, "PopClip");
        StringAssert.Contains(first, "rule=NonZero");

        // Unchanged clipped node replays without repainting.

        // Changing ClipShape invalidates paint and sends the new path to the sink.
        shape.Value = VectorPath.Parse("M0 0 H40 V40 H0 Z", FillRule.EvenOdd);
        ui.Settle();
        string updated = sink.Describe();
        Assert.AreNotEqual(first, updated);
        StringAssert.Contains(updated, "rule=EvenOdd");
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    public void AClipToAPathOfSeveralLayersGivesTheSinkEachWithItsRule()
    {
        // Two overlapping squares, one even-odd: filled together by one rule, either overlap or hole would come out wrong.
        VectorPath under = VectorPath.Parse("M0 0H20V20H0Z");
        VectorPath over = VectorPath.Parse("M10 10H30V30H10ZM15 15H25V25H15Z", FillRule.EvenOdd);
        VectorPath color = new ColorPathBuilder().Add(under, VectorPaint.Solid(Red)).Add(over, VectorPaint.Solid(Blue)).ToPath();
        var shape = new Signal<VectorPath>(color);
        var sink = new KeepingNothingSink();
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
            Stack(Stack().Width(40).Height(40).Background(Red).Clip(() => Shapes.Path(shape.Value))).Padding(3));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(), "layers=2");
        ui.Host.AttachSink(sink);
        ui.Host.InvalidatePaint();
        ui.Settle();
        CollectionAssert.AreEqual(new[] { (FillRule.NonZero, 8), (FillRule.EvenOdd, 16) }, sink.ClipLayers);

        // One layer: the path itself.
        sink.ClipLayers.Clear();
        shape.Value = over;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { (FillRule.EvenOdd, 16) }, sink.ClipLayers);
    }

    private sealed class CustomBitmapNode(Bitmap? bitmap) : Node
    {
        public Bitmap? Bitmap
        {
            get => bitmap;
            set
            {
                bitmap = value;
                InvalidateOwnPaint();
            }
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(32, 32));

        protected override void PaintContent(PaintContext context)
        {
            if (bitmap is { IsDisposed: false })
                context.DrawImage(bitmap, new Rect(0, 0, 16, 16));
        }
    }
}
