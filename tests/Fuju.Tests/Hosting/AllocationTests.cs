using Fuju.Tests.Fakes;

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
