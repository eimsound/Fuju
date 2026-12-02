using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Replaying a range whose clipped children move out of the clip around it: painting skips such a child, so the range
/// must not be replayed as it was (which would add the child's clip again), and the frame must equal a full repaint.
/// </summary>
[TestClass]
public sealed class ClipReplayTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    private static Node Clipped(string text) => Stack(Text(text)).Width(60).Height(20).Clip();

    [TestMethod]
    public void AClippedChildMovedOutOfItsParentsClipReplaysAsAFullRepaint()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() => (scroll = ScrollView(Row(Clipped("a"), Clipped("b"), Clipped("c"), Clipped("d"), Clipped("e")), ScrollAxes.Horizontal))
            .Width(130).Height(20), width: 200, height: 100);
        AssertSameAsFullRepaint(ui, "at rest");

        // The row moves left by whole pixels: "a" leaves the scroller's clip entirely, "c" enters it.
        scroll.ScrollTo(70, 0);
        ui.Settle();
        (int painted, int _) = AssertSameAsFullRepaint(ui, "a child moved out of the clip");
        Assert.IsGreaterThan(0, painted, "The row could not replay as it was: it paints, and its children replay or skip on their own.");

        scroll.ScrollTo(0, 0);
        ui.Settle();
        AssertSameAsFullRepaint(ui, "moved back in");
    }
}
