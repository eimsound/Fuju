using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>Recordings: paint calls kept in a scene of their own and drawn again under a transform.</summary>
[TestClass]
public sealed class PaintRecordingTests
{
    private const int Px = 64;

    private sealed class Canvas(Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new Fuju.Size(Px, Px);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    /// <summary>Shapes with nested clips and a layer, in a 40 by 40 box.</summary>
    private static void Content(PaintContext ctx)
    {
        ctx.FillRect(new Rect(0, 0, 40, 40), Color.Rgb(40, 80, 200));
        if (ctx.PushClip(new Rect(4, 4, 32, 32), new CornerRadii(8)))
        {
            ctx.FillRect(new Rect(0, 0, 20, 40), Color.Rgb(250, 10, 10));
            if (ctx.PushClip(new Rect(10, 10, 40, 14), default))
            {
                ctx.FillRect(new Rect(0, 0, 40, 40), Color.Rgb(10, 200, 10));
                ctx.PopClip();
            }

            ctx.PopClip();
        }

        ctx.PushLayer(0.5f);
        ctx.FillRect(new Rect(20, 20, 18, 18), Color.White);
        ctx.FillRect(new Rect(26, 26, 18, 18), Color.Black);
        ctx.PopLayer();
    }

    private static byte[] Pixels(Harness ui)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[Px * Px * 4];
        software.RenderToPixels(ui.Scene, new PixelSize(Px, Px), Color.Transparent, pixels);
        return pixels;
    }

    private static int MostDifferent(byte[] a, byte[] b)
    {
        int most = 0;
        for (int i = 0; i < a.Length; i++)
            most = Math.Max(most, Math.Abs(a[i] - b[i]));
        return most;
    }

    [TestMethod]
    public void ARecordingDrawnUnderTheIdentityIsWhatPaintingItDirectlyDraws()
    {
        using var direct = Harness.Open(() => new Canvas(Content), Px, Px);
        var recording = new PaintRecording(Content);
        using var recorded = Harness.Open(() => new Canvas(ctx => ctx.DrawRecording(recording, AffineTransform.Identity)), Px, Px);
        Assert.AreEqual(0, MostDifferent(Pixels(direct), Pixels(recorded)));
        Assert.AreEqual(1, recording.Recordings);
    }

    [TestMethod]
    public void ARecordingDrawnTurnedAndScaledIsWhatPaintingItUnderTheTransformDraws()
    {
        AffineTransform turn = AffineTransform.CreateRotationDegrees(20, new Point(32, 32));
        AffineTransform scale = new AffineTransform(1.5f, 0, 0, 1.5f, 3, 2);
        foreach (AffineTransform t in new[] { turn, scale, AffineTransform.CreateTranslation(7, 5) })
        {
            using var direct = Harness.Open(() => new Canvas(ctx =>
            {
                PaintContext.TransformState saved = ctx.PushTransform(t);
                Content(ctx);
                ctx.PopTransform(saved);
            }), Px, Px);
            var recording = new PaintRecording(Content);
            using var recorded = Harness.Open(() => new Canvas(ctx => ctx.DrawRecording(recording, t)), Px, Px);
            byte[] a = Pixels(direct), b = Pixels(recorded);
            int different = 0;
            for (int i = 0; i < a.Length; i++)
                different += Math.Abs(a[i] - b[i]) > 1 ? 1 : 0;
            Assert.IsTrue(different < a.Length / 100, $"{t}: {different} channels differ by more than 1");
        }
    }

    [TestMethod]
    public void ARecordingDrawnTwiceInAFrameIsRecordedOnce()
    {
        var recording = new PaintRecording(Content);
        using var ui = Harness.Open(() => new Canvas(ctx =>
        {
            ctx.DrawRecording(recording, AffineTransform.CreateTranslation(0, 0));
            ctx.DrawRecording(recording, AffineTransform.CreateRotationDegrees(30, new Point(32, 32)), 0.5f);
        }), Px, Px);
        Assert.AreEqual(1, recording.Recordings);
        Assert.AreEqual(10, ui.Scene.Quads.Length, "the quads of both draws");
    }

    [TestMethod]
    public void SteadyFramesRedrawingARecordingUnderAnAnimatingTransformAllocateNothingAndRecordOnce()
    {
        var recording = new PaintRecording(Content);
        float angle = 0;
        Canvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new Canvas(ctx =>
            ctx.DrawRecording(recording, AffineTransform.CreateRotationDegrees(angle, new Point(32, 32)))), Px, Px);
        void Frame(int i)
        {
            angle += 3;
            canvas.InvalidateOwnPaint();
            ui.Settle();
        }

        Allocations.AssertNone(40, Frame);
        Assert.AreEqual(1, recording.Recordings, "nothing was recorded again");
    }

    [TestMethod]
    public void AZoomingRecordingIsRecordedAgainOncePerOctave()
    {
        var recording = new PaintRecording(Content);
        float zoom = 1;
        Canvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new Canvas(ctx =>
            ctx.DrawRecording(recording, AffineTransform.CreateScale(zoom, zoom))), Px, Px);
        int[] expected = [1, 2, 2, 2, 3, 3, 3, 4, 5];
        float[] zooms = [1, 1.2f, 1.9f, 2, 2.5f, 4, 1, 8, 1];
        for (int i = 1; i < zooms.Length; i++)
        {
            zoom = zooms[i];
            canvas.InvalidateOwnPaint();
            ui.Settle();
            Assert.AreEqual(expected[i], recording.Recordings, $"zoom {zoom}");
        }
    }

    [TestMethod]
    public void InvalidateRecordsTheRecordingAgainOnItsNextDraw()
    {
        var recording = new PaintRecording(Content);
        Canvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new Canvas(ctx => ctx.DrawRecording(recording, AffineTransform.Identity)), Px, Px);
        recording.Invalidate();
        canvas.InvalidateOwnPaint();
        ui.Settle();
        Assert.AreEqual(2, recording.Recordings);
    }

    [TestMethod]
    public void ASinkReceivesTheDelegatesCallsUnderTheTransform()
    {
        int runs = 0;
        var recording = new PaintRecording(ctx =>
        {
            runs++;
            ctx.FillRect(new Rect(0, 0, 10, 10), Color.White);
        });
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true },
            () => new Canvas(ctx => ctx.DrawRecording(recording, AffineTransform.CreateRotationDegrees(30, new Point(5, 5)), 0.5f)));
        string dump = ui.Window.RecordingSink!.Describe();
        Assert.AreEqual(1, runs);
        int layer = dump.IndexOf("PushLayer", StringComparison.Ordinal);
        int transform = dump.IndexOf("PushTransform", StringComparison.Ordinal);
        int quad = dump.IndexOf("FillQuad", StringComparison.Ordinal);
        Assert.IsTrue(layer >= 0 && layer < transform && transform < quad, dump);
    }

    [TestMethod]
    public void ARecordingInANodeReplayedMovedIsWhatPaintingItThereDraws()
    {
        AffineTransform turn = AffineTransform.CreateRotationDegrees(20, new Point(20, 20));
        Fuju.Node Make(PaintRecording recording, float offset)
        {
            var scroll = new RetainedPaintTests.ScrollBox { Offset = offset };
            scroll.Add(new Canvas(ctx => ctx.DrawRecording(recording, turn)));
            return scroll;
        }

        var kept = new PaintRecording(Content);
        RetainedPaintTests.ScrollBox box = null!;
        using var moved = Harness.Open(() => box = (RetainedPaintTests.ScrollBox)Make(kept, 0), Px, Px);
        box.Offset = 5;
        moved.Settle();
        Assert.IsTrue(moved.Host.PaintContext!.ReplayedNodes > 0, "the canvas was replayed, not painted");
        using var fresh = Harness.Open(() => Make(new PaintRecording(Content), 5), Px, Px);
        Assert.AreEqual(0, MostDifferent(Pixels(moved), Pixels(fresh)));
        Assert.AreEqual(1, kept.Recordings);
    }
}
