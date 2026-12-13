using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.TestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Transforms of any affine kind: painted through the paint context into clip entries of their own frames, and drawn by
/// the software renderer (<see cref="TransformChecks"/>, which each GPU renderer's suite runs too).
/// </summary>
[TestClass]
public sealed class TransformTests
{
    private const int Size = 64;

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    [TestMethod]
    public void QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws() =>
        TransformChecks.QuarterTurnsAndMirrorsDrawExactlyWhatTheGeometryTransformedOnTheCpuDraws(() => new SoftwareRenderer());

    [TestMethod]
    public void ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers() =>
        TransformChecks.ATurnedSkewedOrUnevenlyScaledShapeCoversWhatItsGeometryCovers(() => new SoftwareRenderer());

    [TestMethod]
    public void ClipsInDifferentFramesConfineWhatTheyHoldTogether() =>
        TransformChecks.ClipsInDifferentFramesConfineWhatTheyHoldTogether(() => new SoftwareRenderer());

    [TestMethod]
    public void WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored() =>
        TransformChecks.WhatAQuarterTurnOrMirrorDrawsIsWhatItDrawsTurnedOrMirrored(() => new SoftwareRenderer());

    [TestMethod]
    public void TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem() =>
        TransformChecks.TurnedSpritesSampleTheirTexelsWhereTheTurnPutsThem(() => new SoftwareRenderer());

    [TestMethod]
    public void APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames() =>
        TransformChecks.APathAndALayerUnderATurnAreDrawnTurnedAndClippedByClipsInTwoFrames(() => new SoftwareRenderer());

    [TestMethod]
    public void WhatANodePaintsUnderATurnAndAClipIsDrawnTurnedAndClippedInItsFrame()
    {
        // Painted through the paint context: a turn about the canvas's centre, a rounded clip inside it, and a quad larger
        // than the clip. The clip becomes an entry in the turned frame, and the quad is drawn where the map puts it.
        AffineTransform turn = AffineTransform.CreateRotationDegrees(-25, new Point(32, 32));
        var clipRect = new Rect(12, 16, 40, 30);
        var clipRadii = new CornerRadii(6);
        var canvas = new Canvas(Size, Size, ctx =>
        {
            PaintContext.TransformState saved = ctx.PushTransform(turn);
            if (ctx.PushClip(clipRect, clipRadii))
            {
                ctx.FillRect(new Rect(0, 0, Size, Size), Color.White);
                ctx.PopClip();
            }

            ctx.PopTransform(saved);
        });
        using var ui = Harness.Open(() => canvas, Size, Size);

        Scene scene = ui.Scene;
        Assert.AreEqual(1, scene.Quads.Length);
        ref readonly ClipRect entry = ref scene.Clips[(int)scene.Quads[0].Clip];
        Assert.IsFalse(entry.Frame.IsIdentity, "a clip pushed under a turn keeps its own frame");
        Assert.IsFalse(entry.Transform.IsScaleTranslate);

        Assert.IsTrue(turn.TryInvert(out AffineTransform inverse));
        using var software = new SoftwareRenderer();
        TransformChecks.AssertCoverage(TransformChecks.Render(software, scene, Color.Transparent), (x, y) =>
        {
            Point p = inverse.Map(new Point(x, y));
            return TransformChecks.InsideRoundedRect(p.X, p.Y, clipRect, clipRadii);
        }, "painted under a turn");
    }

}
