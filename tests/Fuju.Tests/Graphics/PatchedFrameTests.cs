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
    [DataRow(1f)]
    [DataRow(2f)]
    public void AColourChangeIsPaintedAloneAndWrittenInPlace(float scale)
    {
        (ColumnLayout root, List<StackLayout> boxes, _) = Grid(4, 5);
        using var ui = Harness.Open(() => root, 600, 400, scale);
        Scene scene = ui.Scene;
        int patched = ui.Host.PatchedFrames;

        boxes[7].Background(Green);
        Assert.AreEqual(1, ui.Settle());
        PaintContext paint = ui.Host.PaintContext!;
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames, "the frame patches the last scene");
        Assert.AreSame(scene, ui.Scene, "the very scene, written in place");
        Assert.AreEqual(1, paint.PatchedNodes, "the box alone");
        Assert.AreEqual(1, paint.PaintedNodes, "its row and column do not paint");
        Assert.AreEqual(1, paint.ReplayedNodes, "its label is copied, as it would be in a full frame");
        Assert.IsTrue(ui.Renderer.LastFrameWasPartial);
        Assert.IsTrue(DamageNear(ui, DeviceBounds(ui, boxes[7])), "only the box is damaged: " + string.Join(" ", ui.Renderer.LastDamage));
        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == Green));
        AssertSameAsFullRepaint(ui);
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
    public void AnIdleFrameIsPatchedAndChangesNothing()
    {
        (ColumnLayout root, _, _) = Grid(4, 4);
        using var ui = Harness.Open(() => root);
        Snapshot before = Snapshot.Of(ui.Scene);
        int patched = ui.Host.PatchedFrames, unchanged = ui.Renderer.UnchangedRenderCount;

        ui.Host.RequestPaint();
        Assert.AreEqual(1, ui.Settle());
        Assert.AreEqual(patched + 1, ui.Host.PatchedFrames);
        Assert.AreEqual(0, ui.Host.PaintContext!.PaintedNodes);
        Assert.AreEqual(unchanged + 1, ui.Renderer.UnchangedRenderCount, "nothing to draw");
        Snapshot.Of(ui.Scene).AssertSameAs(before, "idle");
    }

    [TestMethod]
    public void HoverIsPatched()
    {
        using var ui = Harness.Open(() => Row(Button("One", () => { }), Button("Two", () => { }), Button("Three", () => { })).Gap(10));
        int patched = ui.Host.PatchedFrames, rendered = ui.Host.RenderedFrames;
        ui.Window.Move(5, 5);
        ui.Settle();
        Assert.IsGreaterThan(rendered, ui.Host.RenderedFrames);
        Assert.AreEqual(ui.Host.RenderedFrames - rendered, ui.Host.PatchedFrames - patched, "every frame of the hover is patched");
        AssertSameAsFullRepaint(ui, "hovered");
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
    public void SomethingMovingInsideAContainerItCoversIsPatchedAtTheContainer()
    {
        // A mark moving inside a canvas changes what the canvas places in its parent's draw-order space, but not what the
        // parent places, whose background covers it: the parent paints again, its other children replay, and the frame is
        // written in place at the parent.
        float x = 4;
        var canvas = new PrimitivePaintTests.Canvas(100, 20, c => c.FillRect(new Rect(x, 4, 10, 10), Red));
        StackLayout track = null!;
        (ColumnLayout grid, _, _) = Grid(8, 8);
        using var ui = Harness.Open(() => Column(track = Stack(canvas, Text("still")).Background(Blue).Width(120).Height(40), grid), 600, 500);
        int patched = ui.Host.PatchedFrames;

        for (int step = 1; step <= 5; step++)
        {
            x = 4 + (step * 13);
            canvas.Repaint();
            ui.Settle();
            Assert.AreEqual(patched + step, ui.Host.PatchedFrames, "step " + step + ": " + ui.Host.PaintContext!.PatchRefusal);
            Assert.AreEqual(2, ui.Host.PaintContext!.PaintedNodes, "the canvas and its parent");
            Assert.IsTrue(DamageNear(ui, DeviceBounds(ui, track)));
        }

        AssertSameAsFullRepaint(ui, "moved");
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
    public void AChangeOfShapePaintsAFullFrame()
    {
        (ColumnLayout root, List<StackLayout> boxes, List<TextNode> labels) = Grid(3, 3);
        using var ui = Harness.Open(() => root);
        int patched = ui.Host.PatchedFrames;

        labels[0].Content = "abcd"; // More glyphs.
        ui.Settle();
        Assert.AreEqual(patched, ui.Host.PatchedFrames);
        AssertSameAsFullRepaint(ui, "wider text");

        boxes[4].Width(40); // A layout change: what follows moves.
        ui.Settle();
        Assert.AreEqual(patched, ui.Host.PatchedFrames);
        AssertSameAsFullRepaint(ui, "a wider box");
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
    public void AChangeInsideAGroupOpacityPaintsAFullFrame()
    {
        TextNode label = Text("faded").Color(Blue);
        using var ui = Harness.Open(() => Column(Stack(label, Stack().Width(40).Height(10).Background(Red)).Opacity(0.5f), Text("after")));
        int patched = ui.Host.PatchedFrames;

        label.Color(Green);
        ui.Settle();
        Assert.AreEqual(patched, ui.Host.PatchedFrames, "what a layer holds is composited with what is around it");
        AssertSameAsFullRepaint(ui, "faded");
    }

    [TestMethod]
    public void ATurningProgressRingIsPatchedAndDrawsOnlyItself()
    {
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(Text("Loading"), ring = ProgressRing(), Text("below")).Padding(10), 400, 300, 1, 8192, settle: false);
        for (int i = 0; i < 3; i++)
            ui.Window.Frame();
        var check = new DamageCheck(ui);
        int patched = ui.Host.PatchedFrames, rendered = ui.Host.RenderedFrames;
        for (int i = 0; i < 20; i++)
        {
            Assert.IsTrue(ui.Window.Frame(), "the ring keeps turning");
            Assert.IsTrue(DamageNear(ui, DeviceBounds(ui, ring)), "frame " + i + " damages the ring alone: " + string.Join(" ", ui.Renderer.LastDamage));
            check.Frame(ui, "frame " + i);
        }

        Assert.IsGreaterThan(rendered + 10, ui.Host.RenderedFrames);
        Assert.AreEqual(ui.Host.RenderedFrames - rendered, ui.Host.PatchedFrames - patched, "every frame of the turning ring is patched: " + ui.Host.PaintContext!.PatchRefusal);
        Assert.AreEqual(1, ui.Host.PaintContext!.PaintedNodes);
        AssertSameAsFullRepaint(ui, "turning");
    }

    [TestMethod]
    public void AnIndeterminateProgressBarIsPatched()
    {
        ProgressBarNode bar = null!;
        using var ui = Harness.Open(() => Column(Text("Loading"), bar = ProgressBar().Width(200), Text("below")).Padding(10), 400, 300, 1, 8192, settle: false);
        ui.Window.Frame();
        var check = new DamageCheck(ui);
        int patched = ui.Host.PatchedFrames, rendered = ui.Host.RenderedFrames;
        for (int i = 0; i < 140; i++) // Over a whole two-second loop: bars coming in, crossing and leaving.
        {
            Assert.IsTrue(ui.Window.Frame(), "the bars keep sliding");
            check.Frame(ui, "frame " + i);
        }

        Assert.AreEqual(ui.Host.RenderedFrames - rendered, ui.Host.PatchedFrames - patched, "every frame of the bar is patched");
        Assert.IsTrue(DamageNear(ui, DeviceBounds(ui, bar)));
        AssertSameAsFullRepaint(ui, "sliding");
    }

    [TestMethod]
    public void ABlinkingCaretIsPatched()
    {
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(field = TextField("some text")), 400, 300);
        ui.Window.Click(field);
        for (int i = 0; i < 3 && ui.Window.Frame(); i++)
        {
        }

        int patched = ui.Host.PatchedFrames, rendered = ui.Host.RenderedFrames;
        bool on = field.CaretVisible, toggled = false;
        for (int i = 0; i < 12; i++)
        {
            ui.Window.Wait(TimeSpan.FromMilliseconds(100));
            toggled |= field.CaretVisible != on;
        }

        Assert.IsTrue(toggled);
        Assert.IsGreaterThan(rendered, ui.Host.RenderedFrames);
        Assert.AreEqual(ui.Host.RenderedFrames - rendered, ui.Host.PatchedFrames - patched, "every blink is patched");
        AssertSameAsFullRepaint(ui, "blinking");
    }

    // ---- Random ----

    /// <summary>
    /// Two windows with the same random tree get the same random changes: mostly what patched frames take (colours of boxes,
    /// borders and texts, at any depth, under clips and rounded clips, beside shadows), now and then anything (moves, layers,
    /// blurs, clips, sizes, texts, adds and removes). One patches, the other always builds full frames: after every frame
    /// their scenes must be the same, field for field, and the patching one's damage must hold all that changed
    /// (<see cref="DamageCheck"/>). Trees like an application's: a change is a small part of the scene, and layers are rare.
    /// </summary>
    [TestMethod]
    [DataRow(1, 1f)]
    [DataRow(2, 1.5f)]
    public void RandomChangesPatchAsAFullFrameBuildsAndDrawOnlyTheirDamage(int seed, float scale)
    {
        var refusals = new Dictionary<string, int>();
        int patchedSteps = RunRandomChanges(seed, scale, steps: 15, layered: false, refusals);
        TestContext.WriteLine($"seed {seed} at {scale}: {patchedSteps} of 15 steps patched; refused: " +
            string.Join("; ", refusals.OrderByDescending(r => r.Value).Select(r => r.Value + " × " + r.Key)));
        Assert.IsGreaterThan(2, patchedSteps, "steps that change colours alone are patched (the others add decorations, change layers or lay out)");
    }

    /// <summary>
    /// The same in RandomReplayTests' trees, where layers, faded groups and blurs are everywhere: few frames can be patched,
    /// and every one must still be the full frame.
    /// </summary>
    [TestMethod]
    [DataRow(5, 1.5f)]
    public void RandomChangesAmongLayersPatchAsAFullFrameBuilds(int seed, float scale) =>
        RunRandomChanges(seed, scale, steps: 12, layered: true, null);

    /// <summary>
    /// For a long run by hand: every seed FUJU_PATCH_SEEDS names (such as <c>1-200</c>), at scales 1, 1.25, 1.5 and 2, in
    /// both kinds of tree.
    /// </summary>
    [TestMethod]
    public void SeedsNamedByTheEnvironment()
    {
        string? spec = Environment.GetEnvironmentVariable("FUJU_PATCH_SEEDS");
        if (string.IsNullOrEmpty(spec))
        {
            Assert.Inconclusive("Set FUJU_PATCH_SEEDS (such as 1-200) to run more seeds.");
            return;
        }

        string[] range = spec.Split('-');
        int first = int.Parse(range[0], System.Globalization.CultureInfo.InvariantCulture);
        int last = range.Length > 1 ? int.Parse(range[1], System.Globalization.CultureInfo.InvariantCulture) : first;
        var failures = new List<string>();
        int patched = 0, runs = 0;
        for (int seed = first; seed <= last; seed++)
        {
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                foreach (bool layered in new[] { false, true })
                {
                    try
                    {
                        patched += RunRandomChanges(seed, scale, steps: 30, layered, null);
                        runs++;
                    }
                    catch (AssertFailedException e)
                    {
                        failures.Add($"seed {seed} at {scale}{(layered ? ", layered" : "")}: {e.Message}");
                    }
                }
            }
        }

        TestContext.WriteLine($"{runs} runs passed, {patched} patched steps; {failures.Count} failed");
        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    private static int RunRandomChanges(int seed, float scale, int steps, bool layered, Dictionary<string, int>? refusals)
    {
        var patchedWorld = new RandomReplayTests.World(new Random(seed));
        var fullWorld = new RandomReplayTests.World(new Random(seed));
        RandomReplayTests.Board patchedRoot = null!, fullRoot = null!;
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
    /// A random tree: RandomReplayTests' (layers everywhere), or one like an application's, larger and with few layers, of
    /// decorated boxes holding boxes and texts.
    /// </summary>
    private static RandomReplayTests.Board Build(RandomReplayTests.World world, bool layered)
    {
        var root = new RandomReplayTests.Board(new Size(320, 240));
        for (int i = 0; i < 12; i++)
            root.Insert(i, layered ? world.Subtree(3) : AppSubtree(world, 3), world.Position(290, 210));
        return root;
    }

    private static Node AppSubtree(RandomReplayTests.World world, int depth)
    {
        Random random = world.Random;
        if (depth <= 0 || random.Next(4) == 0)
        {
            return random.Next(3) == 0
                ? Stack().Width(4 + random.Next(30)).Height(4 + random.Next(20)).Background(world.Colour()).CornerRadius(random.Next(6))
                : Text(world.Words()).Color(world.Colour());
        }

        var board = new RandomReplayTests.Board(new Size(30 + random.Next(120), 20 + random.Next(90)));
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
    private static string Mutate(RandomReplayTests.World world, RandomReplayTests.Board root)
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
                case RandomReplayTests.Board board when pick == 6:
                    board.Border(1 + world.Random.Next(3), world.Colour());
                    return "border";
                case RandomReplayTests.Board board:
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
}
