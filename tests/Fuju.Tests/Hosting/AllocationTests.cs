using Fuju.Tests.Fakes;

namespace Fuju.Tests.Hosting;

/// <summary>Frames without structural change allocate nothing.</summary>
[TestClass]
public sealed class AllocationTests
{
    [TestMethod]
    public void AnIdleFrameAllocatesNothing()
    {
        using var ui = Harness.Open(() => new Counter());
        WarmUp(ui);
        Allocations.AssertNone(100, i => ui.Window.Events.OnFrame(TimeSpan.FromSeconds(i)), "idle frames");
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
}
