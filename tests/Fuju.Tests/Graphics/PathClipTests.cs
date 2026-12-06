using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Arbitrary path clipping across <see cref="PaintContext"/>, <see cref="CanvasContext"/>,
/// <see cref="Node.ClipShape"/>, <see cref="SoftwareRenderer"/>, hit testing, retained replay, damage tracking
/// and steady-state allocations.
/// </summary>
[TestClass]
public sealed class PathClipTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 220, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly Color RingColor = Color.Rgb(255, 220, 0);
    private static readonly VectorPath Diamond40 = VectorPath.Parse("M20 0 L40 20 L20 40 L0 20 Z").WithViewBox(new Rect(0, 0, 40, 40));

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (byte R, byte G, byte B, byte A) RenderAndSample(Scene scene, int width, int height, Color clear, int x, int y)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[width * height * 4];
        software.RenderToPixels(scene, new PixelSize(width, height), clear, pixels);
        return Sample(pixels, width, x, y);
    }

    private static (byte R, byte G, byte B, byte A) Sample(byte[] pixels, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }

    private static byte[] RenderPixels(Scene scene, int width, int height, Color clear)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[width * height * 4];
        software.RenderToPixels(scene, new PixelSize(width, height), clear, pixels);
        return pixels;
    }

    [TestMethod]
    public void AnalyticShapesClipWithoutCreatingOffscreenLayersOrMasks()
    {
        var box = Stack().Width(60).Height(60).Background(Red).Clip(Shapes.Circle);
        using var ui = Harness.Open(() => Stack(box).Padding(10));

        Scene scene = ui.Scene;
        Assert.AreEqual(1, scene.Layers.Length, "analytic shapes need no offscreen layer");
        Assert.AreEqual(0, scene.LayerMasks.Length);
        Assert.AreEqual(0, scene.LayerComposites.Length);

        byte[] pixels = RenderPixels(scene, 80, 80, Color.Black);
        // Circle spans [10..70, 10..70], centre (40, 40), corner (14, 14) is outside circle of radius 30.
        Assert.IsGreaterThan(240, Sample(pixels, 80, 40, 40).R);
        Assert.AreEqual((byte)0, Sample(pixels, 80, 14, 14).R);
    }

    [TestMethod]
    public void ArbitraryPathClipsWithAntialiasedCoverageAndSupportsEvenOddHoles()
    {
        // Diamond at [10..50, 10..50].
        using var ui = Harness.Open(() =>
            Stack(Stack().Width(40).Height(40).Background(Red).Clip(Diamond40)).Padding(10));

        Scene scene = ui.Scene;
        Assert.AreEqual(1, scene.LayerMasks.Length);
        Assert.AreEqual(1, scene.LayerComposites.Length);
        Assert.AreNotEqual(0u, scene.LayerComposites[0].Flags & LayerComposite.PathMaskFlag);

        // Render over transparent background so alpha directly reveals 4x MSAA diagonal coverage.
        byte[] pixels = RenderPixels(scene, 80, 80, Color.Transparent);
        (byte R, byte G, byte B, byte A) center = Sample(pixels, 80, 30, 30);
        (byte R, byte G, byte B, byte A) corner = Sample(pixels, 80, 12, 12);
        (byte R, byte G, byte B, byte A) diagonalEdge = Sample(pixels, 80, 19, 20);
        Assert.AreEqual((byte)255, center.A);
        Assert.AreEqual((byte)255, center.R);
        Assert.AreEqual((byte)0, corner.A);
        Assert.IsTrue(diagonalEdge.A is > 40 and < 215, $"expected 4x MSAA edge coverage at (19, 20), got A={diagonalEdge.A}");

        // Even-odd hole: outer [10..50, 10..50], inner hole [20..40, 20..40].
        VectorPath ring = VectorPath.Parse("M0 0 H40 V40 H0 Z M10 10 H30 V30 H10 Z", FillRule.EvenOdd);
        using var uiHole = Harness.Open(() =>
            Stack(Stack().Width(40).Height(40).Background(Red).Clip(ring)).Padding(10));
        byte[] holePixels = RenderPixels(uiHole.Scene, 80, 80, Blue);
        Assert.IsGreaterThan(240, Sample(holePixels, 80, 14, 14).R);
        Assert.IsGreaterThan(240, Sample(holePixels, 80, 30, 30).B, "hole reveals blue backdrop");
        Assert.AreEqual((byte)0, Sample(holePixels, 80, 30, 30).R);
    }

    [TestMethod]
    public void EmptyDegenerateAndClippedOutPathClipsSuppressDrawsSafely()
    {
        var emptyPath = new PathBuilder().ToPath();
        bool emptyBuilderPushed = true;
        bool emptyPathPushed = true;
        bool offscreenPushed = true;

        var probe = new CustomPaintNode(new Size(60, 60), ctx =>
        {
            emptyPathPushed = ctx.PushClip(emptyPath);
            emptyBuilderPushed = ctx.PushClip(new PathBuilder());
            Assert.IsTrue(ctx.PushClip(new Rect(0, 0, 10, 10), default));
            offscreenPushed = ctx.PushClip(Diamond40, new Point(25, 25)); // [25..65] misses [0..10]
            ctx.PopClip();
        });

        using var ui = Harness.Open(() => Stack(probe));
        Assert.IsFalse(emptyPathPushed);
        Assert.IsFalse(emptyBuilderPushed);
        Assert.IsFalse(offscreenPushed);
        Assert.AreEqual(0, ui.Scene.LayerMasks.Length);

        // CanvasContext suppresses draws cleanly while inside an empty or non-intersecting path clip.
        using var uiCanvas = Harness.Open(() =>
            Canvas(c =>
            {
                c.FillRect(new Rect(0, 0, 80, 80), Blue);
                c.PushClip(emptyPath);
                c.FillRect(new Rect(0, 0, 80, 80), Red); // suppressed
                c.PopClip();

                c.PushClip(new Rect(0, 0, 10, 10));
                c.PushClip(Diamond40, new Point(30, 30)); // misses [0..10]
                c.FillRect(new Rect(0, 0, 10, 10), Green); // suppressed
                c.PopClip();
                c.PopClip();

                c.PushClip(Shapes.Path(Diamond40, new Point(10, 10)));
                c.FillRect(new Rect(0, 0, 60, 60), Red);
                c.PopClip();
            }).Width(80).Height(80));

        byte[] pixels = RenderPixels(uiCanvas.Scene, 80, 80, Color.Black);
        Assert.IsGreaterThan(240, Sample(pixels, 80, 5, 5).B, "outer blue untouched where empty/missed clips suppressed");
        Assert.AreEqual((byte)0, Sample(pixels, 80, 5, 5).G);
        Assert.IsGreaterThan(240, Sample(pixels, 80, 30, 30).R, "diamond clip drew red centre");
    }

    [TestMethod]
    public void AllFourNestedClipCombinationsIntersectCorrectly()
    {
        // 1. Rect -> Path, 2. Path -> Rect, 3. Path -> Path, 4. RoundedRect -> Path & Path -> RoundedRect.
        VectorPath diamond60 = VectorPath.Parse("M30 0 L60 30 L30 60 L0 30 Z");
        VectorPath rightHalfTriangle = VectorPath.Parse("M20 0 L60 30 L20 60 Z");

        var node = new CustomPaintNode(new Size(100, 100), ctx =>
        {
            // Case 1: Rect [10..50, 10..50] -> Diamond at [0..60, 0..60].
            if (ctx.PushClip(new Rect(10, 10, 40, 40), default))
            {
                if (ctx.PushClip(diamond60))
                {
                    ctx.FillRect(new Rect(0, 0, 60, 60), Red);
                    ctx.PopClip();
                }
                ctx.PopClip();
            }

            // Case 2: Diamond at [60..120, 0..60] -> Rect [70..110, 10..40].
            if (ctx.PushClip(diamond60, new Point(60, 0)))
            {
                if (ctx.PushClip(new Rect(70, 10, 40, 30), default))
                {
                    ctx.FillRect(new Rect(60, 0, 60, 60), Green);
                    ctx.PopClip();
                }
                ctx.PopClip();
            }

            // Case 3: Diamond [0..60, 60..120] -> RightHalfTriangle [0..60, 60..120].
            if (ctx.PushClip(diamond60, new Point(0, 60)))
            {
                if (ctx.PushClip(rightHalfTriangle, new Point(0, 60)))
                {
                    ctx.FillRect(new Rect(0, 60, 60, 60), Blue);
                    ctx.PopClip();
                }
                ctx.PopClip();
            }

            // Case 4: RoundedRect(radius 16) [60..120, 60..120] -> Diamond [60..120, 60..120]
            // and Diamond [120..180, 0..60] -> RoundedRect(radius 16) [130..170, 10..50].
            if (ctx.PushClip(new Rect(60, 60, 60, 60), new CornerRadii(16)))
            {
                if (ctx.PushClip(diamond60, new Point(60, 60)))
                {
                    ctx.FillRect(new Rect(60, 60, 60, 60), Red);
                    ctx.PopClip();
                }
                ctx.PopClip();
            }

            if (ctx.PushClip(diamond60, new Point(120, 0)))
            {
                if (ctx.PushClip(new Rect(130, 10, 40, 40), new CornerRadii(16)))
                {
                    ctx.FillRect(new Rect(120, 0, 60, 60), Green);
                    ctx.PopClip();
                }
                ctx.PopClip();
            }
        });

        using var ui = Harness.Open(() => Stack(node).Width(180).Height(120), width: 180, height: 120);
        byte[] p = RenderPixels(ui.Scene, 180, 120, Color.Black);

        // Case 1: (30, 30) inside both; (12, 30) outside rect; (12, 12) outside diamond & near corner.
        Assert.IsGreaterThan(240, Sample(p, 180, 30, 30).R);
        Assert.AreEqual((byte)0, Sample(p, 180, 5, 30).R);
        Assert.AreEqual((byte)0, Sample(p, 180, 12, 12).R);

        // Case 2: (90, 25) inside both; (90, 45) cut by rect bottom 40; (65, 15) outside diamond.
        Assert.IsGreaterThan(210, Sample(p, 180, 90, 25).G);
        Assert.AreEqual((byte)0, Sample(p, 180, 90, 45).G);
        Assert.AreEqual((byte)0, Sample(p, 180, 65, 15).G);

        // Case 3: (35, 90) inside both diamond & x>=20 triangle; (10, 90) inside diamond but left of x=20 triangle.
        Assert.IsGreaterThan(240, Sample(p, 180, 35, 90).B);
        Assert.AreEqual((byte)0, Sample(p, 180, 10, 90).B);

        // Case 4a: (90, 90) inside rounded rect & diamond; (65, 65) outside both rounded corner & diamond.
        Assert.IsGreaterThan(240, Sample(p, 180, 90, 90).R);
        Assert.AreEqual((byte)0, Sample(p, 180, 65, 65).R);

        // Case 4b: (150, 30) inside diamond & rounded rect; (131, 11) inside rect bbox [130..170] but outside the radius-16 corner.
        Assert.IsGreaterThan(210, Sample(p, 180, 150, 30).G);
        Assert.AreEqual((byte)0, Sample(p, 180, 131, 11).G);
    }

    [TestMethod]
    public void PathClipFollowsNodeScaleAndTranslateTransforms()
    {
        // Diamond [0..40, 0..40] scaled 2x around node centre (20, 20) with .Scale(2) + .Translate(10, 0).
        // Scale transforms around the node centre (20, 20), so a 40x40 node at (20, 20) becomes [0..80, 0..80], and +Translate(20, 10) moves it to [20..100, 10..90] with centre (60, 50).
        var box = Stack().Width(40).Height(40).Background(Red).Clip(Diamond40)
            .Scale(2)
            .Translate(20, 10);

        using var ui = Harness.Open(() => Stack(box).Padding(20), width: 140, height: 140);
        byte[] pixels = RenderPixels(ui.Scene, 140, 140, Color.Black);

        // Node layout top-left is (20, 20), size 40x40 -> centre is (40, 40).
        // Under .Scale(2) around centre (40, 40) + .Translate(20, 10): bounds become [20..100, 10..90], centre (60, 50).
        Assert.IsGreaterThan(240, Sample(pixels, 140, 60, 50).R, "scaled and translated diamond centre");
        Assert.IsGreaterThan(240, Sample(pixels, 140, 88, 50).R, "scaled half-width reaches 40px from centre (60 + 28 < 100)");
        Assert.AreEqual((byte)0, Sample(pixels, 140, 24, 14).R, "corner of scaled bounds stays outside diamond");
    }

    [TestMethod]
    public void AClipShapeConfinesTheBodyAndHitTestingButNotTheShadowOrRingAndFollowsWhatItReads()
    {
        AppTheme.Mode = ThemeMode.Light;
        var inset = new Signal<float>(0);
        var shown = new Signal<bool>(true);
        StackLayout card = null!;
        StackLayout child = null!;

        using var ui = Harness.Open(() =>
        {
            child = Stack().Width(80).Height(80).Background(Green);
            card = Stack(child)
                .Width(80).Height(80)
                .Background(Red)
                .Border(2, Blue)
                .Elevation(ThemeElevation.Popup)
                .Focusable()
                .FocusVisible(s => s.Ring(RingColor, width: 3, offset: 2))
                .Clickable(() => { })
                .Clip((b, size) =>
                {
                    b.Clear();
                    float d = inset.Value;
                    float cx = size.Width * 0.5f, cy = size.Height * 0.5f;
                    b.MoveTo(cx, d).LineTo(size.Width - d, cy).LineTo(cx, size.Height - d).LineTo(d, cy).Close();
                });
            return Stack(Show(() => shown.Value, () => card)).Padding(40);
        }, width: 200, height: 200);

        // Semantic flag ClipsChildren is reported when ClipShape is set.
        ui.Host.ReadAccessibility();
        Assert.AreNotEqual(SemanticFlags.None, card.SemanticRecord!.Properties.Flags & SemanticFlags.ClipsChildren);

        // Trigger keyboard focus ring via Tab().
        ui.Window.Tab();
        ui.Settle();
        Assert.AreSame(card, ui.Host.FocusedNode);

        // What the clip covers, on rendered pixels:
        // Card sits at [40..120, 40..120], diamond centre (80, 80):
        // - Child green fills inside the diamond;
        // - Corner (46, 46) inside node bounds [40..120] is outside the diamond: child, background and border are clipped away.
        // - Outer shadow below card and focus ring outside diamond corner remain visible.
        byte[] pixels = RenderPixels(ui.Scene, 200, 200, Color.White);
        Assert.IsGreaterThan(200, Sample(pixels, 200, 80, 80).G, "child visible inside clip");
        (byte cR, byte cG, byte cB, _) = Sample(pixels, 200, 46, 46);
        Assert.IsTrue(Math.Abs(cR - cG) <= 2 && Math.Abs(cG - cB) <= 2 && cR > 180,
            $"clipped corner leaves only neutral backdrop/shadow (not red bg/blue border/green child), got ({cR},{cG},{cB})");
        (byte ringR, byte ringG, byte ringB, _) = Sample(pixels, 200, 45, 36);
        Assert.IsTrue(ringR > 220 && ringG > 180 && ringB < 40, $"focus ring outside clip must remain unclipped, got ({ringR},{ringG},{ringB})");
        (byte shR, _, _, _) = Sample(pixels, 200, 45, 127);
        Assert.IsLessThan((byte)255, shR, "outer shadow outside diamond remains unclipped");

        // Hit testing follows the clip: the centre hits the child, a clipped corner misses the card and hits the root.
        Assert.AreSame(child, ui.Host.HitTest(new Point(80, 80)));
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(44, 44)));

        // A signal the clip reads repaints the node and moves its hit-test outline.
        inset.Value = 20;
        ui.Settle();
        Assert.AreSame(child, ui.Host.HitTest(new Point(80, 80)));
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(62, 62)), "shrunk diamond (inset 20) excludes (62, 62) in hit test");
        byte[] shrunk = RenderPixels(ui.Scene, 200, 200, Color.White);
        (byte sR, byte sG, byte sB, _) = Sample(shrunk, 200, 62, 62);
        Assert.IsTrue(Math.Abs(sR - sG) <= 2 && Math.Abs(sG - sB) <= 2 && sR > 180,
            $"shrunk diamond excludes (62, 62) visually, got ({sR},{sG},{sB})");

        // Setting ClipShape changes hit testing before the next frame paints.
        card.ClipShape = Shapes.Path(Diamond40); // Diamond40 covers local [0..40, 0..40] -> window [40..80, 40..80]
        Assert.AreSame(child, ui.Host.HitTest(new Point(60, 60)));
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(90, 90)), "outside unscaled Diamond40 before repaint");
        card.ClipShape = Shapes.Custom((b, size) =>
        {
            b.Clear();
            float d = inset.Value;
            float cx = size.Width * 0.5f, cy = size.Height * 0.5f;
            b.MoveTo(cx, d).LineTo(size.Width - d, cy).LineTo(cx, size.Height - d).LineTo(d, cy).Close();
        });
        ui.Settle();

        // Removing the node unmounts and disposes ClipTracker so signal writes no longer invalidate paint.
        shown.Value = false;
        ui.Settle();
        Assert.IsFalse(card.IsMounted);
        inset.Value = 5;
        Assert.IsFalse(ui.Window.Frame(), "unmounted ClipTracker stops invalidating on signal changes");
    }

    [TestMethod]
    public void RetainedReplayDamageTrackerAndWarmPathMaskFramesAllocateNothingAndMatchFullPaint()
    {
        var gap = new Signal<float>(10);
        using var ui = Harness.Open(() => Column(
            Stack().Width(40).Height(() => gap.Value),
            Stack(Stack().Width(40).Height(40).Background(Red).Clip(Diamond40)).Padding(10)).Padding(10));

        void AssertSameAsFullRepaint(string why)
        {
            byte[] retainedPixels = RenderPixels(ui.Scene, 120, 140, Color.Black);
            LayerComposite[] composites = ui.Scene.LayerComposites.ToArray();
            int masks = ui.Scene.LayerMasks.Length;
            ui.Host.InvalidatePaint();
            Assert.IsTrue(ui.Window.FrameAtSameTime());
            Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes);
            CollectionAssert.AreEqual(composites, ui.Scene.LayerComposites.ToArray(), why + ": composites");
            Assert.AreEqual(masks, ui.Scene.LayerMasks.Length, why + ": mask count");
            byte[] fullPixels = RenderPixels(ui.Scene, 120, 140, Color.Black);
            CollectionAssert.AreEqual(fullPixels, retainedPixels, why + ": rendered pixels");
        }

        AssertSameAsFullRepaint("stationary");
        gap.Value = 30;
        ui.Settle();
        Assert.IsGreaterThan(0, ui.Host.PaintContext!.ReplayedNodes, "moved clipped subtree replays");
        AssertSameAsFullRepaint("moved by whole pixels");

        // DamageTracker detects mask change & partial damage renders identical pixels to full frame.
        var size = new PixelSize(320, 240);
        Scene BuildMaskScene(float ox, float oy)
        {
            using var platform = new TestPlatform();
            WindowHost.Open(platform, new Window("t", new Size(320, 240), () =>
                Stack(Stack().Width(40).Height(40).Background(Red).Clip(Diamond40)).Padding(new Insets(ox, oy, 0, 0))));
            platform.Windows[^1].Frame();
            Scene? src = ((TestRenderer)platform.Windows[^1].Renderer).LastScene;
            return src!;
        }

        Scene f1 = BuildMaskScene(10, 10);
        Scene f2 = BuildMaskScene(200, 140);
        var tracker = new DamageTracker();
        Assert.AreEqual(DamageKind.Full, tracker.Compute(f1, size, Color.Black));
        using var fullRenderer = new SoftwareRenderer();
        using var partialRenderer = new SoftwareRenderer();
        partialRenderer.Resize(size);
        partialRenderer.Render(f1, Color.Black, new FrameDamage(tracker));

        Assert.AreEqual(DamageKind.Partial, tracker.Compute(f2, size, Color.Black));
        Assert.IsFalse(tracker.Rects.IsEmpty);
        partialRenderer.Render(f2, Color.Black, new FrameDamage(tracker));

        byte[] partialBuf = new byte[320 * 240 * 4];
        partialRenderer.CopyFrame(partialBuf);
        byte[] fullBuf = new byte[320 * 240 * 4];
        fullRenderer.RenderToPixels(f2, size, Color.Black, fullBuf);
        Assert.IsGreaterThan(240, Sample(partialBuf, 320, 220, 160).R);
        Assert.AreEqual((byte)0, Sample(partialBuf, 320, 30, 30).R);
        CollectionAssert.AreEqual(fullBuf, partialBuf);

        // Steady-state SoftwareRenderer allocation check with path masks (warm pass + measured pass).
        byte[] scratch = new byte[320 * 240 * 4];
        long allocated = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 16; i++)
                fullRenderer.RenderToPixels(f2, size, Color.Black, scratch);
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Assert.AreEqual(0L, allocated);

        // Steady-state frame allocation of a Node with dynamic Shapes.Custom clip shape.
        var clipOffset = new Signal<float>(0);
        using var steadyUi = Harness.Open(() => Stack(
            Stack().Width(40).Height(40).Background(Red).Clip((b, box) =>
            {
                b.Clear();
                float o = clipOffset.Value;
                b.MoveTo(box.Width * 0.5f, o).LineTo(box.Width - o, box.Height * 0.5f)
                    .LineTo(box.Width * 0.5f, box.Height - o).LineTo(o, box.Height * 0.5f).Close();
            })).Padding(10), width: 100, height: 100);
        long uiAllocated = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 16; i++)
            {
                clipOffset.Value = (i & 1) == 0 ? 2f : 4f;
                steadyUi.Settle();
            }
            uiAllocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Assert.AreEqual(0L, uiAllocated);
    }

    private sealed class CustomPaintNode(Size fixedSize, Action<PaintContext> paint) : Node
    {
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(fixedSize);

        protected override void PaintContent(PaintContext context) => paint(context);
    }
}
