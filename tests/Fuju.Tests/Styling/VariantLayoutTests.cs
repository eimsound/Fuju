using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>
/// A style picked by a function (<c>.Style(() =&gt; on ? A : B)</c>) may set padding, text properties and the cursor:
/// they apply under the node's own and change when the pick changes.
/// </summary>
[TestClass]
public sealed class VariantLayoutTests
{
    private static readonly Style Small = new Style().Padding(new Insets(4, 2, 8, 2)).FontSize(10).Cursor(CursorShape.PointingHand).Background(Color.Rgb(10, 10, 10));
    private static readonly Style Large = new Style().Padding(new Insets(16, 8, 16, 8)).FontSize(20).FontWeight(700).Background(Color.Rgb(0, 100, 0));

    private static CursorShape CursorOver(Harness ui, Node node)
    {
        Point centre = UITest.CenterOf(node);
        ui.Window.Move(centre.X, centre.Y);
        ui.Settle();
        CursorShape shape = ui.Window.Cursor;
        ui.Window.Move(1000, 1000);
        return shape;
    }

    [TestMethod]
    public void PaddingTextAndCursorFollowThePickedStyle()
    {
        var large = new Signal<bool>(false);
        StackLayout chip = null!;
        TextNode label = null!;
        using var ui = Harness.Open(() => Column(chip = Stack(label = Text("Chip")).Style(() => large.Value ? Large : Small)).AlignItems(Align.Start));
        Assert.AreEqual(new Insets(4, 2, 8, 2), chip.ContentPadding);
        Assert.AreEqual(4, label.Position.X);
        Assert.AreEqual(10, label.ResolvedSize);
        Assert.AreEqual(CursorShape.PointingHand, CursorOver(ui, chip));
        float smallWidth = chip.Size.Width;

        large.Value = true;
        ui.Settle();
        Assert.AreEqual(new Insets(16, 8, 16, 8), chip.ContentPadding);
        Assert.AreEqual(16, label.Position.X);
        Assert.AreEqual(20, label.ResolvedSize);
        Assert.IsTrue(chip.Size.Width > smallWidth, "laid out again");
        Assert.AreEqual(CursorShape.Arrow, CursorOver(ui, chip), "the cursor goes with the style that set it");

        large.Value = false;
        ui.Settle();
        Assert.AreEqual(4, label.Position.X);
    }

    [TestMethod]
    public void TheNodesOwnPaddingAndCursorWinWhereverTheyAreWritten()
    {
        var large = new Signal<bool>(false);
        StackLayout before = null!, after = null!;
        using var ui = Harness.Open(() => Column(
            before = Stack(Text("A")).Padding(1).Cursor(CursorShape.Text).Style(() => large.Value ? Large : Small),
            after = Stack(Text("B")).Style(() => large.Value ? Large : Small).Padding(1)));
        Assert.AreEqual(new Insets(1), before.ContentPadding);
        Assert.AreEqual(new Insets(1), after.ContentPadding);
        Assert.AreEqual(CursorShape.Text, CursorOver(ui, before));
        large.Value = true;
        ui.Settle();
        Assert.AreEqual(new Insets(1), before.ContentPadding, "own padding written before");
        Assert.AreEqual(new Insets(1), after.ContentPadding, "own padding written after");
        Assert.AreEqual(CursorShape.Text, CursorOver(ui, before));
    }
}
