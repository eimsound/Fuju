using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>
/// What a slanting movement does to a scroller that has nobody around it to take the other part: it keeps its own.
/// </summary>
[TestClass]
public sealed class ScrollDefaultTests
{
    private static readonly int[] s_rows = [.. Enumerable.Range(0, 30)];

    private static void Slant(UITest ui, float dx, float dy, bool phased)
    {
        for (int i = 0; i < 8; i++)
        {
            ui.Window.Scroll(new ScrollEvent(new Point(60, 60), dx, dy)
            {
                IsPrecise = true,
                Phase = !phased ? ScrollPhase.None : i == 0 ? ScrollPhase.Began : ScrollPhase.Changed,
            });
            ui.RunUntilIdle();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASlantingMovementOverALoneScrollerMovesItByItsOwnPart(bool phased)
    {
        ScrollViewNode page = ScrollView(Stack().Height(2000));
        using (var ui = UITest.Mount(() => page, new Size(300, 300)))
        {
            Slant(ui, 10, 6, phased);
            Assert.AreEqual(48f, page.ScrollOffset.Y);
        }

        ListNode list = List(() => s_rows, static i => i, static _ => Stack().Height(50));
        using (var ui = UITest.Mount(() => list, new Size(300, 300)))
        {
            Slant(ui, 10, 6, phased);
            Assert.AreEqual(48f, list.ScrollOffset.Y, 0.01f);
        }

        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            ScrollViewNode strip = ScrollView(Stack().Width(2000).Height(300), ScrollAxes.Horizontal).Direction(direction);
            using var ui = UITest.Mount(() => strip, new Size(300, 300));
            Slant(ui, direction == LayoutDirection.RightToLeft ? -6 : 6, 10, phased);
            Assert.AreEqual(48f, strip.ScrollOffset.X);
        }
    }

    [TestMethod]
    public void AScrollerWithNobodyAroundItToTakeTheOtherPartKeepsItsOwn()
    {
        // Around the list: a scroller of its own axis, and one of the other axis whose content fits.
        ScrollViewNode list = ScrollView(Stack().Height(900)).Height(200);
        ScrollViewNode fits = ScrollView(Row(list.Width(300)), ScrollAxes.Horizontal);
        using var ui = UITest.Mount(() => ScrollView(Column(fits, Stack().Height(900)).AlignItems(Align.Stretch)), new Size(300, 300));
        Slant(ui, 10, 6, phased: true);
        Assert.AreEqual(48f, list.ScrollOffset.Y);
    }
}
