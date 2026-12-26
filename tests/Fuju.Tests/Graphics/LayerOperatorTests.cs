using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class LayerOperatorTests
{
    [TestMethod]
    public void ASinkReceivesTheOperatorWithTheOpacityAndNoEffectPasses()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(16, 16, c =>
        {
            var bounds = new Rect(0, 0, 16, 16);
            c.PushLayer(bounds, LayerOperator.Xor, 0.5f);
            c.FillRect(bounds, Color.White);
            c.PopLayer();
        }));
        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, $"PushLayer opacity=0.5 bounds=[0,0,16,16] operator={(int)LayerOperator.Xor}");
        Assert.IsFalse(dump.Contains("passes=", StringComparison.Ordinal));
    }

    [TestMethod]
    public void RepaintingOperatorLayersAllocatesNothing()
    {
        var bounds = new Rect(0, 0, 16, 16);
        TestCanvas.AssertRepaintsAllocateNothing(16, 16, (c, i) =>
        {
            c.FillRect(bounds, Color.White);
            c.PushLayer(bounds, LayerOperator.LumaIn, 0.5f + i / 40f);
            c.FillRect(bounds, Color.Rgb(180, 90, 40));
            c.PopLayer();
            Assert.IsTrue(c.Supports(LayerOperators.Shader));
        });
    }
}
