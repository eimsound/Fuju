using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Graphics.FrameTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// A patched frame paints only the changed nodes and writes what they paint over the last scene in place. The result must
/// match a full repaint field for field and support replay on later frames. A second tracker hashes the whole scene to check
/// that the reported damage covers every change. The gradient test also checks that the presented frame shows the swapped
/// colours. A change that cannot be patched must give a full frame with nothing of the attempt left behind.
/// </summary>
[TestClass]
public sealed class PatchedFrameTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    /// <summary>
    /// A tracker of its own that hashes the window's whole scene after every frame, as a full frame's tracker does, knowing
    /// nothing of how the frame was made: whatever it finds changed must lie inside the damage the frame reported. It does
    /// not see texels written in place (a turning ring's mask), which the window's tracker reports on its own.
    /// </summary>
    private sealed class DamageCheck
    {
        private readonly DamageTracker _reference = new();

        /// <summary>Starts from the frame just rendered.</summary>
        public DamageCheck(Harness ui) => _reference.Compute(ui.Scene, ui.Window.PixelSize, ui.Renderer.LastClear);

        /// <summary>Checks the frame just rendered.</summary>
        public void Frame(Harness ui, string what)
        {
            DamageKind kind = _reference.Compute(ui.Scene, ui.Window.PixelSize, ui.Renderer.LastClear);
            if (kind != DamageKind.Partial || !ui.Renderer.LastFrameWasPartial)
                return; // Nothing changed, or the frame was drawn whole.
            IReadOnlyList<PixelRect> reported = ui.Renderer.LastDamage;
            foreach (PixelRect changed in _reference.Rects)
            {
                for (int y = changed.Y; y < changed.Bottom; y += DamageTracker.TileSize)
                {
                    for (int x = changed.X; x < changed.Right; x += DamageTracker.TileSize)
                    {
                        if (!reported.Any(r => x >= r.X && x < r.Right && y >= r.Y && y < r.Bottom))
                            Assert.Fail($"{what}: the tile at ({x}, {y}) changed outside the damage {string.Join(" ", reported)}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void AChangeDeepInTheTreeIsPatchedAndSoAreTheFramesAfterIt()
    {
        (ColumnLayout root, List<StackLayout> boxes, List<TextNode> labels) = Grid(3, 3);
        using var ui = Harness.Open(() => root);
        int patched = ui.Host.PatchedFrames;

        labels[4].Color(Green);
        ui.Settle();
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames);
        Assert.AreEqual(1, ui.Host.PaintContext!.PaintedNodes, "the label alone");

        // Two changes in one frame, in different rows, and again: every frame patched, and each the frame a full one would be.
        labels[0].Color(Red);
        boxes[8].Background(Blue);
        ui.Settle();
        Assert.AreEqual(patched + 2, ui.Host.PatchedFrames);
        Assert.AreEqual(2, ui.Host.PaintContext.PatchedNodes);
        labels[0].Color(Green);
        ui.Settle();
        Assert.AreEqual(patched + 3, ui.Host.PatchedFrames);
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    public void AScenesChangesAreThePartsWrittenSinceTheVersionAsked()
    {
        (ColumnLayout root, List<StackLayout> boxes, _) = Grid(10, 20);
        using var ui = Harness.Open(() => root);
        ui.Host.InvalidatePaint();
        ui.Settle();
        Scene scene = ui.Scene;
        int count = scene.Quads.Length;
        long first = scene.Version;
        Assert.IsTrue(scene.GetChanges(first, PrimitiveKind.Quad).IsEmpty);
        CollectionAssert.AreEqual(new[] { (0, count) }, Ranges(scene.GetChanges(0, PrimitiveKind.Quad)), "a buffer that holds nothing");

        boxes[0].Background(Blue);
        ui.Settle();
        Assert.AreSame(scene, ui.Scene);
        long second = scene.Version;
        (int Start, int Count)[] one = Ranges(scene.GetChanges(first, PrimitiveKind.Quad));
        Assert.HasCount(1, one);
        Assert.IsLessThan(count / 10, one[0].Count);

        // The buffer behind by two frames needs what both wrote; the one behind by one, only the last.
        boxes[199].Background(Green);
        ui.Settle();
        Assert.HasCount(2, Ranges(scene.GetChanges(first, PrimitiveKind.Quad)));
        (int Start, int Count)[] last = Ranges(scene.GetChanges(second, PrimitiveKind.Quad));
        Assert.HasCount(1, last);
        Assert.AreEqual(count, last[0].Start + last[0].Count, "the last box is the last quad");

        // Further behind than the scene remembers: all of it.
        for (int i = 0; i < 20; i++)
        {
            boxes[1].Background(i % 2 == 0 ? Red : Blue);
            ui.Settle();
        }

        CollectionAssert.AreEqual(new[] { (0, count) }, Ranges(scene.GetChanges(first, PrimitiveKind.Quad)));

        static (int Start, int Count)[] Ranges(SceneRanges ranges)
        {
            var list = new List<(int, int)>();
            foreach ((int Start, int Count) range in ranges)
                list.Add(range);
            return [.. list];
        }
    }

    [TestMethod]
    public void AChangeBesideATurnedNodeOrInsideAScaledOneIsPatchedAndOneOfTheTurnedNodePaintsAFullFrame()
    {
        // A turned square and a box the Scale modifier shrinks, each a transform of the scene's with clip entries of its own.
        (ColumnLayout root, List<StackLayout> boxes, List<TextNode> labels) = Grid(3, 3);
        TextNode scaledLabel = Text("cd").Color(Blue);
        var turned = new TurnedSquare(Red, 30);
        root.Add(Row(turned, Stack(scaledLabel).Width(30).Height(20).Background(Green).Scale(0.75f)));
        using var ui = Harness.Open(() => root);
        Assert.IsTrue(ui.Scene.Clips.ToArray().Any(c => !c.Transform.IsScaleTranslate), "the square is turned");
        var check = new DamageCheck(ui);
        int patched = ui.Host.PatchedFrames;

        labels[4].Color(Green);
        ui.Settle();
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames, "a change outside them: " + ui.Host.PaintContext!.PatchRefusal);
        check.Frame(ui, "outside");
        AssertSameAsFullRepaint(ui, "outside");

        // A settled scale is painted at its value, in the target's pixels: what it holds patches as anything else does.
        patched = ui.Host.PatchedFrames;
        scaledLabel.Color(Red);
        ui.Settle();
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames, "a change inside the scaled box: " + ui.Host.PaintContext!.PatchRefusal);
        check.Frame(ui, "inside the scaled box");
        AssertSameAsFullRepaint(ui, "inside the scaled box");

        // What a turn holds is painted in its own coordinates and drawn through it, with clip entries of its own outside
        // the ranges a patch writes: a change there paints a full frame.
        patched = ui.Host.PatchedFrames;
        turned.Color = Blue;
        ui.Settle();
        Assert.AreEqual(patched, ui.Host.PatchedFrames, "a change of the turned square");
        AssertSameAsFullRepaint(ui, "the turned square");

        boxes[0].Background(Blue);
        ui.Settle();
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames, "a change outside them again");
        AssertSameAsFullRepaint(ui, "outside again");
    }

    /// <summary>A square painted turned about its centre.</summary>
    private sealed class TurnedSquare(Color color, float degrees) : Node
    {
        private Color _color = color;

        public Color Color
        {
            get => _color;
            set
            {
                _color = value;
                InvalidatePaint();
            }
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(20, 20));

        protected override void PaintContent(PaintContext context)
        {
            PaintContext.TransformState saved = context.PushTransform(AffineTransform.CreateRotationDegrees(degrees, new Point(10, 10)));
            context.FillRect(new Rect(3, 3, 14, 14), _color);
            context.PopTransform(saved);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SwappingCoincidentGradientStopsDamagesThePathAndSwapsThePresentedColours(bool patch)
    {
        GradientStop[] stops = [new(0.5f, Red), new(0.5f, Blue)];
        var canvas = new TestCanvas(64, 48, c => c.FillRect(new Rect(8, 8, 40, 24),
            PaintBrush.LinearGradient(new Point(8, 8), new Point(48, 8), stops)));
        (ColumnLayout grid, _, _) = Grid(3, 3); // The canvas is a small enough share of the scene to patch.
        using var ui = Harness.Open(() => Column(canvas, grid));
        ui.Host.PatchesFrames = patch;
        ui.Renderer.KeepsPresentedFrame = true;

        canvas.Repaint();
        ui.Settle();
        Assert.AreEqual(DamageKind.None, ui.Host.Damage.LastKind);
        Image before = ui.Renderer.CapturePresented();
        Assert.AreNotEqual(before[18, 20], before[38, 20], "opposite sides of the edge at x = 28");
        ulong id = ui.Scene.PathFillIds[0];
        int patched = ui.Host.PatchedFrames;

        (stops[0], stops[1]) = (stops[1], stops[0]);
        canvas.Repaint();
        ui.Settle();

        Assert.AreEqual(patched + (patch ? 1 : 0), ui.Host.PatchedFrames);
        Assert.AreNotEqual(id, ui.Scene.PathFillIds[0]);
        CollectionAssert.AreEqual(stops, PathContent.Of(ui.Scene)[0].Stops);
        Assert.AreEqual(DamageKind.Partial, ui.Host.Damage.LastKind);
        Assert.IsTrue(ui.Renderer.LastDamage.Any(r => r.Contains(new PixelRect(8, 8, 40, 24))));
        Image after = ui.Renderer.CapturePresented();
        Assert.AreEqual(before[38, 20], after[18, 20]);
        Assert.AreEqual(before[18, 20], after[38, 20]);
    }

    [TestMethod]
    public void APatchedFrameDamagesWhatAFullFrameWould()
    {
        (ColumnLayout patchedRoot, List<StackLayout> patchedBoxes, List<TextNode> patchedLabels) = Grid(5, 6);
        (ColumnLayout fullRoot, List<StackLayout> fullBoxes, List<TextNode> fullLabels) = Grid(5, 6);
        using var patched = Harness.Open(() => patchedRoot, 500, 400);
        using var full = Harness.Open(() => fullRoot, 500, 400);
        full.Host.PatchesFrames = false;

        var random = new Random(7);
        for (int step = 0; step < 12; step++)
        {
            int i = random.Next(patchedBoxes.Count);
            Color colour = new(random.NextSingle(), random.NextSingle(), random.NextSingle(), 1);
            if (random.Next(2) == 0)
            {
                patchedBoxes[i].Background(colour);
                fullBoxes[i].Background(colour);
            }
            else
            {
                patchedLabels[i].Color(colour);
                fullLabels[i].Color(colour);
            }

            int before = patched.Host.PatchedFrames;
            patched.Settle();
            full.Settle();
            Assert.AreEqual(before + 1, patched.Host.PatchedFrames, "step " + step);
            CollectionAssert.AreEqual(full.Renderer.LastDamage.ToArray(), patched.Renderer.LastDamage.ToArray(), "step " + step);
            Snapshot.Of(patched.Scene).AssertSameAs(Snapshot.Of(full.Scene), "step " + step);
        }
    }

    [TestMethod]
    public void AnAnimationScrolledOutOfSightIsLeftForAFullFrameAndTheRestIsPatched()
    {
        // A canvas scrolled out of its viewport paints again every frame, what it places moving: nothing of it is seen, so it
        // is left marked while the frame is patched, and shows what it paints now once it scrolls into sight.
        float x = 0;
        var hidden = new TestCanvas(200, 20, c => c.FillRect(new Rect(x, 0, 10 + x, 10), Green));
        var scroll = new RetainedPaintTests.ScrollBox();
        scroll.Add(Column(Stack().Width(100).Height(300).Background(Blue), hidden));
        StackLayout box = Stack().Width(40).Height(20).Background(Red);
        (ColumnLayout grid, _, _) = Grid(6, 6);
        using var ui = Harness.Open(() => Column(box, scroll.Width(200).Height(100).Clip(), grid), 600, 600);
        int patched = ui.Host.PatchedFrames;

        for (int step = 1; step <= 4; step++)
        {
            x = step * 7;
            hidden.Repaint();
            box.Background(step % 2 == 0 ? Red : Blue);
            ui.Settle();
            Assert.AreEqual(patched + step, ui.Host.PatchedFrames, "step " + step + ": " + ui.Host.PaintContext!.PatchRefusal);
            Assert.AreEqual(1, ui.Host.PaintContext!.PatchedNodes, "the box; the canvas is left for later");
            Assert.IsTrue(hidden.NeedsPaint, "and stays marked");
        }

        Snapshot kept = Snapshot.Of(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime());
        Snapshot.Of(ui.Scene).AssertSameAs(kept, "what is seen is a full frame's");

        scroll.Offset = 250; // Into sight, in a frame that replays from the patched scenes' records.
        ui.Settle();
        AssertSameAsFullRepaint(ui, "scrolled");
        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == Green && q.Bounds.Width == 10 + 28), "what it paints now");
    }

    [TestMethod]
    public void AnAttemptThatFailsLeavesNothingBehind()
    {
        (ColumnLayout root, List<StackLayout> boxes, List<TextNode> labels) = Grid(3, 3);
        using var ui = Harness.Open(() => root);
        int patched = ui.Host.PatchedFrames, rendered = ui.Host.RenderedFrames;

        // The box paints again, with its label replayed into the attempt, but now with a shadow: another shape.
        boxes[4].Elevation(FluentElevation.Card);
        ui.Settle();
        Assert.AreEqual(patched, ui.Host.PatchedFrames, "a full frame");
        Assert.AreEqual(rendered + 1, ui.Host.RenderedFrames);

        // The full frame replayed what the attempt had touched as if it had never been made, and later frames patch.
        labels[4].Color(Green);
        boxes[0].Background(Blue);
        ui.Settle();
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames);
        labels[3].Content = "abc"; // A full frame replaying from the patched scene.
        ui.Settle();
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames);
        AssertSameAsFullRepaint(ui, "after a failed attempt");
    }

    [TestMethod]
    public void DetachedPaintAtOriginRefusesPatchAndRepaintsDirtyChild()
    {
        StackLayout outer = null!;
        StackLayout inner = null!;
        using var ui = Harness.Open(
            () => Column(
                outer = Stack(
                    inner = Stack().Width(40).Height(20).Background(Red)).Width(60).Height(40)),
            200, 120);

        Assert.AreEqual(default, outer.Position, "The child sits at the origin so detached paint does not mark the parent LaidOut.");
        Fuju.Input.DragImageRenderer.Render(outer, ui.Host, default);

        inner.Background(Blue);
        ui.Settle();

        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == Blue));
        Assert.IsFalse(ui.Scene.Quads.ToArray().Any(q => q.Background == Red));
        AssertSameAsFullRepaint(ui, "after detached paint at origin");
    }

    // ---- Random ----

    [TestMethod]
    [DataRow(11, 1f)]
    [DataRow(23, 1.25f)]
    public void RandomChangesWithTurnsPatchAsAFullFrameBuilds(int seed, float scale)
    {
        var patchedWorld = new World(new Random(seed));
        var fullWorld = new World(new Random(seed));
        Board patchedRoot = null!, fullRoot = null!;
        using Harness patched = Harness.Open(() => patchedRoot = Build(patchedWorld), 320, 240, scale);
        using Harness full = Harness.Open(() => fullRoot = Build(fullWorld), 320, 240, scale);
        full.Host.PatchesFrames = false;
        var check = new DamageCheck(patched);
        // As a renderer with three frames in flight keeps the scene's arrays: a copy each, written in turn.
        SceneCopy[] copies = [new(), new(), new()];
        int frames = 0;

        bool turned = false;
        for (int step = 0; step < 40; step++)
        {
            string what = $"seed {seed} at {scale}, step {step}: ";
            int changes = 1 + patchedWorld.Random.Next(2);
            fullWorld.Random.Next(2);
            for (int c = 0; c < changes; c++)
            {
                string change = Mutate(patchedWorld, patchedRoot);
                Assert.AreEqual(change, Mutate(fullWorld, fullRoot));
                turned |= change.StartsWith("paint-time", StringComparison.Ordinal) && change.Contains("turn", StringComparison.Ordinal);
                what += change + "; ";
            }

            for (int frame = 0; patched.Window.FramePending; frame++)
            {
                Assert.IsLessThan(60, frame, what + "the window kept asking for frames");
                patched.Window.Frame();
                check.Frame(patched, what + "frame " + frame);
                copies[frames++ % copies.Length].Update(patched.Scene, what + "frame " + frame);
            }

            full.Settle();
            Snapshot.Of(patched.Scene).AssertSameAs(Snapshot.Of(full.Scene), what);
        }

        Assert.IsTrue(turned, "at least one change must turn a node");
    }

    /// <summary>A renderer's copy of a scene's arrays, brought up to date by the ranges the scene tells.</summary>
    private sealed class SceneCopy
    {
        private readonly byte[][] _arrays = new byte[8][];
        private long _version;

        public void Update(Scene scene, string what)
        {
            Copy(0, scene.Quads, scene.GetChanges(_version, PrimitiveKind.Quad), what + ": quads");
            Copy(1, scene.MonoSprites, scene.GetChanges(_version, PrimitiveKind.MonoSprite), what + ": sprites");
            Copy(2, scene.Shadows, scene.GetChanges(_version, PrimitiveKind.Shadow), what + ": shadows");
            Copy(3, scene.Underlines, scene.GetChanges(_version, PrimitiveKind.Underline), what + ": underlines");
            Copy(4, scene.PolySprites, scene.GetChanges(_version, PrimitiveKind.PolySprite), what + ": colour sprites");
            Copy(5, scene.LayerComposites, scene.GetChanges(_version, PrimitiveKind.Layer), what + ": composites");
            Copy(6, scene.PathFills, scene.GetChanges(_version, PrimitiveKind.Path), what + ": paths");
            Copy(7, scene.Clips, scene.GetClipChanges(_version), what + ": clips");
            _version = scene.Version;
        }

        private void Copy<T>(int array, ReadOnlySpan<T> items, SceneRanges ranges, string what)
            where T : unmanaged
        {
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(items);
            int stride = Unsafe.SizeOf<T>();
            if (_arrays[array]?.Length != bytes.Length)
                _arrays[array] = new byte[bytes.Length];
            foreach ((int start, int count) in ranges)
                bytes.Slice(start * stride, count * stride).CopyTo(_arrays[array].AsSpan(start * stride));
            Assert.IsTrue(bytes.SequenceEqual(_arrays[array]), what);
        }
    }

    private static Board Build(World world)
    {
        var root = new Board(new Size(320, 240));
        for (int i = 0; i < 12; i++)
            root.Insert(i, world.Subtree(3), world.Position(290, 210));
        return root;
    }

    /// <summary>A random change: mostly a colour (what patched frames take), now and then any change of the tree.</summary>
    private static string Mutate(World world, Board root)
    {
        var nodes = new List<Node>();
        Collect(root, nodes);
        Node node = nodes[1 + world.Random.Next(nodes.Count - 1)];
        int pick = world.Random.Next(10);
        if (pick < 7)
        {
            switch (node)
            {
                case TextNode text:
                    text.Color(world.Colour());
                    return "text colour";
                case Board board when pick == 6:
                    board.Border(1 + world.Random.Next(3), world.Colour());
                    return "border";
                case Board board:
                    board.Background(world.Colour());
                    return "background";
                case StackLayout box:
                    box.Background(world.Colour());
                    return "background";
                default:
                    return "nothing";
            }
        }

        if (pick == 7 && node is TextNode words)
        {
            words.Content = world.Words();
            return "text";
        }

        return world.Mutate(root);

        static void Collect(Node node, List<Node> nodes)
        {
            nodes.Add(node);
            foreach (Node child in node.Children)
                Collect(child, nodes);
        }
    }

    /// <summary>Children placed where they are told to be, over one another, and moved up by a scroll offset.</summary>
    private sealed class Board : Fuju.Layout
    {
        private readonly List<Point> _at = [];
        private float _scroll;
        private float _blurRadius;
        private Size _size;

        public Board(Size size) => _size = size;

        public int Count => _at.Count;

        public float BlurRadius
        {
            get => _blurRadius;
            set
            {
                value = MathF.Max(0, value);
                if (value == _blurRadius)
                    return;
                _blurRadius = value;
                InvalidatePaint();
            }
        }

        public float ScrollOffset
        {
            get => _scroll;
            set
            {
                _scroll = value;
                InvalidateLayout();
            }
        }

        public Size BoardSize
        {
            get => _size;
            set
            {
                _size = value;
                InvalidateLayout();
            }
        }

        public void Insert(int index, Node child, Point at)
        {
            _at.Insert(index, at);
            InsertChild(index, child);
        }

        public void RemoveAt(int index)
        {
            _at.RemoveAt(index);
            RemoveChildAt(index);
        }

        public void Move(int index, Point at)
        {
            _at[index] = at;
            InvalidateLayout();
        }

        public Point At(int index) => _at[index];

        protected override void PaintContent(PaintContext context)
        {
            if (_blurRadius > 0)
            {
                context.PushLayer(new Rect(0, 0, _size.Width, _size.Height), CornerRadii,
                    EffectPass.Blur(_blurRadius, EffectSource.Backdrop));
                context.PopLayer();
            }
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            for (int i = 0; i < children.Count; i++)
            {
                children[i].Measure(new Constraints(0, float.PositiveInfinity, 0, float.PositiveInfinity));
                children[i].Place(_at[i].X, _at[i].Y - _scroll);
            }

            return constraints.Constrain(_size);
        }
    }

    private sealed class World(Random random)
    {
        public Random Random { get; } = random;

        public Color Colour() => new(Random.NextSingle(), Random.NextSingle(), Random.NextSingle(), Random.Next(3) == 0 ? 1 : 0.3f + 0.6f * Random.NextSingle());

        /// <summary>A position on whole pixels, or now and then on half and odd fractions of one.</summary>
        public Point Position(float width, float height) => new(Coordinate(width), Coordinate(height));

        private float Coordinate(float extent) => Random.Next(4) switch
        {
            0 => MathF.Round(Random.NextSingle() * extent) + 0.5f,
            1 => Random.NextSingle() * extent,
            _ => MathF.Round(Random.NextSingle() * extent),
        };

        public Node Subtree(int depth)
        {
            if (depth <= 0 || Random.Next(4) == 0)
                return Text(Words()).Color(Colour());
            if (Random.Next(5) == 0)
            {
                // A faded group of leaves that overlap nothing: drawn through their own alpha, not a layer.
                var group = new Board(new Size(200, 24));
                for (int i = 0; i < 3; i++)
                    group.Insert(i, Random.Next(2) == 0 ? Text(Words()).Color(Colour()) : Stack().Width(12).Height(12).Background(Colour()), new Point(i * 70, Random.Next(6)));
                group.Opacity(0.3f + 0.6f * Random.NextSingle());
                return group;
            }

            var board = new Board(new Size(30 + Random.Next(120), 20 + Random.Next(90)));
            Decorate(board);
            int children = Random.Next(5);
            for (int i = 0; i < children; i++)
                board.Insert(i, Subtree(depth - 1), Position(board.BoardSize.Width, board.BoardSize.Height));
            return board;
        }

        public string Words() => Random.Next(4) switch
        {
            0 => "ab",
            1 => "Hello",
            2 => "overlap me",
            _ => "x",
        };

        private void Decorate(Board board)
        {
            if (Random.Next(4) != 0)
                board.Background(Colour());
            if (Random.Next(3) == 0)
                board.CornerRadius(Random.Next(10));
            if (Random.Next(4) == 0)
                board.Border(1 + Random.Next(3), Colour());
            if (Random.Next(4) == 0)
                board.Elevation(Random.Next(2) == 0 ? FluentElevation.Card : FluentElevation.Flyout);
            if (Random.Next(5) == 0)
                board.Opacity(0.4f + 0.5f * Random.NextSingle());
            if (Random.Next(4) == 0)
                board.Clip();
            if (Random.Next(12) == 0)
                board.BlurRadius = 2 + Random.Next(4);
        }

        /// <summary>One random change somewhere in the tree.</summary>
        public string Mutate(Board root)
        {
            var boards = new List<Board>();
            var nodes = new List<Node>();
            Collect(root, boards, nodes);
            Board board = boards[Random.Next(boards.Count)];
            Node node = nodes[Random.Next(nodes.Count)];
            switch (Random.Next(14))
            {
                case 0:
                    board.Background(Colour());
                    return "background";
                case 1 when board.Count > 0:
                {
                    int i = Random.Next(board.Count);
                    Point p = board.At(i);
                    board.Move(i, Random.Next(2) == 0 ? new Point(p.X + Random.Next(-8, 9), p.Y + Random.Next(-8, 9)) : Position(board.BoardSize.Width, board.BoardSize.Height));
                    return "move a child";
                }
                case 2 when node != root:
                    node.Visible(!node.IsVisible);
                    return "show or hide";
                case 3:
                    board.Opacity(board.GroupOpacity < 1 ? 1 : 0.3f + 0.6f * Random.NextSingle());
                    return "opacity";
                case 4:
                    board.ScrollOffset = Random.Next(3) == 0 ? board.ScrollOffset + 0.5f : board.ScrollOffset + Random.Next(-20, 21);
                    return "scroll";
                case 5:
                    board.ClipsContent = !board.ClipsContent;
                    return "clip";
                case 6 when nodes.Count < 40:
                    board.Insert(Random.Next(board.Count + 1), Subtree(2), Position(board.BoardSize.Width, board.BoardSize.Height));
                    return "add";
                case 7 when board.Count > 0:
                    board.RemoveAt(Random.Next(board.Count));
                    return "remove";
                case 8:
                    board.BoardSize = new Size(Math.Max(4, board.BoardSize.Width + Random.Next(-30, 31)), Math.Max(4, board.BoardSize.Height + Random.Next(-30, 31)));
                    return "resize (clips grow, shrink, vanish)";
                case 9 when board != root:
                    board.Scale(Random.Next(3) == 0 ? 1 : 0.75f + 0.5f * Random.NextSingle());
                    return "paint-time scale";
                case 10:
                    board.BlurRadius = board.BlurRadius > 0 ? 0 : 3;
                    return "backdrop blur";
                case 11:
                    board.Translate(Random.Next(-6, 7), Random.Next(2) == 0 ? Random.Next(-6, 7) : 0.5f);
                    return "translate";
                case 12 when board != root:
                    switch (Random.Next(4))
                    {
                        case 0:
                            board.Rotate(0);
                            return "paint-time turn ended";
                        case 1:
                            board.Rotate(90 * Random.Next(1, 4));
                            return "paint-time quarter turn";
                        case 2:
                            board.Scale(-1, 1);
                            return "paint-time mirror";
                        default:
                            board.Rotate(Random.Next(-40, 41));
                            return "paint-time turn";
                    }
                default:
                    board.Elevation(Random.Next(2) == 0 ? FluentElevation.Card : FluentElevation.Tooltip);
                    return "elevation";
            }
        }

        private static void Collect(Node node, List<Board> boards, List<Node> nodes)
        {
            nodes.Add(node);
            if (node is Board board)
                boards.Add(board);
            foreach (Node child in node.Children)
                Collect(child, boards, nodes);
        }
    }
}
