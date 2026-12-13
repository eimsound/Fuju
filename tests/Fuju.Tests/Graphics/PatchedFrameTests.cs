using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Patched frames (PaintContext.Patch.cs): a frame that changes a few nodes paints those alone and writes what they paint
/// over the last scene, in place. The scene it leaves must be the one a full repaint builds, field for field; the damage it
/// reports must hold everything that changed, which a second tracker hashing the whole scene, as a full frame's does, checks
/// (no pixel is read); the frames after it must replay from it as from any scene; and a change it cannot patch must give a
/// full frame with nothing of the attempt left behind.
/// </summary>
[TestClass]
public sealed class PatchedFrameTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    /// <summary>Everything a renderer reads from a scene, copied.</summary>
    private sealed record Snapshot(Quad[] Quads, MonoSprite[] Sprites, PolySprite[] ColorSprites, ShadowPrimitive[] Shadows, Underline[] Underlines,
        LayerComposite[] Composites, ClipRect[] Clips, Batch[] Batches, LayerInfo[] Layers)
    {
        public static Snapshot Of(Scene scene) => new(scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(),
            scene.Shadows.ToArray(), scene.Underlines.ToArray(), scene.LayerComposites.ToArray(), scene.Clips.ToArray(), scene.Batches.ToArray(),
            scene.Layers.ToArray());

        public void AssertSameAs(Snapshot other, string what)
        {
            CollectionAssert.AreEqual(other.Quads, Quads, what + ": quads");
            CollectionAssert.AreEqual(other.Sprites, Sprites, what + ": sprites");
            CollectionAssert.AreEqual(other.ColorSprites, ColorSprites, what + ": colour sprites");
            CollectionAssert.AreEqual(other.Shadows, Shadows, what + ": shadows");
            CollectionAssert.AreEqual(other.Underlines, Underlines, what + ": underlines");
            CollectionAssert.AreEqual(other.Composites, Composites, what + ": composites");
            Assert.AreEqual(other.Clips.Length, Clips.Length, what + ": clips");
            for (int i = 0; i < Clips.Length; i++)
            {
                Assert.AreEqual(other.Clips[i].Bounds, Clips[i].Bounds, what + ": clip " + i);
                Assert.AreEqual(other.Clips[i].CornerRadii, Clips[i].CornerRadii, what + ": clip radii " + i);
                Assert.AreEqual(other.Clips[i].Transform, Clips[i].Transform, what + ": clip transform " + i);
                Assert.AreEqual(other.Clips[i], Clips[i], what + ": clip entry " + i);
            }

            CollectionAssert.AreEqual(other.Batches, Batches, what + ": batches");
            CollectionAssert.AreEqual(other.Layers, Layers, what + ": layers");
        }
    }

    /// <summary>The frame just rendered equals a full repaint at the same time, which it then renders.</summary>
    private static void AssertSameAsFullRepaint(Harness ui, string what = "")
    {
        Snapshot kept = Snapshot.Of(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        Snapshot.Of(ui.Scene).AssertSameAs(kept, what);
    }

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

    /// <summary>A column of rows, each a box with a label.</summary>
    private static (ColumnLayout Root, List<StackLayout> Boxes, List<TextNode> Labels) Grid(int rows, int columns)
    {
        var boxes = new List<StackLayout>();
        var labels = new List<TextNode>();
        ColumnLayout root = Column().Gap(2);
        for (int r = 0; r < rows; r++)
        {
            RowLayout row = Row().Gap(2);
            for (int c = 0; c < columns; c++)
            {
                TextNode label = Text("ab").Color(Blue);
                StackLayout box = Stack(label).Width(30).Height(20).Background(Red).CornerRadius(3);
                boxes.Add(box);
                labels.Add(label);
                row.Add(box);
            }

            root.Add(row);
        }

        return (root, boxes, labels);
    }

    private static Rect DeviceBounds(Harness ui, Node node)
    {
        Point o = Styling.StyleTestSupport.Origin(node);
        float s = ui.Host.Scale;
        return new Rect(o.X * s, o.Y * s, node.Size.Width * s, node.Size.Height * s);
    }

    /// <summary>Whether every damage rectangle of the last frame lies within a tile's reach of <paramref name="bounds"/>.</summary>
    private static bool DamageNear(Harness ui, Rect bounds)
    {
        int tile = 64;
        var reach = new Rect(MathF.Floor((bounds.X - 1) / tile) * tile, MathF.Floor((bounds.Y - 1) / tile) * tile, 0, 0);
        reach = new Rect(reach.X, reach.Y, MathF.Ceiling((bounds.Right + 1) / tile) * tile - reach.X, MathF.Ceiling((bounds.Bottom + 1) / tile) * tile - reach.Y);
        return ui.Renderer.LastDamage.Count > 0 &&
            ui.Renderer.LastDamage.All(r => r.X >= reach.X && r.Y >= reach.Y && r.Right <= reach.Right && r.Bottom <= reach.Bottom);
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
        var hidden = new PrimitivePaintTests.Canvas(200, 20, c => c.FillRect(new Rect(x, 0, 10 + x, 10), Green));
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

    /// <summary>
    /// Trees where layers, faded groups and blurs are everywhere: few frames can be patched,
    /// and every one must still be the full frame.
    /// </summary>
    [TestMethod]
    [DataRow(5, 1.5f)]
    public void RandomChangesAmongLayersPatchAsAFullFrameBuilds(int seed, float scale) =>
        RunRandomChanges(seed, scale, steps: 12, layered: true, null);

    /// <summary>Longer runs, in which nodes are turned, mirrored and turned back among the other changes.</summary>
    [TestMethod]
    [DataRow(11, 1f)]
    [DataRow(23, 1.25f)]
    public void RandomChangesWithTurnsPatchAsAFullFrameBuilds(int seed, float scale)
    {
        var changes = new List<string>();
        RunRandomChanges(seed, scale, steps: 40, layered: true, null, changes);
        Assert.IsTrue(changes.Exists(c => c.StartsWith("paint-time", StringComparison.Ordinal) && c.Contains("turn", StringComparison.Ordinal)),
            "a node was turned: " + string.Join(", ", changes));
    }

    private static int RunRandomChanges(int seed, float scale, int steps, bool layered, Dictionary<string, int>? refusals, List<string>? log = null)
    {
        var patchedWorld = new World(new Random(seed));
        var fullWorld = new World(new Random(seed));
        Board patchedRoot = null!, fullRoot = null!;
        using Harness patched = Harness.Open(() => patchedRoot = Build(patchedWorld, layered), 320, 240, scale);
        using Harness full = Harness.Open(() => fullRoot = Build(fullWorld, layered), 320, 240, scale);
        full.Host.PatchesFrames = false;
        var check = new DamageCheck(patched);

        int patchedSteps = 0;
        for (int step = 0; step < steps; step++)
        {
            string what = $"seed {seed} at {scale}, step {step}: ";
            int changes = 1 + patchedWorld.Random.Next(2);
            fullWorld.Random.Next(2);
            for (int c = 0; c < changes; c++)
            {
                string change = Mutate(patchedWorld, patchedRoot);
                Assert.AreEqual(change, Mutate(fullWorld, fullRoot));
                log?.Add(change);
                what += change + "; ";
            }

            int before = patched.Host.PatchedFrames;
            for (int frame = 0; patched.Window.FramePending; frame++)
            {
                Assert.IsLessThan(60, frame, what + "the window kept asking for frames");
                patched.Window.Frame();
                check.Frame(patched, what + "frame " + frame);
            }

            full.Settle();
            if (patched.Host.PatchedFrames > before)
                patchedSteps++;
            else if (refusals is not null)
            {
                string reason = patched.Host.PaintContext!.PatchRefusal ?? "no frame";
                refusals[reason] = refusals.GetValueOrDefault(reason) + 1;
            }

            Snapshot.Of(patched.Scene).AssertSameAs(Snapshot.Of(full.Scene), what);
        }

        return patchedSteps;
    }

    /// <summary>
    /// A random tree: layers everywhere, or one like an application's, larger and with few layers, of
    /// decorated boxes holding boxes and texts.
    /// </summary>
    private static Board Build(World world, bool layered)
    {
        var root = new Board(new Size(320, 240));
        for (int i = 0; i < 12; i++)
            root.Insert(i, layered ? world.Subtree(3) : AppSubtree(world, 3), world.Position(290, 210));
        return root;
    }

    private static Node AppSubtree(World world, int depth)
    {
        Random random = world.Random;
        if (depth <= 0 || random.Next(4) == 0)
        {
            return random.Next(3) == 0
                ? Stack().Width(4 + random.Next(30)).Height(4 + random.Next(20)).Background(world.Colour()).CornerRadius(random.Next(6))
                : Text(world.Words()).Color(world.Colour());
        }

        var board = new Board(new Size(30 + random.Next(120), 20 + random.Next(90)));
        if (random.Next(4) != 0)
            board.Background(world.Colour());
        if (random.Next(3) == 0)
            board.CornerRadius(random.Next(10));
        if (random.Next(4) == 0)
            board.Border(1 + random.Next(3), world.Colour());
        if (random.Next(6) == 0)
            board.Elevation(random.Next(2) == 0 ? FluentElevation.Card : FluentElevation.Flyout);
        if (random.Next(4) == 0)
            board.Clip();
        if (random.Next(30) == 0)
            board.Opacity(0.4f + 0.5f * random.NextSingle());
        int children = random.Next(5);
        for (int i = 0; i < children; i++)
            board.Insert(i, AppSubtree(world, depth - 1), world.Position(board.BoardSize.Width, board.BoardSize.Height));
        return board;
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
