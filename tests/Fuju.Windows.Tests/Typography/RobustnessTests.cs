using Fuju.Testing;
using Fuju.Typography;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

[TestClass]
public sealed class RobustnessTests
{
    [TestMethod]
    public void ShapeRunAllocatesNothingAfterWarmUp()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI"));
        var buffer = new GlyphBuffer(64);
        const string ascii = "Hello world", fallback = "Clicked 3 次", rtl = "שלום";
        Allocations.AssertNone(200, _ =>
        {
            buffer.Clear();
            text.ShapeRun(ascii, new ShapingRun(0, ascii.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(fallback, new ShapingRun(0, fallback.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(rtl, new ShapingRun(0, rtl.Length, font, 24, 1), buffer);
        }, "shaping runs");
    }
}
