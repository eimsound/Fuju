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
        int seconds = 0;
        Allocations.AssertNone(100, _ => ui.Window.Events.OnFrame(TimeSpan.FromSeconds(++seconds)), "idle frames");
    }
}
