using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Accessibility;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>
/// Hit testing, pointer coordinates and bounds follow every transform a node is drawn through (<c>.Translate</c>,
/// <c>.Scale</c>, <c>.Rotate</c>, <c>.Transform</c>), as shown; popups are anchored where their anchor settles.
/// </summary>
[TestClass]
public sealed class TransformHitTestTests
{
    private const int Size = 64;

    // Each node below is laid out at (17, 17).
    private static Node At17(Node node) => Column(node).Padding(17).Width(Size).Height(Size);

    private static Node? Hit(Harness ui, float x, float y) => ui.Host.HitTest(new Point(x, y));

    [TestMethod]
    public void EveryKindOfTransformMovesWhereANodeIsHit()
    {
        var cases = new (string What, Func<StackLayout, StackLayout> Styled, float Width, float Height, Point[] Hits, Point[] Misses)[]
        {
            ("moved right", n => n.Translate(20, 0), 10, 10, [new(40, 20)], [new(20, 20)]),
            ("scaled about its centre", n => n.Scale(2), 10, 10, [new(13, 13), new(30, 30)], [new(10, 10)]),
            ("turned a quarter", n => n.Rotate(90), 30, 10, [new(32, 9), new(32, 35)], [new(20, 22), new(44, 22)]),
            ("stretched on one axis", n => n.Scale(0.5f, 3), 30, 10, [new(32, 9)], [new(20, 22)]),
            // x' = x + y about the centre (27, 27): the top row moves left, the bottom row right.
            ("skewed", n => n.Transform(new AffineTransform(1, 0, 1, 1, 0, 0)), 20, 20, [new(12, 19), new(42, 35)], [new(35, 19), new(19, 35)]),
        };

        foreach ((string what, Func<StackLayout, StackLayout> styled, float width, float height, Point[] hits, Point[] misses) in cases)
        {
            StackLayout node = null!;
            using var ui = Harness.Open(() => At17(node = styled(Stack().Width(width).Height(height).Background(Color.Rgb(255, 0, 0)))), Size, Size);
            foreach (Point p in hits)
                Assert.AreSame(node, Hit(ui, p.X, p.Y), $"{what}: hit at {p.X}, {p.Y}");
            foreach (Point p in misses)
                Assert.AreNotSame(node, Hit(ui, p.X, p.Y), $"{what}: missed at {p.X}, {p.Y}");
        }
    }

    [TestMethod]
    public void ANodeItsTransformFlattensIsNotHit()
    {
        foreach ((string what, Func<StackLayout, StackLayout> styled) in new (string, Func<StackLayout, StackLayout>)[]
        {
            ("scale zero", n => n.Scale(0)),
            ("scale zero across", n => n.Scale(0, 1)),
            ("a matrix with no area", n => n.Transform(new AffineTransform(1, 1, 1, 1, 0, 0))),
        })
        {
            StackLayout node = null!;
            using var ui = Harness.Open(() => At17(node = styled(Stack(Stack().Width(10).Height(10)).Width(20).Height(20))), Size, Size);
            Assert.IsFalse(node.IsAncestorOrSelf(Hit(ui, 27, 27)), what);
        }
    }

    [TestMethod]
    public void ATurnedNodesChildrenAreHitWhereTheTurnDrawsThem()
    {
        StackLayout child = null!;
        Node bar = null!;
        using var ui = Harness.Open(
            () => At17(bar = Row(child = Stack().Width(10).Height(10)).Width(30).Height(10).Rotate(90)), Size, Size);
        // The child at the bar's left end is turned to its top: x 27–37, y 7–17.
        Assert.AreSame(child, Hit(ui, 32, 10), "the child, turned to the top");
        Assert.AreSame(bar, Hit(ui, 32, 30), "the bar below it");
        Assert.IsFalse(bar.IsAncestorOrSelf(Hit(ui, 20, 20)), "where the child is laid out");
    }

    [TestMethod]
    public void PointsConvertBetweenTheWindowAndATurnedNodeWhereItIsDrawn()
    {
        StackLayout bar = null!;
        using var ui = Harness.Open(() => At17(bar = Stack().Width(30).Height(10).Rotate(90)), Size, Size);
        Assert.AreEqual(new Rect(27, 7, 10, 30), bar.BoundsInWindow);
        Point local = bar.PointFromWindow(new Point(32, 7));
        Assert.AreEqual(0f, local.X, 1e-4f);
        Assert.AreEqual(5f, local.Y, 1e-4f);
        Point window = bar.PointToWindow(new Point(30, 10));
        Assert.AreEqual(27f, window.X, 1e-4f, "the bottom right corner, turned to the bottom left");
        Assert.AreEqual(37f, window.Y, 1e-4f);
    }

    [TestMethod]
    public void ADragOnATurnedNodeGivesThePointerInItsOwnCoordinates()
    {
        var positions = new List<Point>();
        StackLayout bar = null!;
        using var ui = Harness.Open(
            () => At17(bar = Stack().Width(30).Height(10).Background(Color.Rgb(255, 0, 0)).Rotate(90).Draggable(e => positions.Add(e.Position), threshold: 0)),
            Size, Size);
        ui.Window.Move(32, 9);
        ui.Window.Down(32, 9);
        ui.Window.Move(32, 29);
        ui.Window.Up(32, 29);
        // Down the window is along the bar, from its start (2 from its left end) to 22.
        Point last = positions[^1];
        Assert.AreEqual(22f, last.X, 1e-3f);
        Assert.AreEqual(5f, last.Y, 1e-3f);
    }

    [TestMethod]
    public void APopupIsAnchoredWhereItsAnchorSettles()
    {
        var open = new Signal<bool>(false);
        var shift = new Signal<float>(0);
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(
            box = Stack(ShowPopup(() => open.Value, () => Stack().Width(20).Height(20)))
                .Width(40).Height(20)
                .Translate(() => new Point(0, shift.Value))
                .Transition(StyleProperties.Translation, Motion.Milliseconds(64))).Padding(20));

        shift.Value = 100;
        open.Value = true;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsLessThan(120f, box.BoundsInWindow.Y, "part of the way down");
        TestPopup popup = ui.Window.Popups[0];
        Assert.AreEqual(new Rect(20, 120, 40, 20), popup.Request.Anchor, "beside where the box settles");
        ui.Settle();
        Assert.AreEqual(new Rect(20, 120, 40, 20), box.BoundsInWindow);
    }

    [TestMethod]
    public void AnElementIsReportedWhereItsNodeIsDrawnTurnedSkewedOrScaledAboutItsOrigin()
    {
        var cases = new (string What, Func<StackLayout, StackLayout> Styled, Rect Bar, Rect Child)[]
        {
            // The child, 10 × 10 at the bar's left end, turns with it to its top.
            ("turned", n => n.Rotate(90), new Rect(27, 7, 10, 30), new Rect(27, 7, 10, 10)),
            ("scaled across about its corner", n => n.TransformOrigin(0, 0).Scale(2, 1), new Rect(17, 17, 60, 10), new Rect(17, 17, 20, 10)),
            // x' = x + y about the centre (32, 22).
            ("skewed", n => n.Transform(new AffineTransform(1, 0, 1, 1, 0, 0)), new Rect(12, 17, 40, 10), new Rect(12, 17, 20, 10)),
        };

        foreach ((string what, Func<StackLayout, StackLayout> styled, Rect bar, Rect child) in cases)
        {
            using var ui = Harness.Open(() => At17(styled(
                Stack(Stack().Width(10).Height(10).AccessibleName("Child").Role(SemanticRole.Image))
                    .Width(30).Height(10).AccessibleName("Bar").Role(SemanticRole.Group))), Size, Size);
            SemanticTreeTests.Activate(ui);
            AccessibleElement root = ui.Host.ReadAccessibility()!;
            AssertRect(bar, root.DescendantsAndSelf().Single(e => e.Name == "Bar").Bounds, what + ", the bar");
            AssertRect(child, root.DescendantsAndSelf().Single(e => e.Name == "Child").Bounds, what + ", its child");
        }

        static void AssertRect(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.X, actual.X, 1e-3f, what + ": " + actual);
            Assert.AreEqual(expected.Y, actual.Y, 1e-3f, what + ": " + actual);
            Assert.AreEqual(expected.Width, actual.Width, 1e-3f, what + ": " + actual);
            Assert.AreEqual(expected.Height, actual.Height, 1e-3f, what + ": " + actual);
        }
    }

    [TestMethod]
    public void AnElementFollowsATurnAsItChangesAndWhenItEnds()
    {
        var angle = new Signal<float>(90);
        using var ui = Harness.Open(() => At17(Stack().Width(30).Height(10).AccessibleName("Bar").Role(SemanticRole.Group).Rotate(() => angle.Value)), Size, Size);
        SemanticTreeTests.Activate(ui);
        Assert.AreEqual(new Rect(27, 7, 10, 30), Bar().Bounds);
        angle.Value = 0;
        SemanticTreeTests.Settle(ui);
        Assert.AreEqual(new Rect(17, 17, 30, 10), Bar().Bounds);

        AccessibleElement Bar() => ui.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Bar");
    }

    [TestMethod]
    public void AMovedNodeIsHoveredAgainWhenThePointerNextMovesNotEachFrameItMoves()
    {
        // Hover is not taken again when only a transform changes (a node that shrinks when hovered would otherwise flicker
        // at its edge); the next move of the pointer, or a layout, takes it.
        var shift = new Signal<float>(0);
        StackLayout box = null!;
        using var ui = Harness.Open(() => At17(box = Stack().Width(20).Height(20).Translate(() => new Point(shift.Value, 0)).Hover(s => s.Opacity(0.5f))), Size, Size);
        ui.Window.Move(27, 27);
        ui.Settle();
        Assert.IsTrue(box.IsHovered);
        shift.Value = 30;
        ui.Settle();
        Assert.IsTrue(box.IsHovered, "a transform alone");
        ui.Window.Move(27, 27);
        Assert.IsFalse(box.IsHovered, "the pointer's next move");
        ui.Window.Move(55, 27);
        Assert.IsTrue(box.IsHovered, "where it is drawn");
    }
}
