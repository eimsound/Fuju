using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Layers blended with what is behind them (<see cref="BlendMode"/>): what a paint sink receives, a plain layer for
/// <see cref="BlendMode.Normal"/>, and a steady frame that allocates nothing.
/// </summary>
[TestClass]
public sealed class BlendModeTests
{
    private static void Paint(PaintContext context, BlendMode mode, float opacity)
    {
        var bounds = new Rect(0, 0, 16, 16);
        context.FillRect(bounds, Color.Black);
        context.PushLayer(bounds, mode, opacity);
        context.FillRect(bounds, Color.White);
        context.PopLayer();
    }

    private static string Describe(BlendMode mode, float opacity)
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(16, 16, c => Paint(c, mode, opacity)));
        return ui.Window.RecordingSink!.Describe();
    }

    [TestMethod]
    public void ASinkReceivesPlusLighterAsABlendMode()
    {
        StringAssert.Contains(Describe(BlendMode.PlusLighter, 1), $"blend={(int)BlendMode.PlusLighter}");
    }

    [TestMethod]
    public void ASinkReceivesTheModeWithTheOpacityAndNoEffectPasses()
    {
        string dump = Describe(BlendMode.Overlay, 0.5f);
        StringAssert.Contains(dump, $"PushLayer opacity=0.5 bounds=[0,0,16,16] blend={(int)BlendMode.Overlay}");
        Assert.IsFalse(dump.Contains("passes=", StringComparison.Ordinal));

        string plainDump = Describe(BlendMode.Normal, 1);
        StringAssert.Contains(plainDump, "PushLayer");
        Assert.IsFalse(plainDump.Contains("blend=", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ASteadyFrameOfBlendedLayersAllocatesNothing()
    {
        TestCanvas.AssertRepaintsAllocateNothing(16, 16, (c, i) => Paint(c, BlendMode.SoftLight, 0.5f + i / 40f));
    }
}
