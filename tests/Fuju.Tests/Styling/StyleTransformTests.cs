using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using Fuju.TestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>
/// A node's own transform (<see cref="Style.Translate"/>, <see cref="Style.Scale(float, float)"/>,
/// <see cref="Style.Rotate"/>, <see cref="Style.Transform"/> about <see cref="Style.TransformOrigin"/>): what it draws,
/// what it replays while it animates, and what a paint sink is given.
/// </summary>
[TestClass]
public sealed class StyleTransformTests
{
    private const int Size = 64;
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    // Each node below is laid out at (17, 17); a 30 × 10 bar's centre is (32, 22).
    private static Node At17(Node node) => Column(node).Padding(17).Width(Size).Height(Size);

    [TestMethod]
    public void ARotatedNodeIsDrawnTurnedAboutItsCentre()
    {
        using var ui = Harness.Open(() => At17(Stack().Width(30).Height(10).Background(Red).Rotate(90)), Size, Size);
        // Turned a quarter about (32, 22): x 27–37, y 7–37.
        AssertPixel(ui, 32, 9, Red, "above the upright bar");
        AssertPixel(ui, 32, 35, Red, "below the upright bar");
        AssertPixel(ui, 20, 22, Color.Black, "the upright bar's left end");
        AssertPixel(ui, 44, 22, Color.Black, "the upright bar's right end");
    }

    [TestMethod]
    public void ATransformOriginIsThePointATurnIsAbout()
    {
        using var ui = Harness.Open(
            () => At17(Stack().Width(30).Height(10).Background(Red).TransformOrigin(0, 0).Rotate(90)), Size, Size);
        // Turned a quarter about its top left corner (17, 17): x 7–17, y 17–47.
        AssertPixel(ui, 12, 40, Red, "below and left of the corner");
        AssertPixel(ui, 25, 22, Color.Black, "the upright bar");
    }

    [TestMethod]
    public void AScaleOfMinusOneMirrorsANode()
    {
        using var ui = Harness.Open(
            () => At17(Row(Stack().Width(15).Height(10).Background(Red), Stack().Width(15).Height(10).Background(Green)).Scale(-1, 1)),
            Size, Size);
        AssertPixel(ui, 40, 22, Red, "the left half, mirrored to the right");
        AssertPixel(ui, 24, 22, Green, "the right half, mirrored to the left");
    }

    [TestMethod]
    public void AnUnevenScaleStretchesANodeAboutItsCentre()
    {
        using var ui = Harness.Open(() => At17(Stack().Width(30).Height(10).Background(Red).Scale(0.5f, 3)), Size, Size);
        // x 24.5–39.5, y 7–37.
        AssertPixel(ui, 32, 9, Red, "stretched up");
        AssertPixel(ui, 32, 35, Red, "stretched down");
        AssertPixel(ui, 20, 22, Color.Black, "narrowed from the left");
        AssertPixel(ui, 43, 22, Color.Black, "narrowed from the right");
    }

    [TestMethod]
    public void AMatrixSkewsANodeAboutItsCentre()
    {
        // x' = x + y about the centre (32, 32) of a 20 × 20 square at (22, 22): its top row moves left by ten, its bottom
        // row right by ten.
        var skew = new AffineTransform(1, 0, 1, 1, 0, 0);
        using var ui = Harness.Open(
            () => Column(Stack().Width(20).Height(20).Background(Red).Transform(skew)).Padding(22).Width(Size).Height(Size),
            Size, Size);
        AssertPixel(ui, 17, 24, Red, "the top row, moved left");
        AssertPixel(ui, 40, 24, Color.Black, "the top row's right end, moved away");
        AssertPixel(ui, 47, 40, Red, "the bottom row, moved right");
        AssertPixel(ui, 24, 40, Color.Black, "the bottom row's left end, moved away");
    }

    [TestMethod]
    public void TransformsComposeInOneOrderWhateverOrderTheyAreSetIn()
    {
        // Moved, then turned, in either order of the calls: moved after the turn, by (10, 0) in the coordinates around.
        Node Bar(bool turnFirst)
        {
            StackLayout bar = Stack().Width(30).Height(10).Background(Red);
            return turnFirst ? bar.Rotate(90).Translate(10, 0) : bar.Translate(10, 0).Rotate(90);
        }

        foreach (bool turnFirst in new[] { true, false })
        {
            using var ui = Harness.Open(() => At17(Bar(turnFirst)), Size, Size);
            AssertPixel(ui, 42, 9, Red, "turned about the centre, then moved right");
            AssertPixel(ui, 32, 9, Color.Black, "where it would be unmoved");
        }
    }

    [TestMethod]
    public void ARotationTransitionPaintsItsSubtreeOnceAndReplaysItTurning()
    {
        StackLayout card = null!;
        using var ui = Harness.Open(() =>
        {
            card = Stack(Stack().Width(10).Height(10).Background(Green))
                .Width(30).Height(10).Background(Red)
                .Hover(s => s.Rotate(90))
                .Transition(StyleProperties.Rotation, Motion.Milliseconds(64));
            return At17(card);
        }, Size, Size);

        Point center = UITest.CenterOf(card);
        ui.Window.Move(center.X, center.Y);
        int frames = 0, turning = 0;
        while (ui.Window.Frame())
        {
            frames++;
            Assert.IsLessThan(40, frames, "the window kept requesting frames");
            PaintContext paint = ui.Host.PaintContext!;
            // The first frame paints the card at its end, upright; the others replay it and only turn the transform.
            if (frames > 1)
            {
                Assert.AreEqual(2, paint.PaintedNodes, "frame " + frames + ": only the card and the column holding it paint");
                Assert.IsGreaterThanOrEqualTo(1, paint.ReplayedNodes, "frame " + frames + ": the card's child replays");
            }

            DrawTransform shown = ui.Scene.Clips[(int)FindQuad(ui, Red).Clip].Transform;
            if (shown.M12 is > 0.01f and < 0.99f)
                turning++;
        }

        Assert.IsGreaterThan(0, turning, "frames in between show the card part of the way round");
        // Settled a quarter turned: the child at the card's left end is drawn at its top.
        AssertPixel(ui, 32, 9, Green, "the child, turned to the top");
        AssertPixel(ui, 32, 33, Red, "the card, turned downwards");
    }

    [TestMethod]
    public void AUniformNegativeScaleTurnsANodeHalfway()
    {
        using var ui = Harness.Open(
            () => At17(Column(
                Row(Stack().Width(15).Height(5).Background(Red), Stack().Width(15).Height(5)),
                Row(Stack().Width(15).Height(5), Stack().Width(15).Height(5).Background(Green))).Scale(-1)),
            Size, Size);
        AssertPixel(ui, 40, 24, Red, "the top left quarter, turned to the bottom right");
        AssertPixel(ui, 24, 19, Green, "the bottom right quarter, turned to the top left");
        AssertPixel(ui, 24, 24, Color.Black, "the bottom left, from the empty top right");
    }

    [TestMethod]
    public void AUniformScaleIsAboutTheTransformOrigin()
    {
        using var ui = Harness.Open(
            () => At17(Stack().Width(10).Height(10).Background(Red).TransformOrigin(0, 0).Scale(2)), Size, Size);
        // From its top left corner (17, 17): 17–37 on both axes.
        AssertPixel(ui, 35, 35, Red, "grown right and down");
        AssertPixel(ui, 15, 15, Color.Black, "nothing grown left or up");
    }

    [TestMethod]
    public void EveryFrameOfTransitionsBetweenTheTwoWaysOfDrawingIsWhatAFullRepaintDraws()
    {
        // Into and out of a turn (drawn through the map, then by moving and scaling again), through a mirror (a scale of
        // one axis passing zero), and a uniform scale about a corner.
        foreach ((string what, Func<StackLayout, StackLayout> styled) in new (string, Func<StackLayout, StackLayout>)[]
        {
            ("turn", n => n.Hover(s => s.Rotate(90)).Transition(StyleProperties.Rotation, Motion.Milliseconds(64))),
            ("turn and scale", n => n.Hover(s => s.Rotate(30).Scale(1.5f)).Transition(StyleProperties.Transform, Motion.Milliseconds(64))),
            ("mirror", n => n.Hover(s => s.Scale(-1, 1)).Transition(StyleProperties.Scale, Motion.Milliseconds(64))),
            ("scale about a corner", n => n.TransformOrigin(0, 0).Hover(s => s.Scale(1.5f)).Transition(StyleProperties.Scale, Motion.Milliseconds(64))),
        })
        {
            foreach (bool sink in new[] { false, true })
            {
                StackLayout card = null!;
                using var ui = Harness.Open(new TestOptions { PaintsIntoSink = sink }, () =>
                    At17(card = styled(Stack(Stack().Width(10).Height(10).Background(Green)).Width(30).Height(10).Background(Red))));
                string where = what + (sink ? ", into a sink" : "");
                ui.Window.Move(UITest.CenterOf(card));
                Settle(ui, where + ", in");
                ui.Window.Move(new Point(1, 1));
                Settle(ui, where + ", out");
            }
        }

        static void Settle(Harness ui, string what)
        {
            if (ui.Window.RecordingSink is not { } sink)
            {
                Assert.IsGreaterThan(1, SettleComparing(ui, what), what + ": frames");
                return;
            }

            int frames = 0;
            while (ui.Window.Frame())
            {
                frames++;
                Assert.IsLessThan(40, frames, what + ": the window kept requesting frames");
                string retained = sink.Describe();
                ui.Host.InvalidatePaint();
                Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
                Assert.AreEqual(retained, sink.Describe(), what + ", frame " + frames);
            }

            Assert.IsGreaterThan(1, frames, what + ": frames");
        }
    }

    [TestMethod]
    public void FramesOfATurnASkewAndAMirrorAndThePointerMovingOverThemAllocateNothing()
    {
        var skew = new AffineTransform(1, 0, 0.5f, 1, 0, 0);
        var cards = new StackLayout[]
        {
            Card().Hover(s => s.Rotate(180)).Transition(StyleProperties.Rotation, Motion.Milliseconds(1_000_000)),
            Card().Hover(s => s.Transform(skew)).Transition(StyleProperties.Matrix, Motion.Milliseconds(1_000_000)),
            Card().Hover(s => s.Scale(-1, 1)).Transition(StyleProperties.Scale, Motion.Milliseconds(1_000_000)),
        };
        using var ui = Harness.Open(() => Column(cards).Gap(40).Padding(40));

        foreach (StackLayout card in cards)
        {
            Point center = UITest.CenterOf(card);
            ui.Window.Move(center.X, center.Y);
            for (int i = 0; i < 4; i++)
                ui.Window.Frame();

            long bytes = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    ui.Window.Move(center.X + (i % 3), center.Y);
                    ui.Window.Frame();
                }

                bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Assert.AreEqual(0, bytes, "hovering card " + Array.IndexOf(cards, card));
            Assert.IsTrue(ui.Window.FramePending, "still running");
            Assert.IsTrue(card.IsHovered);
        }

        static StackLayout Card() => Stack(Text("Card"), Stack().Width(10).Height(10).Background(Green)).Width(80).Height(30).Background(Red);
    }

    [TestMethod]
    public void APaintSinkIsGivenTheNodesWholeMap()
    {
        StackLayout bar = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () =>
            At17(bar = Stack().Width(30).Height(10).Background(Red).Rotate(90)));
        RecordingPaintSink sink = ui.Window.RecordingSink!;
        string described = sink.Describe(bar);
        StringAssert.Contains(described, "PushTransform m=(0,1,-1,0,", described);
    }

    private static Quad FindQuad(Harness ui, Color background)
    {
        foreach (Quad quad in ui.Scene.Quads)
        {
            if (quad.Background == background)
                return quad;
        }

        throw new AssertFailedException("No quad with that background.");
    }

    private static void AssertPixel(Harness ui, int x, int y, Color expected, string what)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = TransformChecks.Render(software, ui.Scene, Color.Black);
        int i = (y * Size + x) * 4;
        var actual = Color.Rgb(pixels[i], pixels[i + 1], pixels[i + 2]);
        Assert.AreEqual(expected, actual, $"{what} at ({x}, {y}): {actual.R},{actual.G},{actual.B}");
    }
}
