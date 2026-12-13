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

    [TestMethod]
    public void ClipsNestedInAnyNumberOfFramesAndInsideRoundedCornersKeepEveryShape()
    {
        // Six squares, each pushed under one more turn about the centre: each clip is an entry of its own frame chained to
        // the one around it, and what they hold is inside all six.
        var square = new Rect(12, 12, 40, 40);
        AffineTransform step = AffineTransform.CreateRotationDegrees(13, new Point(32, 32));
        var turned = new Canvas(Size, Size, ctx =>
        {
            var saved = new PaintContext.TransformState[6];
            for (int i = 0; i < saved.Length; i++)
            {
                saved[i] = ctx.PushTransform(step);
                Assert.IsTrue(ctx.PushClip(square, default));
            }

            ctx.FillRect(new Rect(-32, -32, 2 * Size, 2 * Size), Color.White);
            for (int i = saved.Length - 1; i >= 0; i--)
            {
                ctx.PopClip();
                ctx.PopTransform(saved[i]);
            }
        });
        using (var ui = Harness.Open(() => turned, Size, Size))
        {
            using var software = new SoftwareRenderer();
            TransformChecks.AssertCoverage(TransformChecks.Render(software, ui.Scene, Color.Transparent), (x, y) =>
            {
                AffineTransform map = AffineTransform.Identity;
                for (int i = 0; i < 6; i++)
                {
                    map = step * map;
                    Assert.IsTrue(map.TryInvert(out AffineTransform inverse));
                    Point p = inverse.Map(new Point(x, y));
                    if (!TransformChecks.InsideRoundedRect(p.X, p.Y, square, default))
                        return false;
                }

                return true;
            }, "six clips in six frames", edgeTolerance: 0.25f); // Coverages multiply: at the intersection's many corners two ramps share a pixel.
        }

        // Untransformed: a clip inside a rounded one keeps that one's corners, and a rounded clip cut by a plain one keeps
        // its own corners where they are, not on the corners of the cut.
        var outer = new Rect(6, 6, 40, 40);
        var outerRadii = new CornerRadii(14);
        var inner = new Rect(24, 24, 36, 36);
        var innerRadii = new CornerRadii(10);
        var nested = new Canvas(Size, Size, ctx =>
        {
            Assert.IsTrue(ctx.PushClip(outer, outerRadii));
            Assert.IsTrue(ctx.PushClip(new Rect(0, 0, 30, Size), default));
            ctx.FillRect(new Rect(0, 0, Size, Size), Color.White);
            ctx.PopClip();
            ctx.PopClip();
            Assert.IsTrue(ctx.PushClip(new Rect(0, 0, 50, 50), default));
            Assert.IsTrue(ctx.PushClip(inner, innerRadii));
            ctx.FillRect(new Rect(0, 0, Size, Size), Color.White);
            ctx.PopClip();
            ctx.PopClip();
        });
        using (var ui = Harness.Open(() => nested, Size, Size))
        {
            using var software = new SoftwareRenderer();
            TransformChecks.AssertCoverage(TransformChecks.Render(software, ui.Scene, Color.Transparent), (x, y) =>
                (TransformChecks.InsideRoundedRect(x, y, outer, outerRadii) && x < 30) ||
                (TransformChecks.InsideRoundedRect(x, y, inner, innerRadii) && x < 50 && y < 50),
                "nested in a rounded clip, and rounded cut by a plain one");
        }
    }

    // A turn about (64, 0) by a quarter: (70, 20, 10, 10), outside a 64 × 64 window, is drawn at (34, 6, 10, 10) in it.
    private static readonly AffineTransform QuarterAboutTopRight = AffineTransform.CreateRotationDegrees(90, new Point(64, 0));

    [TestMethod]
    public void WhatIsPaintedAfterATurnInOneNodeIsOrderedWhereTheTurnDrawsIt()
    {
        // A line, then under the turn a quad whose upright box lies far from the line but that the turn draws over it: the
        // quad is painted later and covers the line, although lines are drawn after quads where nothing overlaps.
        Assert.AreEqual(new Rect(34, 6, 10, 10), QuarterAboutTopRight.MapBounds(new Rect(70, 20, 10, 10)));
        var canvas = new Canvas(Size, Size, ctx =>
        {
            ctx.DrawUnderline(30, 9, 20, 4, Color.Rgb(0, 0, 255));
            PaintContext.TransformState saved = ctx.PushTransform(QuarterAboutTopRight);
            ctx.FillRect(new Rect(70, 20, 10, 10), Color.Rgb(255, 0, 0));
            ctx.PopTransform(saved);
        });
        using var ui = Harness.Open(() => canvas, Size, Size);
        AssertPixel(ui.Scene, 39, 11, Color.Rgb(255, 0, 0), "the quad over the line");
        AssertPixel(ui.Scene, 32, 11, Color.Rgb(0, 0, 255), "the line beside the quad");
    }

    [TestMethod]
    public void WhatATurnBringsIntoAClipFromOutsideItIsDrawn()
    {
        // Upright, the quad lies outside the clipping viewport; turned, inside it.
        var canvas = new Canvas(Size, Size, ctx =>
        {
            PaintContext.TransformState saved = ctx.PushTransform(QuarterAboutTopRight);
            ctx.FillRect(new Rect(70, 20, 10, 10), Color.Rgb(255, 0, 0));
            ctx.PopTransform(saved);
        });
        using var ui = Harness.Open(() => Stack(canvas).Clip().Width(Size).Height(Size), Size, Size);
        AssertPixel(ui.Scene, 39, 11, Color.Rgb(255, 0, 0), "the turned quad");
    }

    [TestMethod]
    public void EveryChildUnderATurnAndEveryTurnPushedBeforeThemIsPlacedThroughAll()
    {
        // Two children under one turn, each outside the clipping viewport upright and inside it turned.
        var one = new TurnHost([QuarterAboutTopRight], (new Point(70, 20), Color.Rgb(255, 0, 0)), (new Point(70, 40), Color.Rgb(0, 160, 0)));
        using (var ui = Harness.Open(() => Stack(one).Clip().Width(Size).Height(Size), Size, Size))
        {
            AssertPixel(ui.Scene, 39, 11, Color.Rgb(255, 0, 0), "the first child");
            AssertPixel(ui.Scene, 19, 11, Color.Rgb(0, 160, 0), "the second child");
        }

        // Two turns pushed one inside the other before the children: a half turn about the first child's centre, inside
        // the quarter turn. The second child is drawn at (54, 6, 10, 10), through both.
        AffineTransform half = AffineTransform.CreateRotationDegrees(180, new Point(75, 25));
        Assert.AreEqual(new Rect(54, 6, 10, 10), (half * QuarterAboutTopRight).MapBounds(new Rect(70, 40, 10, 10)));
        var two = new TurnHost([QuarterAboutTopRight, half], (new Point(70, 20), Color.Rgb(255, 0, 0)), (new Point(70, 40), Color.Rgb(0, 160, 0)));
        using (var ui = Harness.Open(() => Stack(two).Clip().Width(Size).Height(Size), Size, Size))
        {
            AssertPixel(ui.Scene, 39, 11, Color.Rgb(255, 0, 0), "the first child, through both turns");
            AssertPixel(ui.Scene, 59, 11, Color.Rgb(0, 160, 0), "the second child, through both turns");
        }
    }

    [TestMethod]
    public void AWarmFrameOfTurnedQuadsPathsClipsAndLayersAllocatesNothingInTheSoftwareRenderer()
    {
        var scene = new Scene();
        using var renderer = new SoftwareRenderer();
        renderer.Resize(new PixelSize(Size, Size));
        AffineTransform turn = AffineTransform.CreateRotationDegrees(-28, new Point(32, 32));
        Assert.IsTrue(turn.TryInvert(out AffineTransform inverse));
        Point[] points = [new(0, 34), new(58, 0), new(48, 56)];

        void Frame(float angle)
        {
            scene.Clear();
            AffineTransform t = AffineTransform.CreateRotationDegrees(angle, new Point(32, 32));
            uint outer = scene.AddClip(new ClipRect { Bounds = new Rect(4, 8, 56, 50), CornerRadii = new CornerRadii(12) });
            uint clip = scene.AddClip(new ClipRect
            {
                Bounds = new Rect(4, 8, 56, 50), Transform = new DrawTransform(t), Shape = new Rect(10, 14, 44, 30),
                Frame = new DrawTransform(inverse), Outer = outer,
            });
            scene.Add(new Quad { Clip = clip, Bounds = new Rect(8, 12, 40, 30), Background = Color.Rgb(200, 40, 40), CornerRadii = new CornerRadii(6), BorderWidths = new Edges(2), BorderColor = Color.White });
            scene.Add(new PathFill { Clip = clip, Bounds = new Rect(2, 6, 58, 56), Color = Color.White }, [new PathPiece(3, false, 1f)], points);
            scene.PushLayer(new LayerOptions { Clip = clip, Opacity = 0.5f, HasShape = true, Shape = new ClipRect { Bounds = new Rect(8, 18, 48, 28), CornerRadii = new CornerRadii(7) } });
            scene.Add(new Quad { Bounds = new Rect(0, 0, Size, Size), Background = Color.Rgb(40, 40, 220) });
            scene.PopLayer();
            scene.Finish();
            renderer.Render(scene, Color.Black);
        }

        Allocations.AssertNone(8, i => Frame(-28 + i));
    }

    private static void AssertPixel(Scene scene, int x, int y, Color expected, string what)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = TransformChecks.Render(software, scene, Color.Black);
        int i = (y * Size + x) * 4;
        var actual = Color.Rgb(pixels[i], pixels[i + 1], pixels[i + 2]);
        Assert.AreEqual(expected, actual, $"{what} at ({x}, {y})");
    }

    /// <summary>A layout that places squares where it is told and paints them through transforms it pushes around them.</summary>
    private sealed class TurnHost : Fuju.Layout
    {
        private readonly AffineTransform[] _turns;
        private readonly Point[] _at;

        public TurnHost(AffineTransform[] turns, params (Point At, Color Color)[] squares)
        {
            _turns = turns;
            _at = squares.Select(s => s.At).ToArray();
            foreach ((Point _, Color color) in squares)
                AddChild(new Square(color));
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            for (int i = 0; i < children.Count; i++)
            {
                children[i].Measure(new Constraints(0, 10, 0, 10));
                children[i].Place(_at[i].X, _at[i].Y);
            }

            return new Size(TransformTests.Size, TransformTests.Size);
        }

        protected internal override void PaintChildren(PaintContext context)
        {
            var saved = new PaintContext.TransformState[_turns.Length];
            for (int i = 0; i < _turns.Length; i++)
                saved[i] = context.PushTransform(_turns[i]);
            base.PaintChildren(context);
            for (int i = _turns.Length - 1; i >= 0; i--)
                context.PopTransform(saved[i]);
        }
    }

    private sealed class Square(Color color) : Node
    {
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(10, 10));

        protected override void PaintContent(PaintContext context) => context.FillRect(new Rect(0, 0, 10, 10), color);
    }
}
