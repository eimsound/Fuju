using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class DirectionTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    private static Harness OpenMirrored(Func<Node> content, float width = 200, float height = 100)
    {
        Harness ui = Harness.Open(content, width, height);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        return ui;
    }

    [TestMethod]
    public void ARowFlowsFromTheStartEdgeInBothDirections()
    {
        StackLayout a = Box(30, 10), b = Box(20, 10);
        using var ui = Harness.Open(() => Row(a, b).Gap(10), width: 200, height: 50);
        Assert.AreEqual(0, a.Position.X);
        Assert.AreEqual(40, b.Position.X);

        ui.Host.Direction = LayoutDirection.RightToLeft;
        Assert.IsTrue(ui.Window.FramePending, "Changing the window's direction asks for a frame.");
        ui.Settle();
        Assert.AreEqual(170, a.Position.X, "The first child is at the right edge.");
        Assert.AreEqual(140, b.Position.X);
        Assert.AreEqual(LayoutDirection.RightToLeft, a.ResolvedDirection);
    }

    [TestMethod]
    public void TheWindowDescriptionSetsTheStartingDirection()
    {
        var platform = new TestPlatform();
        StackLayout a = Box(30, 10);
        WindowHost host = WindowHost.Open(platform, new Window("Test", new Size(100, 50), () => Row(a)) { Direction = LayoutDirection.RightToLeft });
        platform.Windows[0].Settle();
        Assert.AreEqual(LayoutDirection.RightToLeft, host.Direction);
        Assert.AreEqual(70, a.Position.X);
        host.Close();
    }

    [TestMethod]
    [DataRow(false, 10f)]
    [DataRow(true, 30f)]
    public void StartPaddingIsOnTheStartEdge(bool mirrored, float expectedX)
    {
        StackLayout a = Box(20, 10);
        StackLayout padded = null!;
        using var ui = Harness.Open(() => Column(padded = Stack(a).Padding(start: 10, top: 2, end: 30, bottom: 4)).AlignItems(Align.Start), width: 200, height: 100);
        if (mirrored)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        Assert.AreEqual(new Size(60, 16), padded.Size);
        Assert.AreEqual(new Point(expectedX, 2), a.Position);
        Assert.AreEqual(mirrored ? 140 : 0, padded.Position.X, "Start alignment in a column is the start edge.");
    }

    [TestMethod]
    [DataRow(Align.Start, 160f)]
    [DataRow(Align.Center, 80f)]
    [DataRow(Align.End, 0f)]
    public void ColumnAlignmentIsMirrored(Align alignment, float expectedX)
    {
        StackLayout a = Box(40, 10);
        using var ui = OpenMirrored(() => Column(a).AlignItems(alignment));
        Assert.AreEqual(expectedX, a.Position.X);
    }

    [TestMethod]
    [DataRow(Justify.Start, 170f, 140f)]
    [DataRow(Justify.End, 30f, 0f)]
    [DataRow(Justify.SpaceBetween, 170f, 0f)]
    public void RowJustificationIsMirrored(Justify justify, float firstX, float secondX)
    {
        StackLayout a = Box(30, 10), b = Box(30, 10);
        using var ui = OpenMirrored(() => Row(a, b).Justify(justify));
        Assert.AreEqual(firstX, a.Position.X);
        Assert.AreEqual(secondX, b.Position.X);
    }

    [TestMethod]
    public void StackAlignmentIsMirrored()
    {
        StackLayout start = Box(20, 10), end = Box(20, 10).AlignSelf(Align.End, Align.Start), centre = Box(20, 10).AlignSelf(Align.Center);
        using var ui = OpenMirrored(() => Stack(start, end, centre).AlignItems(Align.Start));
        Assert.AreEqual(180, start.Position.X);
        Assert.AreEqual(0, end.Position.X);
        Assert.AreEqual(90, centre.Position.X);
    }

    [TestMethod]
    public void ASubtreeCanSetItsOwnDirection()
    {
        StackLayout outerA = Box(10, 10), innerA = Box(10, 10), innerB = Box(10, 10);
        RowLayout inner = null!;
        using var ui = Harness.Open(
            () => Row(outerA, inner = Row(innerA, innerB).Direction(LayoutDirection.LeftToRight)).Direction(LayoutDirection.RightToLeft),
            width: 100, height: 20);

        Assert.AreEqual(90, outerA.Position.X, "The outer row is mirrored.");
        Assert.AreEqual(70, inner.Position.X);
        Assert.AreEqual(0, innerA.Position.X, "The inner row flows left to right inside its box.");
        Assert.AreEqual(10, innerB.Position.X);
        Assert.AreEqual(LayoutDirection.LeftToRight, innerA.ResolvedDirection);
        Assert.AreEqual(LayoutDirection.RightToLeft, outerA.ResolvedDirection);

        inner.FlowDirection = LayoutDirection.Inherit;
        ui.Settle();
        Assert.AreEqual(10, innerA.Position.X, "Inheriting again mirrors the inner row too.");
        Assert.AreEqual(0, innerB.Position.X);
    }

    [TestMethod]
    public void ADirectionChangeReachesCleanDescendants()
    {
        // The inner row is clean and its constraints do not change; only the direction does.
        StackLayout a = Box(10, 10), b = Box(10, 10);
        RowLayout outer = null!, inner = null!;
        StackLayout box = null!;
        using var ui = Harness.Open(() => outer = Row(box = Stack(inner = Row(a, b)).Width(50)), width: 100, height: 20);
        Assert.AreEqual(10, b.Position.X);

        outer.FlowDirection = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(50, box.Position.X);
        Assert.AreEqual(30, inner.Position.X, "Start-aligned in the 50-wide box: at its right edge.");
        Assert.AreEqual(10, a.Position.X);
        Assert.AreEqual(0, b.Position.X);
    }

    [TestMethod]
    public void ARelayoutBoundaryKeepsTheInheritedDirection()
    {
        TextNode text = null!;
        StackLayout boundary = null!;
        using var ui = OpenMirrored(() => Row(boundary = Stack(text = Text("ab")).Width(100).Height(20)));
        Assert.AreEqual(86, text.Position.X, "Two glyphs of 7 at the start (right) edge of the box.");

        text.Content = "abcd";
        ui.Settle();
        Assert.AreEqual(72, text.Position.X, "Laid out on its own, the boundary still runs right to left.");
        Assert.AreEqual(LayoutDirection.RightToLeft, boundary.ResolvedDirection);
    }

    [TestMethod]
    public void HitTestingFollowsTheMirroredPositions()
    {
        int clicked = 0;
        StackLayout first = Box(50, 20).Clickable(() => clicked = 1), second = Box(50, 20).Clickable(() => clicked = 2);
        using var ui = OpenMirrored(() => Row(first, second));
        Assert.AreSame(first, ui.Host.HitTest(new Point(190, 10)));
        Assert.AreSame(second, ui.Host.HitTest(new Point(110, 10)));
        Assert.IsInstanceOfType<RowLayout>(ui.Host.HitTest(new Point(50, 10)), "Nothing but the row is on the left.");

        ui.Window.Click(190, 10);
        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void PaintingUsesTheMirroredPositions()
    {
        Color red = new(1, 0, 0, 1);
        using var ui = OpenMirrored(() => Row(Box(30, 10).Background(red)).Padding(start: 5));
        Quad quad = ui.Scene.Quads.ToArray().Single(q => q.Background == red);
        Assert.AreEqual(new Rect(165, 0, 30, 10), quad.Bounds);
    }

    [TestMethod]
    public void TextInAWideNodeStartsAtTheStartEdge()
    {
        TextNode text = null!;
        using var ui = OpenMirrored(() => Column(text = Text("ab").Padding(start: 4)).AlignItems(Align.Stretch));
        Assert.AreEqual(200, text.Size.Width);

        // The glyphs (7 wide each at 14 px) end at the start padding on the right.
        MonoSprite[] glyphs = ui.Scene.MonoSprites.ToArray();
        Assert.HasCount(2, glyphs);
        Assert.AreEqual(182, glyphs[0].Bounds.X);
        Assert.AreEqual(189, glyphs[1].Bounds.X);
    }

    [TestMethod]
    public void ShowAndForContentIsMirroredByTheEnclosingRow()
    {
        var items = new StateList<int> { 1, 2 };
        StackLayout first = Box(10, 10);
        using var ui = OpenMirrored(() => Row(first, For(() => items, i => i, i => Box(10 * i, 10)), Show(() => true, () => Box(5, 5))));
        StackLayout[] boxes = ui.All<StackLayout>().ToArray();
        Assert.AreEqual(190, first.Position.X);
        Assert.AreEqual(180, boxes[1].Position.X);
        Assert.AreEqual(160, boxes[2].Position.X);
        Assert.AreEqual(155, boxes[3].Position.X);
    }

    [TestMethod]
    public void TabOrderIsTreeOrderInMirroredLayout()
    {
        StackLayout first = Box(20, 20).Clickable(() => { }), second = Box(20, 20).Clickable(() => { });
        using var ui = OpenMirrored(() => Row(first, second));
        Assert.IsGreaterThan(second.Position.X, first.Position.X);
        ui.Window.Tab();
        Assert.IsTrue(first.IsFocused, "The first child in the tree, on the right, comes first.");
        ui.Window.Tab();
        Assert.IsTrue(second.IsFocused);
    }

    [TestMethod]
    public void InsetsResolveToPhysicalEdges()
    {
        var insets = new Insets(1, 2, 3, 4);
        Assert.AreEqual(new Edges(1, 2, 3, 4), insets.Resolve(LayoutDirection.LeftToRight));
        Assert.AreEqual(new Edges(3, 2, 1, 4), insets.Resolve(LayoutDirection.RightToLeft));
        Assert.AreEqual(new Edges(1, 2, 3, 4), insets.Resolve(LayoutDirection.Inherit));
        Assert.AreEqual(4, insets.Horizontal);
        Assert.AreEqual(6, insets.Vertical);
        Assert.AreEqual(new Insets(5, 6, 5, 6), new Insets(5, 6));
    }
}
