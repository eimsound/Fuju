using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// Allocation measurements with <see cref="GC.GetAllocatedBytesForCurrentThread"/>. Frames without
/// structural change must allocate nothing; the others are reported on standard output.
/// </summary>
[TestClass]
public sealed class AllocationTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AnIdleFrameAllocatesNothing()
    {
        using var ui = Harness.Open(() => new Counter());
        WarmUp(ui);

        // Under Native AOT the first call through an interface call site that is not devirtualized
        // allocates the site's dispatch cache (32 bytes), so the measured site is used once first.
        long bytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
                ui.Window.Events.OnFrame(TimeSpan.FromSeconds(i));
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Report("idle frame (average of 100)", bytes / 100);
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ARepaintWithoutStructuralChangeAllocatesNothing()
    {
        using var ui = Harness.Open(() => new Counter());
        WarmUp(ui);
        StackLayout plus = ui.All<StackLayout>()[1];
        Point inside = UITest.CenterOf(plus);

        // Hovering in and out repaints the whole tree: flush, paint, finish and render.
        // The first pass is warm-up: depending on what ran before in the process, it has been seen to allocate once
        // (a single step of a few kilobytes in one frame, not yet explained), and every later pass nothing.
        long bytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++)
            {
                ui.Window.Move(inside.X, inside.Y);
                ui.Settle();
                ui.Window.Move(390, 290);
                ui.Settle();
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Report("hover repaint frame (average of 100)", bytes / 100);
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void AStateChangeThatRebindsAColourAllocatesNothing()
    {
        var hot = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(Text("label").Color(() => hot.Value ? Color.White : Color.Black), Stack().Width(10).Height(10)));
        for (int i = 0; i < 4; i++)
        {
            hot.Value = !hot.Value;
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            hot.Value = !hot.Value;
            ui.Settle();
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Report("frame after a colour binding re-runs (average of 100)", bytes / 100);
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ReportCounterFrameAfterOneStateChange()
    {
        Counter counter = null!;
        using var ui = Harness.Open(() => counter = new Counter());
        WarmUp(ui);
        for (int i = 0; i < 3; i++)
        {
            counter.Count++;
            ui.Settle();
        }

        // Back to a count whose digit is already in the atlas, so that only the frame path is measured.
        long before = GC.GetAllocatedBytesForCurrentThread();
        counter.Count--;
        ui.Settle();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Report("counter frame after one state change", bytes);

        // The new string and its shaped line (its glyph array and the ShapedLine object) are expected;
        // anything much beyond them would be a leak into the frame path.
        Assert.IsLessThan(1024, bytes);
    }

    [TestMethod]
    public void ReportBuildingTheCounterTree()
    {
        // Once to warm up type loading and static caches, then measured.
        using (Harness.Open(() => new Counter()))
        {
        }

        var platform = new TestPlatform();
        long before = GC.GetAllocatedBytesForCurrentThread();
        WindowHost host = WindowHost.Open(platform, new Window("Counter", () => new Counter()));
        long built = GC.GetAllocatedBytesForCurrentThread() - before;
        platform.Windows[0].Settle();
        long firstFrame = GC.GetAllocatedBytesForCurrentThread() - before - built;
        Report("opening a window and building the counter tree", built);
        Report("its first frame (layout, shaping, rasterisation, atlas page)", firstFrame);
        host.Close();
    }

    private static void WarmUp(Harness ui)
    {
        // Paint once at each hover state so that every glyph is in the atlas and every buffer has grown.
        foreach (StackLayout button in ui.All<StackLayout>())
        {
            Point p = UITest.CenterOf(button);
            ui.Window.Move(p.X, p.Y);
            ui.Settle();
        }

        ui.Window.Move(390, 290);
        ui.Settle();
        ui.Window.Events.OnFrame(TimeSpan.Zero);
    }

    private void Report(string what, long bytes)
    {
        string line = "allocation: " + what + ": " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes";
        Console.WriteLine(line);
        TestContext.WriteLine(line);
    }
}
