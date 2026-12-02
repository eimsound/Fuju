using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// Allocation of text frames, measured with <see cref="GC.GetAllocatedBytesForCurrentThread"/> after every call site
/// has run once: blinking, selecting, laying wrapped text out again at another width; typing is reported.
/// </summary>
[TestClass]
public sealed class TextAllocationTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>The bytes <paramref name="repeat"/> calls allocate after a warm-up.</summary>
    private static long Measure(Action action, int repeat = 50)
    {
        for (int i = 0; i < 3; i++)
            action();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < repeat; i++)
            action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [TestMethod]
    public void FramesOfABlinkingCaretAllocateNothing()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("some text"), Text("label")));
        ui.Window.Click(field);
        long bytes = Measure(() =>
        {
            for (int i = 0; i < 40; i++)
                ui.Window.Frame();
        });
        TestContext.WriteLine($"2,000 frames of a blinking caret: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void MovingTheSelectionAllocatesNothing()
    {
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea("first line of text\nsecond line\nthird")));
        ui.Window.Click(area);
        int n = 0;
        long bytes = Measure(() =>
        {
            area.Select(0, 1 + (n++ % 20));
            ui.Window.Frame();
        });
        TestContext.WriteLine($"selection frames: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void WrappedTextLaidOutAgainAtAnotherWidthAllocatesNothing()
    {
        TextNode text = null!;
        var width = new Signal<float>(200);
        using Harness ui = Harness.Open(() => Column(text = Text("The quick brown fox jumps over the lazy dog, again and again.").Wrap().Width(() => width.Value)));
        bool wide = false;
        long bytes = Measure(() =>
        {
            width.Value = (wide = !wide) ? 300 : 120;
            ui.Settle();
        });
        TestContext.WriteLine($"re-wrapping frames: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ReportTypingOneCharacter()
    {
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("")));
        ui.Window.Click(field);
        long bytes = Measure(() =>
        {
            ui.Window.Type("a");
            ui.Window.Frame();
        }, 20) / 20;
        TestContext.WriteLine($"typing one character into a field (coalesced undo, the bound string): {bytes} bytes");
        Assert.IsLessThan(2048, bytes);
    }
}
