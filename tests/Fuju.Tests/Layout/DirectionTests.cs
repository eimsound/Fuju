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
}
