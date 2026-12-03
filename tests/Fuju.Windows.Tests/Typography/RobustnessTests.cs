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
        ReadOnlySpan<char> ascii = "Hello world".AsSpan();
        ReadOnlySpan<char> fallback = "Clicked 3 次".AsSpan();
        ReadOnlySpan<char> rtl = "שלום".AsSpan();

        for (int i = 0; i < 5; i++)
        {
            buffer.Clear();
            text.ShapeRun(ascii, new ShapingRun(0, ascii.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(fallback, new ShapingRun(0, fallback.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(rtl, new ShapingRun(0, rtl.Length, font, 24, 1), buffer);
        }

        const int iterations = 200;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            buffer.Clear();
            text.ShapeRun(ascii, new ShapingRun(0, ascii.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(fallback, new ShapingRun(0, fallback.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(rtl, new ShapingRun(0, rtl.Length, font, 24, 1), buffer);
        }
        long allocated = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;
        Assert.AreEqual(0L, allocated);
    }
}
