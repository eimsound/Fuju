using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>Recordings: paint calls kept in a scene of their own and drawn again under a transform.</summary>
[TestClass]
public sealed class PaintRecordingTests
{
    private const int Px = 64;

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

    // A recording and a direct draw can choose different raster scales. Compare them in target pixels.
    private static void AssertPlacement(Scene expected, Scene actual)
    {
        Assert.AreEqual(expected.Quads.Length, actual.Quads.Length);
        for (int i = 0; i < expected.Quads.Length; i++)
        {
            Quad a = expected.Quads[i], b = actual.Quads[i];
            ClipRect clip = expected.Clips[(int)a.Clip], recorded = actual.Clips[(int)b.Clip];
            Assert.AreEqual(a.Background, b.Background);
            GraphicsAssert.Bounds(clip.Transform.Map(a.Bounds), recorded.Transform.Map(b.Bounds));
            GraphicsAssert.Bounds(clip.Bounds, recorded.Bounds);
        }

        // The inner rectangle still clips against the outer rounded corners.
        ClipRect inner = actual.Clips[(int)actual.Quads[2].Clip];
        Assert.AreEqual(actual.Quads[1].Clip, inner.Outer);
        Assert.IsGreaterThan(0f, actual.Clips[(int)inner.Outer].CornerRadii.TopLeft);
        Assert.AreEqual(1, actual.LayerComposites.Length);
        GraphicsAssert.Bounds(expected.LayerComposites[0].Bounds, actual.LayerComposites[0].Bounds);
        Assert.AreEqual(0.5f, actual.LayerComposites[0].Opacity);
    }

    [TestMethod]
    public void ARecordingDrawnTurnedAndScaledIsWhatPaintingItUnderTheTransformDraws()
    {
        AffineTransform turn = AffineTransform.CreateRotationDegrees(20, new Point(32, 32));
        AffineTransform scale = new AffineTransform(1.5f, 0, 0, 1.5f, 3, 2);
        foreach (AffineTransform t in new[] { AffineTransform.Identity, turn, scale, AffineTransform.CreateTranslation(7, 5) })
        {
            using var direct = Harness.Open(() => new TestCanvas(Px, Px, ctx =>
            {
                PaintContext.TransformState saved = ctx.PushTransform(t);
                Content(ctx);
                ctx.PopTransform(saved);
            }), Px, Px);
            var recording = new PaintRecording(Content);
            using var recorded = Harness.Open(() => new TestCanvas(Px, Px, ctx => ctx.DrawRecording(recording, t)), Px, Px);
            AssertPlacement(direct.Scene, recorded.Scene);
        }
    }

    [TestMethod]
    public void ARecordingDrawnTwiceInAFrameIsRecordedOnce()
    {
        var recording = new PaintRecording(Content);
        using var ui = Harness.Open(() => new TestCanvas(Px, Px, ctx =>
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
        TestCanvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new TestCanvas(Px, Px, ctx =>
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
        TestCanvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new TestCanvas(Px, Px, ctx =>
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
        TestCanvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new TestCanvas(Px, Px, ctx => ctx.DrawRecording(recording, AffineTransform.Identity)), Px, Px);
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
            () => new TestCanvas(Px, Px, ctx => ctx.DrawRecording(recording, AffineTransform.CreateRotationDegrees(30, new Point(5, 5)), 0.5f)));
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
            scroll.Add(new TestCanvas(Px, Px, ctx => ctx.DrawRecording(recording, turn)));
            return scroll;
        }

        var kept = new PaintRecording(Content);
        RetainedPaintTests.ScrollBox box = null!;
        using var moved = Harness.Open(() => box = (RetainedPaintTests.ScrollBox)Make(kept, 0), Px, Px);
        box.Offset = 5;
        moved.Settle();
        Assert.IsTrue(moved.Host.PaintContext!.ReplayedNodes > 0, "the canvas was replayed, not painted");
        using var fresh = Harness.Open(() => Make(new PaintRecording(Content), 5), Px, Px);
        AssertPlacement(fresh.Scene, moved.Scene);
        Assert.AreEqual(1, kept.Recordings);
    }
}
