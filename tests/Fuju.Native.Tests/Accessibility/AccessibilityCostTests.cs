using System.Diagnostics;
using System.Globalization;
using System.Text;
using Fuju.Accessibility;
using Fuju.Accessibility.AccessKit;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>
/// What accessibility costs while an assistive technology is attached, through AccessKit's real tree updates:
/// activating the tree of a form, sending one change, and moving the caret in a long text area. Measurements, printed;
/// the assertions only keep them within an order of magnitude of what was recorded.
/// </summary>
[TestClass]
public sealed class AccessibilityCostTests
{
    private sealed class State : Observable
    {
        public int Count { get => Get(ref field); set => Set(ref field, value); }
    }

    private static Node Form(State s)
    {
        var rows = new Node[60];
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            rows[i] = Row(Text("Setting " + i.ToString(CultureInfo.InvariantCulture)), CheckBox("On", () => (s.Count + index) % 2 == 0, _ => { }),
                Slider(() => index, _ => { }), Button("Reset", () => s.Count++)).Gap(8);
        }

        return ScrollView(Column(rows).Gap(4)).Height(600);
    }

    private static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    [TestMethod]
    public void ActivationAndUpdatesCostWhatTheyCost()
    {
        // Once to compile and warm every call site (under the JIT the first activation is mostly compilation).
        using (var warm = Harness.Open(() => Form(new State()), 800, 600))
        {
            warm.Host.Semantics!.Activate();
            AccessKitNative.TreeUpdateFree(AccessKitWriter.Write(warm.Host.Semantics, full: true));
        }

        var s = new State();
        using var h = Harness.Open(() => Form(s), 800, 600);
        SemanticTree tree = h.Host.Semantics!;

        long start = Stopwatch.GetTimestamp();
        tree.Activate();
        nint update = AccessKitWriter.Write(tree, full: true);
        long activated = Stopwatch.GetTimestamp();
        AccessKitNative.TreeUpdateFree(update);
        int elements = tree.Count;

        // One change: every checkbox's state flips (60 elements), as a frame after a click would send.
        long changeTicks = 0;
        for (int round = 0; round < 20; round++)
        {
            s.Count++;
            long before = Stopwatch.GetTimestamp();
            h.Settle();
            update = AccessKitWriter.Write(tree, full: false);
            changeTicks += Stopwatch.GetTimestamp() - before;
            AccessKitNative.TreeUpdateFree(update);
        }

        Console.WriteLine($"activation of {elements} elements (build and write the full AccessKit update): {Milliseconds(activated - start).ToString("F2", CultureInfo.InvariantCulture)} ms");
        Console.WriteLine($"frame with 60 changed elements (layout, paint and the update): {Milliseconds(changeTicks / 20).ToString("F3", CultureInfo.InvariantCulture)} ms");
        Assert.IsLessThan(500.0, Milliseconds(activated - start));
    }

    [TestMethod]
    public void MovingTheCaretInALongTextAreaCostsWhatItCosts()
    {
        var text = new StringBuilder();
        for (int i = 0; i < 1000; i++)
            text.Append("Line number ").Append(i.ToString(CultureInfo.InvariantCulture)).Append(" of the text.\n");
        TextEditorNode? area = null;
        using var h = Harness.Open(() => area = TextArea(text.ToString()).Height(400), 600, 500);
        SemanticTree tree = h.Host.Semantics!;
        tree.Activate();
        nint update = AccessKitWriter.Write(tree, full: true);
        AccessKitNative.TreeUpdateFree(update);
        int runs = tree.Count;

        long ticks = 0;
        for (int i = 0; i < 20; i++)
        {
            area!.Select(i * 10, i * 10);
            long before = Stopwatch.GetTimestamp();
            h.Settle();
            update = AccessKitWriter.Write(tree, full: false);
            ticks += Stopwatch.GetTimestamp() - before;
            AccessKitNative.TreeUpdateFree(update);
        }

        Console.WriteLine($"caret move in a text area of 1000 lines ({runs} elements): {Milliseconds(ticks / 20).ToString("F3", CultureInfo.InvariantCulture)} ms per frame, updates of {tree.LastUpdateSize} elements");
    }
}
