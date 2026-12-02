using CounterFixture;
using Fuju.Linux.Tests.Support;
using Fuju.Linux.Typography;

namespace Fuju.Linux.Tests.EndToEnd;

/// <summary>
/// Steady-state frames of the counter allocate nothing with the Linux text system and the wgpu renderer: hover repaints
/// (replayed text) and clicks (re-shaped text once the label's strings have been seen). Offscreen, so that the only
/// allocations counted are the core's, the text system's and the renderer's.
/// </summary>
[TestClass]
public sealed class AllocationTests
{
    public TestContext TestContext { get; set; } = null!;

    private static Point Center(Node node)
    {
        float x = node.Size.Width / 2, y = node.Size.Height / 2;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    [TestMethod]
    public void HoverFramesAllocateNothing()
    {
        using var text = new LinuxTextSystem();
        using var platform = new OffscreenPlatform(OffscreenRenderer.Vulkan) { TextSystem = text };
        WindowHost host = WindowHost.Open(platform, new Window("Counter", new Size(300, 160), () => new Counter()));
        OffscreenWindow window = platform.Windows[0];
        window.ReuseImage = true;
        window.Settle(400);
        Point plus = Center(host.Root!.Children[0].Children[1].Children[1]);
        var off = new Point(290, 150);

        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 40; i++)
            {
                window.Move(plus);
                window.Settle(400);
                window.Move(off);
                window.Settle(400);
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.WriteLine($"pass {pass}: {bytes} bytes over 80 hover changes");
        }

        Assert.AreEqual(0, bytes, "the last pass of hover repaints allocated");
        window.Close();
    }
}
