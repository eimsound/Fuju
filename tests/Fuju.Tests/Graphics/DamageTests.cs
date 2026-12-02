using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// What a frame changes on the surface (<see cref="DamageTracker"/>): only what differs is damaged, everything that
/// differs is, and drawing only the damage over the last frame gives the pixels of drawing everything.
/// </summary>
[TestClass]
public sealed class DamageTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly PixelSize Surface = new(640, 480);

    private static Scene Finished(Action<Scene> build)
    {
        var scene = new Scene();
        build(scene);
        scene.Finish();
        return scene;
    }

    private static Quad Box(float x, float y, float w, float h, Color color) =>
        new() { Bounds = new Rect(x, y, w, h), Background = color };

    private static void Cards(Scene scene)
    {
        scene.Add(Box(0, 0, 640, 480, new Color(0.9f, 0.9f, 0.9f, 1)));
        for (int i = 0; i < 6; i++)
            scene.Add(Box(20 + i * 100, 40, 80, 60, new Color(0.2f, 0.4f, 0.8f, 1)));
    }

    /// <summary>A tracker that has seen one full frame of <see cref="Cards"/>.</summary>
    private static DamageTracker Warm()
    {
        var damage = new DamageTracker();
        Assert.AreEqual(DamageKind.Full, damage.Compute(Finished(Cards), Surface, Color.White), "the first frame is full");
        return damage;
    }

    private static PixelRect Bounds(ReadOnlySpan<PixelRect> rects)
    {
        PixelRect all = default;
        foreach (PixelRect r in rects)
            all = all.Union(r);
        return all;
    }

    private static string Format(PixelRect r) => $"({r.X}, {r.Y}) {r.Width}x{r.Height}";

    private static string Composites(Scene scene)
    {
        string text = "";
        foreach (LayerComposite c in scene.LayerComposites)
        {
            Rect clip = scene.Clips[(int)c.Clip].Bounds;
            text += $"[layer {c.Layer} source {c.Source} bounds {c.Bounds.X},{c.Bounds.Y},{c.Bounds.Width},{c.Bounds.Height} sigma {c.BackdropSigma} flags {c.Flags} clip {clip.X},{clip.Y},{clip.Width},{clip.Height}] ";
        }

        return text;
    }

    private static void AssertDisjointWithin(ReadOnlySpan<PixelRect> rects, PixelSize size)
    {
        var surface = new PixelRect(0, 0, size.Width, size.Height);
        for (int i = 0; i < rects.Length; i++)
        {
            Assert.IsFalse(rects[i].IsEmpty, "no empty rectangle");
            Assert.IsTrue(surface.Contains(rects[i]), "within the surface: " + Format(rects[i]));
            for (int j = i + 1; j < rects.Length; j++)
                Assert.IsFalse(rects[i].Intersects(rects[j]), $"{Format(rects[i])} and {Format(rects[j])} overlap");
        }
    }

    [TestMethod]
    public void TheSameSceneAgainChangesNothing()
    {
        DamageTracker damage = Warm();
        Assert.AreEqual(DamageKind.None, damage.Compute(Finished(Cards), Surface, Color.White));
        Assert.AreEqual(0, damage.DamagedPixels);
    }

    [TestMethod]
    public void AChangedColourDamagesOnlyTheTilesItCovers()
    {
        DamageTracker damage = Warm();
        Scene next = Finished(scene =>
        {
            Cards(scene);
            scene.Add(Box(330, 270, 10, 10, Color.Black)); // A new small box inside one tile, and nothing else differs.
        });

        Assert.AreEqual(DamageKind.Partial, damage.Compute(next, Surface, Color.White));
        PixelRect all = Bounds(damage.Rects);
        Assert.IsTrue(all.Contains(new PixelRect(329, 269, 12, 12)), "covers the box and its anti-aliasing: " + Format(all));
        Assert.AreEqual(64 * 64, damage.DamagedPixels, "one tile");
    }

    [TestMethod]
    public void AMoveDamagesWhereThingsWereAndWhereTheyAre()
    {
        DamageTracker damage = Warm();
        damage.Compute(Finished(s => { Cards(s); s.Add(Box(10, 300, 20, 20, Color.Black)); }), Surface, Color.White);
        damage.Compute(Finished(s => { Cards(s); s.Add(Box(500, 400, 20, 20, Color.Black)); }), Surface, Color.White);
        ReadOnlySpan<PixelRect> rects = damage.Rects;
        AssertDisjointWithin(rects, Surface);
        bool old = false, now = false;
        foreach (PixelRect r in rects)
        {
            old |= r.Contains(new PixelRect(10, 300, 20, 20));
            now |= r.Contains(new PixelRect(500, 400, 20, 20));
        }

        Assert.IsTrue(old && now, "both places");
        Assert.IsTrue(damage.DamagedPixels <= 4 * 64 * 64, "two small places, not the span between them: " + damage.DamagedPixels);
    }

    [TestMethod]
    public void SwappingTheOrderOfOverlappingBoxesDamagesThem()
    {
        var red = Box(100, 100, 50, 50, new Color(1, 0, 0, 1));
        var green = Box(120, 120, 50, 50, new Color(0, 1, 0, 1));
        var damage = new DamageTracker();
        damage.Compute(Finished(s => { Cards(s); s.Add(red); s.Add(green); }), Surface, Color.White);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(s => { Cards(s); s.Add(green); s.Add(red); }), Surface, Color.White),
            "the same primitives in another order are other pixels");
        Assert.IsTrue(Bounds(damage.Rects).Contains(new PixelRect(120, 120, 30, 30)));
    }

    [TestMethod]
    public void AChangedClipDamagesWhatItClips()
    {
        void Clipped(Scene scene, float width)
        {
            Cards(scene);
            uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(300, 200, width, 50) });
            scene.Add(Box(300, 200, 200, 50, Color.Black) with { Clip = clip });
        }

        var damage = new DamageTracker();
        damage.Compute(Finished(s => Clipped(s, 100)), Surface, Color.White);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(s => Clipped(s, 150)), Surface, Color.White));
        Assert.IsTrue(Bounds(damage.Rects).Contains(new PixelRect(400, 200, 50, 50)));
    }

    [TestMethod]
    public void TexelsWrittenUnderASpriteDamageItAndOnlyIt()
    {
        var texture = new TextureId(7);
        void Sprites(Scene scene)
        {
            Cards(scene);
            scene.Add(new MonoSprite { Bounds = new Rect(100, 300, 16, 16), Texture = texture, Source = new Rect(0, 0, 16, 16), Color = Color.Black });
            scene.Add(new MonoSprite { Bounds = new Rect(400, 300, 16, 16), Texture = texture, Source = new Rect(32, 0, 16, 16), Color = Color.Black });
        }

        var damage = new DamageTracker();
        damage.Compute(Finished(Sprites), Surface, Color.White);
        damage.TextureChanged(texture, new PixelRect(200, 200, 8, 8)); // Texels no sprite samples.
        DamageKind kind = damage.Compute(Finished(Sprites), Surface, Color.White);
        Assert.AreEqual(DamageKind.None, kind, kind + ": " + string.Join(" ", damage.Rects.ToArray().Select(Format)));

        damage.TextureChanged(texture, new PixelRect(36, 4, 4, 4)); // Under the second sprite.
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(Sprites), Surface, Color.White));
        PixelRect all = Bounds(damage.Rects);
        Assert.IsTrue(all.Contains(new PixelRect(400, 300, 16, 16)), "the sprite drawing them");
        Assert.IsFalse(all.Intersects(new PixelRect(100, 300, 16, 16)), "not the other one");

        Assert.AreEqual(DamageKind.None, damage.Compute(Finished(Sprites), Surface, Color.White), "reported once");

        damage.TextureChanged(texture, default); // The whole texture: destroyed, replaced or created again.
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(Sprites), Surface, Color.White));
        Assert.IsTrue(Bounds(damage.Rects).Contains(new PixelRect(100, 300, 316, 16)), "both");
    }

    [TestMethod]
    public void AChangedClearColourOrSizeOrAnInvalidatedSurfaceIsFull()
    {
        DamageTracker damage = Warm();
        Assert.AreEqual(DamageKind.Full, damage.Compute(Finished(Cards), Surface, Color.Black), "clear colour");
        Assert.AreEqual(DamageKind.Full, damage.Compute(Finished(Cards), new PixelSize(641, 480), Color.Black), "size");
        damage.InvalidateAll();
        Assert.AreEqual(DamageKind.Full, damage.Compute(Finished(Cards), new PixelSize(641, 480), Color.Black), "invalidated");
        Assert.AreEqual(DamageKind.None, damage.Compute(Finished(Cards), new PixelSize(641, 480), Color.Black));
    }

    [TestMethod]
    public void AChangeUnderABackdropBlurDamagesAllItReadsInOneRectangle()
    {
        void Blurred(Scene scene, Color dot)
        {
            Cards(scene);
            scene.Add(Box(150, 150, 4, 4, dot)); // Under the blur's reach, outside its panel.
            scene.PushLayer(new LayerOptions
            {
                Opacity = 1,
                BackdropSigma = 6,
                HasShape = true,
                Shape = new ClipRect { Bounds = new Rect(170, 170, 200, 120), CornerRadii = new CornerRadii(8) },
            });
            scene.Add(Box(170, 170, 200, 120, new Color(1, 1, 1, 0.3f)));
            scene.PopLayer();
            scene.Add(Box(600, 450, 10, 10, Color.Black)); // Far away: its own rectangle.
        }

        var damage = new DamageTracker();
        damage.Compute(Finished(s => Blurred(s, Color.Black)), Surface, Color.White);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(Finished(s => Blurred(s, new Color(1, 0, 0, 1))), Surface, Color.White));
        ReadOnlySpan<PixelRect> rects = damage.Rects;
        AssertDisjointWithin(rects, Surface);
        float reach = LayerComposite.BackdropReach(6);
        var read = new PixelRect(169 - (int)reach, 169 - (int)reach, 202 + 2 * (int)reach, 122 + 2 * (int)reach);
        bool inOne = false;
        foreach (PixelRect r in rects)
            inOne |= r.Contains(read);
        Assert.IsTrue(inOne, "everything the blur reads lies in one rectangle");
        Assert.IsFalse(Bounds(rects).Intersects(new PixelRect(600, 450, 10, 10)), "the far box did not change");
    }

    [TestMethod]
    public void ScatteredChangesStayFewDisjointRectanglesAndMostOfTheSurfaceIsFull()
    {
        DamageTracker damage = Warm();
        var random = new Random(3);
        damage.Compute(Finished(s => { Cards(s); for (int i = 0; i < 60; i++) s.Add(Box(random.Next(630), random.Next(470), 4, 4, Color.Black)); }), Surface, Color.White);
        DamageKind kind = damage.Compute(Finished(Cards), Surface, Color.White);
        if (kind == DamageKind.Partial)
        {
            Assert.IsTrue(damage.Rects.Length <= DamageTracker.MaxRects);
            AssertDisjointWithin(damage.Rects, Surface);
        }

        Assert.AreEqual(DamageKind.Full, damage.Compute(Finished(s => s.Add(Box(0, 0, 640, 480, Color.Black))), Surface, Color.White),
            "everything changed");
    }

    // ---- Windows ----

    [TestMethod]
    public void AStaticFramePresentsNothingAndASpinningRingOnlyItsOwnTiles()
    {
        Node ring = null!;
        using var ui = Harness.Open(() => Column(
                Text("A page of things that do not move"),
                Row(Button("One", () => { }), Button("Two", () => { })).Gap(8),
                ring = ProgressRing().Width(32).Height(32))
            .Padding(24).Gap(12), 640, 480, scale: 2, maxTextureSize: 8192, settle: false);
        for (int i = 0; i < 3; i++)
            ui.Window.Frame(TimeSpan.FromMilliseconds(16));

        Rect bounds = ring.BoundsInWindow;
        var ringPixels = new PixelRect((int)(bounds.X * 2), (int)(bounds.Y * 2), (int)(bounds.Width * 2), (int)(bounds.Height * 2));
        for (int i = 0; i < 10; i++)
        {
            ui.Window.Frame(TimeSpan.FromMilliseconds(16));
            Assert.IsTrue(ui.Renderer.LastFrameWasPartial, "a spinning frame comes with its damage");
            IReadOnlyList<PixelRect> rects = ui.Renderer.LastDamage;
            Assert.IsTrue(rects.Count > 0, "the ring moved");
            PixelRect all = default;
            foreach (PixelRect r in rects)
                all = all.Union(r);
            Assert.IsTrue(all.Intersects(ringPixels), "around the ring");
            long area = (long)all.Width * all.Height;
            Assert.IsTrue(area <= 3 * 64 * (3 * 64), $"only the ring's tiles, not the window: {Format(all)}");
        }
    }

    [TestMethod]
    public void AFrameThatPaintsTheSamePixelsIsNotDrawn()
    {
        Node text = null!;
        using var ui = Harness.Open(() => Column(text = Text("same"), Text("other")), 200, 100);
        int unchanged = ui.Renderer.UnchangedRenderCount;
        text.InvalidateOwnPaint(); // Painted again, the very same primitives.
        ui.Settle();
        Assert.IsTrue(ui.Host.PaintContext!.PaintedNodes > 0, "the text painted again");
        Assert.AreEqual(unchanged + 1, ui.Renderer.UnchangedRenderCount, "painted, but nothing to draw");
        Assert.AreEqual(0, ui.Renderer.LastDamage.Count);
    }

    [TestMethod]
    public void ACaretBlinkDamagesTheCaretOnly()
    {
        Node field = null!;
        using var ui = Harness.Open(() => Column(Text("Above"), field = TextField("some text")).Padding(20), 640, 480, scale: 1);
        ui.Window.Click(field);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        int partial = ui.Renderer.PartialRenderCount;
        ui.Window.Wait(TimeSpan.FromMilliseconds(600)); // At least one toggle.
        Assert.IsTrue(ui.Renderer.PartialRenderCount > partial, "the blink drew only its damage");
        Assert.IsTrue(ui.Host.Damage.DamagedPixels is > 0 and <= 2 * 64 * 64, "a tile or two: " + ui.Host.Damage.DamagedPixels);
    }

    // ---- Drawing only the damage gives the pixels of drawing everything ----

    [TestMethod]
    [DataRow(1, 1f, 1)]
    [DataRow(2, 2f, 1)]
    [DataRow(38, 1.5f, 1)] // A clipped blur and text painted after it, within the blur's reach.
    [DataRow(7, 1.25f, 1)]
    [DataRow(1, 1f, 2)]
    [DataRow(38, 1.5f, 2)]
    [DataRow(2, 2f, 3)]
    [DataRow(7, 1.25f, 3)]
    public void RandomChangesDrawnOnlyWhereDamagedEqualFullFrames(int seed, float scale, int buffers)
    {
        int partial = RunRandomChanges(seed, scale, steps: 12, buffers);
        Assert.IsTrue(partial > 0, "some frames drew only their damage");
    }

    [TestMethod]
    public void WhatChangedSinceAnEarlierFrameIsTheUnionOfWhatEachFrameChanged()
    {
        Scene With(float x) => Finished(s => { Cards(s); s.Add(Box(x, 300, 10, 10, Color.Black)); });
        var damage = new DamageTracker();
        Assert.AreEqual(DamageKind.Full, damage.Compute(With(10), Surface, Color.White));
        long first = damage.Frame;
        damage.Compute(With(200), Surface, Color.White);
        damage.Compute(With(400), Surface, Color.White);
        Assert.AreEqual(first + 2, damage.Frame);

        Assert.IsTrue(damage.TryGetSince(first, out ReadOnlySpan<PixelRect> rects));
        AssertDisjointWithin(rects, Surface);
        PixelRect all = Bounds(rects);
        foreach (float x in (ReadOnlySpan<float>)[10, 200, 400])
            Assert.IsTrue(all.Contains(new PixelRect((int)x, 300, 10, 10)), "where the box was at " + x);
        Assert.IsTrue(damage.TryGetSince(damage.Frame, out rects) && rects.IsEmpty, "nothing since this frame");

        Assert.AreEqual(DamageKind.None, damage.Compute(With(400), Surface, Color.White));
        Assert.AreEqual(first + 2, damage.Frame, "an unchanged frame gets no number");
        Assert.IsTrue(damage.TryGetSince(first + 1, out rects) && !rects.IsEmpty, "an unchanged frame changes nothing in between");

        Assert.IsFalse(damage.TryGetSince(0, out _), "an unknown frame");
        Assert.IsFalse(damage.TryGetSince(damage.Frame + 1, out _), "a frame to come");
        damage.InvalidateAll();
        damage.Compute(With(400), Surface, Color.White);
        Assert.IsFalse(damage.TryGetSince(first + 2, out _), "across a whole frame");
        for (int i = 0; i < 9; i++)
            damage.Compute(With(i % 2 == 0 ? 20 : 30), Surface, Color.White);
        Assert.IsFalse(damage.TryGetSince(damage.Frame - 9, out _), "too old");
        Assert.IsTrue(damage.TryGetSince(damage.Frame - 3, out _));
    }

    /// <summary>
    /// For a long run by hand: every seed FUJU_DAMAGE_SEEDS names (such as <c>1-300</c>) at every scale of
    /// FUJU_DAMAGE_SCALES (default <c>1,1.25,1.5,2</c>), reporting all that fail.
    /// </summary>
    [TestMethod]
    public void SeedsNamedByTheEnvironment()
    {
        string? spec = Environment.GetEnvironmentVariable("FUJU_DAMAGE_SEEDS");
        if (string.IsNullOrEmpty(spec))
        {
            Assert.Inconclusive("Set FUJU_DAMAGE_SEEDS (such as 1-300) to run more seeds.");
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

        float[] scales = (Environment.GetEnvironmentVariable("FUJU_DAMAGE_SCALES") ?? "1,1.25,1.5,2")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var failures = new List<string>();
        foreach (int seed in seeds)
        {
            foreach (float scale in scales)
            {
                try
                {
                    RunRandomChanges(seed, scale, steps: 12, buffers: 1 + seed % 3);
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

    /// <summary>
    /// Random trees changed at random, frame after frame; after every frame the surface as drawn only where damaged must
    /// equal the frame drawn whole, pixel for pixel. Returns how many frames were partial.
    /// </summary>
    private static int RunRandomChanges(int seed, float scale, int steps, int buffers)
    {
        var world = new RandomReplayTests.World(new Random(seed));
        RandomReplayTests.Board root = null!;
        using Harness ui = Harness.Open(() =>
        {
            root = new RandomReplayTests.Board(new Size(240, 180));
            for (int i = 0; i < 4; i++)
                root.Insert(i, world.Subtree(3), world.Position(220, 160));
            return root;
        }, 240, 180, scale);
        ui.Renderer.KeepsPresentedFrame = true;
        ui.Renderer.PresentedBufferCount = buffers;
        ui.Host.InvalidatePaint(); // A full frame to start the presented surface from.
        ui.Settle();

        int partial = 0;
        for (int step = 0; step < steps; step++)
        {
            string what = "seed " + seed + " at " + scale + " with " + buffers + " buffers, step " + step + ": ";
            int changes = 1 + world.Random.Next(3);
            for (int c = 0; c < changes; c++)
                what += world.Mutate(root) + "; ";
            int before = ui.Renderer.PartialRenderCount;
            for (int frame = 0; ui.Window.FramePending; frame++)
            {
                Assert.IsTrue(frame < 60, "the window kept asking for frames");
                ui.Window.Frame();
                AssertPresentedIsFull(ui, what + "frame " + frame + ": ");
            }

            partial += ui.Renderer.PartialRenderCount - before;
        }

        return partial;
    }

    private static void AssertPresentedIsFull(Harness ui, string what)
    {
        Image presented = ui.Renderer.CapturePresented();
        Image full = ui.Renderer.Capture();
        Assert.AreEqual(full.Width, presented.Width);
        Assert.AreEqual(full.Height, presented.Height);
        byte[] a = full.Bytes, b = presented.Bytes;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
            {
                int pixel = i / 4;
                Assert.Fail($"{what}the pixel at ({pixel % full.Width}, {pixel / full.Width}) differs from the full frame: " +
                    $"{b[i - i % 4]},{b[i - i % 4 + 1]},{b[i - i % 4 + 2]},{b[i - i % 4 + 3]} instead of {a[i - i % 4]},{a[i - i % 4 + 1]},{a[i - i % 4 + 2]},{a[i - i % 4 + 3]}" +
                    $"; damage {string.Join(" ", ui.Renderer.LastDamage.Select(Format))}; composites {Composites(ui.Scene)}");
            }
        }
    }
}
