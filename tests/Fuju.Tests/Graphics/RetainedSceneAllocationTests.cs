using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>The steady-state frames the retained scene added allocate nothing once warm.</summary>
[TestClass]
public sealed class RetainedSceneAllocationTests
{
    public TestContext TestContext { get; set; } = null!;

    private static long Allocated(Action step)
    {
        long bytes = 0;
        for (int pass = 0; pass < 3; pass++) // Warms every call site first.
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                step();
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        return bytes;
    }

    [TestMethod]
    public void FadeFramesWithoutALayerAllocateNothing()
    {
        var opacity = new Signal<float>(0.5f);
        using Harness ui = Harness.Open(() => Column(Row(Text("Fading"), Stack().Width(12).Height(12).Background(Color.Rgb(200, 0, 0))).Gap(20)
            .Opacity(() => opacity.Value), Text("Still")).Padding(8), 200, 100);
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, "the fade is not a layer");
        int n = 0;
        long bytes = Allocated(() =>
        {
            opacity.Value = 0.3f + (n++ % 5) * 0.1f;
            ui.Settle();
        });
        TestContext.WriteLine($"fade frames without a layer: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ScrollFramesOverLeftOutRangesAllocateNothing()
    {
        var rows = new Node[200];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = Row(Text("Row " + i), Stack().Width(10).Height(10).Background(Color.Rgb(0, 0, 200))).Gap(8);
        var scroll = new RetainedPaintTests.ScrollBox();
        using Harness ui = Harness.Open(() =>
        {
            scroll.Add(Column(rows));
            return Stack(scroll).Clip().Width(200).Height(150);
        }, 200, 150);
        int n = 0;
        long bytes = Allocated(() =>
        {
            scroll.Offset = (n++ % 10) * 23;
            ui.Settle();
        });
        Assert.IsGreaterThan(0, ui.Host.PaintContext!.DroppedNodes, "rows out of view are left out");
        TestContext.WriteLine($"scroll frames over left-out rows: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }
}
