using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Random trees of overlapping, translucent, shadowed, clipped and faded boxes and texts, changed at random frame after
/// frame. After each change the retained frame must equal a full repaint, field for field and pixel for pixel through
/// the software renderer; and the frame's draw orders must be valid: drawing the very same primitives in the order they
/// were painted (each placed against everything painted before it, the scene's own rule when filled directly) gives the
/// same pixels.
/// </summary>
[TestClass]
public sealed class RandomReplayTests
{
    public TestContext TestContext { get; set; } = null!;

    private const int Steps = 4;

    /// <summary>Children placed where they are told to be, over one another, and moved up by a scroll offset.</summary>
    internal sealed class Board : Fuju.Layout
    {
        private readonly List<Point> _at = [];
        private float _scroll;
        private Size _size;

        public Board(Size size) => _size = size;

        public int Count => _at.Count;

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

    internal sealed class World(Random random)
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
                board.BackdropBlur(2 + Random.Next(4));
        }

        /// <summary>One random change somewhere in the tree.</summary>
        public string Mutate(Board root)
        {
            var boards = new List<Board>();
            var nodes = new List<Node>();
            Collect(root, boards, nodes);
            Board board = boards[Random.Next(boards.Count)];
            Node node = nodes[Random.Next(nodes.Count)];
            switch (Random.Next(13))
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
                    board.BackdropBlur(board.BackdropBlurRadius > 0 ? 0 : 3);
                    return "backdrop blur";
                case 11:
                    board.Translate(Random.Next(-6, 7), Random.Next(2) == 0 ? Random.Next(-6, 7) : 0.5f);
                    return "translate";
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

    [TestMethod]
    [DataRow(1, 1f)]
    [DataRow(38, 1.5f)] // A clipped blur and text painted after it, below the clip, within the blur's reach.
    public void RandomChangesReplayAsARepaintAndInPaintOrder(int seed, float scale)
    {
        var world = new World(new Random(seed));
        Board root = null!;
        using Harness ui = Harness.Open(() =>
        {
            root = new Board(new Size(240, 180));
            for (int i = 0; i < 4; i++)
                root.Insert(i, world.Subtree(3), world.Position(220, 160));
            return root;
        }, 240, 180, scale);

        int replayedFrames = 0;
        for (int step = 0; step < Steps; step++)
        {
            string what = "seed " + seed + ", step " + step + ": ";
            int changes = 1 + world.Random.Next(3);
            for (int c = 0; c < changes; c++)
                what += world.Mutate(root) + "; ";
            ui.Settle();
            if (ui.Host.PaintContext!.ReplayedNodes > 0)
                replayedFrames++;
            AssertFrame(ui, what);
        }

        TestContext.WriteLine($"seed {seed}: {replayedFrames} of {Steps} frames replayed something");
        Assert.IsTrue(replayedFrames > Steps / 3, "the frames should mostly replay");
    }

    /// <summary>
    /// For a long run by hand: every seed FUJU_REPLAY_SEEDS names (such as <c>1-400</c> or <c>38,41</c>) at every scale
    /// FUJU_REPLAY_SCALES names (default <c>1,1.25,1.5,2</c>), reporting all that fail rather than the first.
    /// </summary>
    [TestMethod]
    public void SeedsNamedByTheEnvironment()
    {
        string? spec = Environment.GetEnvironmentVariable("FUJU_REPLAY_SEEDS");
        if (string.IsNullOrEmpty(spec))
        {
            Assert.Inconclusive("Set FUJU_REPLAY_SEEDS (such as 1-400) to run more seeds.");
            return;
        }

        var seeds = new List<int>();
        foreach (string part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] range = part.Split('-');
            int first = int.Parse(range[0], System.Globalization.CultureInfo.InvariantCulture);
            int last = range.Length > 1 ? int.Parse(range[1], System.Globalization.CultureInfo.InvariantCulture) : first;
            for (int s = first; s <= last; s++)
                seeds.Add(s);
        }

        float[] scales = (Environment.GetEnvironmentVariable("FUJU_REPLAY_SCALES") ?? "1,1.25,1.5,2")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var failures = new List<string>();
        foreach (int seed in seeds)
        {
            foreach (float scale in scales)
            {
                try
                {
                    RandomChangesReplayAsARepaintAndInPaintOrder(seed, scale);
                }
                catch (AssertFailedException e)
                {
                    failures.Add($"seed {seed} at {scale}: {e.Message}");
                }
            }
        }

        TestContext.WriteLine($"{seeds.Count * scales.Length} runs, {failures.Count} failed");
        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    /// <summary>The retained frame equals a full repaint, field for field and pixel for pixel, and is drawn in paint order.</summary>
    private static void AssertFrame(Harness ui, string what)
    {
        Scene retained = ui.Scene;
        Snapshot before = Snapshot.Of(retained);
        Image capture = ui.Renderer.Capture();
        byte[] retainedPixels = capture.Bytes;
        AssertPaintOrder(ui.Renderer, retained, retainedPixels, new PixelSize(capture.Width, capture.Height), what + "the retained frame");

        ui.Host.InvalidatePaint();
        ui.Window.FrameAtSameTime();
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + "the reference repaints everything");
        Snapshot.Of(ui.Scene).AssertSameAs(before, what);
        AssertSamePixels(ui.Renderer.Capture().Bytes, retainedPixels, what + "pixels");
    }

    /// <summary>
    /// Draws the scene's visible primitives again, in the order they were painted, into a scene filled directly (which
    /// orders each against everything before it), and compares the pixels.
    /// </summary>
    internal static void AssertPaintOrder(TestRenderer renderer, Scene scene, byte[] pixels, PixelSize size, string what)
    {
        var flat = new Scene();
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        for (int i = 1; i < clips.Length; i++)
            flat.AddClip(clips[i]);
        var dissolves = new Stack<int>();
        for (int i = 0; i < scene.OpCount; i++)
        {
            // A layer drawn without an offscreen pass is drawn here through one, which it must look like.
            while (dissolves.Count > 0 && dissolves.Peek() == i)
            {
                dissolves.Pop();
                flat.PopLayer();
            }

            uint op = scene.OpAt(i);
            if (Scene.KindOf(op) == Scene.OpDissolve)
            {
                (int end, float opacity) = scene.RecordedDissolve(op);
                flat.PushLayer(new LayerOptions { Opacity = opacity });
                dissolves.Push(end);
                continue;
            }

            if ((op & Scene.CulledBit) != 0 && Scene.KindOf(op) < 5)
                continue;
            switch (Scene.KindOf(op))
            {
                case (int)PrimitiveKind.Quad: flat.Add(scene.RecordedQuad(op)); break;
                case (int)PrimitiveKind.MonoSprite: flat.Add(scene.RecordedMonoSprite(op)); break;
                case (int)PrimitiveKind.Shadow: flat.Add(scene.RecordedShadow(op)); break;
                case (int)PrimitiveKind.Underline: flat.Add(scene.RecordedUnderline(op)); break;
                case (int)PrimitiveKind.PolySprite: flat.Add(scene.RecordedPolySprite(op)); break;
                case Scene.OpLayerPush: flat.PushLayer(scene.RecordedLayer(op)); break;
                case Scene.OpLayerPop: flat.PopLayer(); break;
            }
        }

        while (dissolves.Count > 0)
        {
            dissolves.Pop();
            flat.PopLayer();
        }

        flat.Finish();
        byte[] reference = new byte[pixels.Length];
        renderer.RenderToPixels(flat, size, renderer.LastClear, reference); // The same software renderer, with the window's textures.
        // Two levels: a faded group drawn through its own alpha is quantised once, the reference's layer twice (into its
        // 8-bit target, then at the composite), which the software renderer rounds apart by up to two levels.
        AssertSamePixels(reference, pixels, what + ": drawn in paint order", tolerance: 2);
    }

    private static void AssertSamePixels(byte[] expected, byte[] actual, string what, int tolerance = 0)
    {
        if (tolerance > 0 && expected.Length == actual.Length)
        {
            for (int i = 0; i < expected.Length; i++)
            {
                if (Math.Abs(expected[i] - actual[i]) > tolerance)
                    Assert.Fail($"{what}: the pixels differ by more than {tolerance}, first at byte {i} of {expected.Length}: {expected[i]} against {actual[i]}");
            }

            return;
        }

        int first = expected.AsSpan().CommonPrefixLength(actual);
        if (first < expected.Length || expected.Length != actual.Length)
            Assert.Fail($"{what}: the pixels differ, first at byte {first} of {expected.Length}");
    }

    /// <summary>Everything a renderer reads from a scene, copied.</summary>
    private sealed record Snapshot(Quad[] Quads, MonoSprite[] Sprites, PolySprite[] ColorSprites, ShadowPrimitive[] Shadows, Underline[] Underlines,
        LayerComposite[] Composites, Rect[] Clips, Batch[] Batches, LayerInfo[] Layers)
    {
        public static Snapshot Of(Scene scene) => new(scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(),
            scene.Shadows.ToArray(), scene.Underlines.ToArray(), scene.LayerComposites.ToArray(),
            scene.Clips.ToArray().Select(c => c.Bounds).ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray());

        private static string Difference<T>(T[] retained, T[] full)
        {
            for (int i = 0; i < Math.Min(retained.Length, full.Length); i++)
            {
                if (!EqualityComparer<T>.Default.Equals(retained[i], full[i]))
                    return $" (count {retained.Length} vs {full.Length}; at {i}: retained {Describe(retained[i])} full {Describe(full[i])})";
            }

            return $" (count {retained.Length} vs {full.Length})";
        }

        private static string Describe<T>(T item) => item switch
        {
            Quad q => $"order {q.Order} clip {q.Clip} bounds {q.Bounds.X},{q.Bounds.Y},{q.Bounds.Width},{q.Bounds.Height} colour {q.Background.R:0.##},{q.Background.G:0.##},{q.Background.B:0.##},{q.Background.A:0.##} border {q.BorderWidths.Left}",
            ShadowPrimitive h => $"order {h.Order} clip {h.Clip} bounds {h.Bounds} shape {h.ShapeBounds.X:R},{h.ShapeBounds.Y:R},{h.ShapeBounds.Width:R},{h.ShapeBounds.Height:R} sigma {h.Sigma:R}",
            _ => item!.ToString()!,
        };

        public void AssertSameAs(Snapshot other, string what)
        {
            CollectionAssert.AreEqual(other.Quads, Quads, what + "quads" + Difference(other.Quads, Quads));
            CollectionAssert.AreEqual(other.Sprites, Sprites, what + "sprites");
            CollectionAssert.AreEqual(other.ColorSprites, ColorSprites, what + "colour sprites");
            CollectionAssert.AreEqual(other.Shadows, Shadows, what + "shadows" + Difference(other.Shadows, Shadows));
            CollectionAssert.AreEqual(other.Underlines, Underlines, what + "underlines");
            CollectionAssert.AreEqual(other.Composites, Composites, what + "composites");
            CollectionAssert.AreEqual(other.Clips, Clips, what + "clips");
            CollectionAssert.AreEqual(other.Batches, Batches, what + "batches");
            CollectionAssert.AreEqual(other.Layers, Layers, what + "layers: retained " + string.Join("; ", other.Layers.Select(l => $"p{l.Parent} c{l.Composite} b{l.BatchStart}+{l.BatchCount}")) + " full " + string.Join("; ", Layers.Select(l => $"p{l.Parent} c{l.Composite} b{l.BatchStart}+{l.BatchCount}")) + " composites retained " + other.Composites.Length + " full " + Composites.Length + " quads " + other.Quads.Length + "/" + Quads.Length);
        }
    }
}
