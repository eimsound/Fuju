using System.Globalization;
using System.Text;
using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>The semantic tree against the fake platform: what is exposed, how it follows changes, and what it costs.</summary>
[TestClass]
public sealed class SemanticTreeTests
{
    /// <summary>Delivers frames until every window is idle, allowing for the controls' animations.</summary>
    internal static void Settle(Harness h)
    {
        for (int round = 0; round < 50; round++)
        {
            int delivered = 0;
            for (int i = 0; i < h.Platform.Windows.Count; i++)
                delivered += h.Platform.Windows[i].Settle(400);
            h.Platform.DrainPosted();
            if (delivered == 0)
                return;
        }
    }

    internal static SemanticTree Activate(Harness h)
    {
        SemanticTree tree = h.Host.Semantics ?? throw new AssertFailedException("The window has no semantic tree.");
        tree.Activate();
        Settle(h);
        return tree;
    }

    /// <summary>The tree as text: one line per element, "Role 'name' = value", indented by depth.</summary>
    internal static string Dump(SemanticTree tree)
    {
        var text = new StringBuilder();
        Write(tree.Root!, 0);
        return text.ToString();

        void Write(SemanticRecord record, int depth)
        {
            SemanticProperties p = record.Properties;
            text.Append(' ', depth * 2).Append(record.Kind == SemanticRecordKind.TextRun ? "TextRun" : p.Role.ToString());
            if (p.Name is not null)
                text.Append(" '").Append(p.Name).Append('\'');
            if (p.Value is not null)
                text.Append(" = '").Append(p.Value).Append('\'');
            text.Append('\n');
            for (int i = 0; i < record.ChildCount; i++)
                Write(record.Children[i], depth + 1);
        }
    }

    internal static SemanticRecord FindElement(SemanticTree tree, SemanticRole role, string? name = null)
    {
        SemanticRecord? found = Search(tree.Root!);
        return found ?? throw new AssertFailedException($"No {role} '{name}' in\n{Dump(tree)}");

        SemanticRecord? Search(SemanticRecord record)
        {
            if (record.Properties.Role == role && (name is null || record.Properties.Name == name))
                return record;
            for (int i = 0; i < record.ChildCount; i++)
            {
                if (Search(record.Children[i]) is { } inside)
                    return inside;
            }

            return null;
        }
    }

    private static Node Counter(Signal<int> count) =>
        Column(
            Text(() => $"Clicked {count.Value} times"),
            Row(Button("-", () => count.Value--), Button("+", () => count.Value++)).Gap(8),
            Show(() => count.Value >= 10, () => Text("That is plenty"))).Padding(16).Gap(12);

    [TestMethod]
    public void NothingIsBuiltUntilAnAssistiveTechnologyAsks()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        SemanticTree tree = h.Host.Semantics!;
        Assert.IsFalse(tree.IsActive);
        Assert.IsNull(h.Host.ActiveSemantics);
        Assert.AreEqual(0, tree.Count);
        count.Value = 3;
        Settle(h);
        Assert.AreEqual(0, tree.Count);
        Assert.AreEqual(0, h.Window.Accessibility!.Changes);
    }

    [TestMethod]
    public void AChangeSendsOnlyTheElementsThatChanged()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        SemanticTree tree = Activate(h);
        _ = AccessKitUpdate(tree);
        int changes = h.Window.Accessibility!.Changes, elements = h.Window.Accessibility.ChangedElements;

        count.Value = 1;
        Settle(h);
        Assert.AreEqual("Clicked 1 times", FindElement(tree, SemanticRole.Label).Properties.Value);
        Assert.IsGreaterThan(changes, h.Window.Accessibility.Changes);
        Assert.AreEqual(elements + 1, h.Window.Accessibility.ChangedElements, "Only the label changed.");

        count.Value = 10;
        Settle(h);
        StringAssert.Contains(Dump(tree), "Label = 'That is plenty'");
        count.Value = 2;
        Settle(h);
        Assert.IsFalse(Dump(tree).Contains("plenty", StringComparison.Ordinal));
    }

    [TestMethod]
    public void FocusIsSentAtOnceOutsideAFrame()
    {
        Node? second = null;
        using var h = Harness.Open(() => Column(Button("A", () => { }), second = Button("B", () => { })));
        SemanticTree tree = Activate(h);
        _ = AccessKitUpdate(tree);
        int changes = h.Window.Accessibility!.Changes;
        second!.Focus();
        Assert.AreEqual(changes + 1, h.Window.Accessibility.Changes, "The focus change was sent without waiting for a frame.");
        Assert.AreEqual(SemanticTree.Find(second)!.Id, tree.FocusId);
    }

    [TestMethod]
    public void ADisabledNodeAndEverythingInItAreDisabled()
    {
        var enabled = new Signal<bool>(true);
        using var h = Harness.Open(() => Column(Button("A", () => { }), Text("x")).Enabled(() => enabled.Value));
        SemanticTree tree = Activate(h);
        Assert.AreEqual(0, (int)(FindElement(tree, SemanticRole.Button, "A").Properties.Flags & SemanticFlags.Disabled));
        enabled.Value = false;
        Settle(h);
        Assert.AreNotEqual(0, (int)(FindElement(tree, SemanticRole.Button, "A").Properties.Flags & SemanticFlags.Disabled));
        Assert.IsFalse(tree.Perform(FindElement(tree, SemanticRole.Button, "A").Id, new SemanticActionRequest(SemanticAction.Click)));
    }

    [TestMethod]
    public void ATextFieldExposesItsTextLinesAndSelectionAndTakesEdits()
    {
        var text = new Signal<string>("Hello world");
        using var h = Harness.Open(() => Column(TextField(() => text.Value, v => text.Value = v).Placeholder("Name")), 300, 100);
        SemanticTree tree = Activate(h);
        SemanticRecord field = FindElement(tree, SemanticRole.TextInput);
        Assert.AreEqual("Hello world", field.Properties.Value);
        Assert.AreEqual("Name", field.Properties.Placeholder);
        SemanticRecord run = field.ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun);
        Assert.AreEqual("Hello world", run.Run!.Text);
        Assert.AreEqual(11, run.Run.CharacterCount);
        Assert.AreEqual(2, run.Run.WordCount);

        tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.SetTextSelection) { SelectionAnchor = 0, SelectionFocus = 5 });
        Settle(h);
        Assert.AreEqual(5, field.Properties.SelectionFocus);
        tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.ReplaceSelectedText) { Text = "Goodbye" });
        Settle(h);
        Assert.AreEqual("Goodbye world", text.Value);
        Assert.AreEqual("Goodbye world", field.Properties.Value);
        Assert.AreEqual("Goodbye world", field.ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun).Run!.Text);
    }

    [TestMethod]
    public void ATextRunsWordsAreTheEditorsWords()
    {
        // Characters: a b , space 𝐀 𝐁 space 👍 x. The editor's word starts: a, the comma, 𝐀 (letters outside the BMP), 👍
        // (a symbol is a word of its own) and x.
        using var h = Harness.Open(() => Column(TextField("ab, \U0001D400\U0001D401 \U0001F44Dx"), PasswordBox("secret")), 300, 100);
        SemanticTree tree = Activate(h);
        TextRunData run = FindElement(tree, SemanticRole.TextInput).ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun).Run!;
        CollectionAssert.AreEqual(new byte[] { 0, 2, 4, 7, 8 }, run.WordStarts.AsSpan(0, run.WordCount).ToArray());

        TextRunData password = FindElement(tree, SemanticRole.PasswordInput).ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun).Run!;
        CollectionAssert.AreEqual(new byte[] { 0 }, password.WordStarts.AsSpan(0, password.WordCount).ToArray(), "a password is one word");
    }

    [TestMethod]
    public void APasswordBoxDoesNotExposeItsText()
    {
        using var h = Harness.Open(() => PasswordBox("secret"), 300, 100);
        SemanticTree tree = Activate(h);
        SemanticRecord field = FindElement(tree, SemanticRole.PasswordInput);
        Assert.IsNull(field.Properties.Value);
        Assert.IsFalse(Dump(tree).Contains("secret", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AnAnnouncementIsALiveRegionOfTheWindow()
    {
        using var h = Harness.Open(() => Text("x"));
        SemanticTree tree = Activate(h);
        h.Host.Announce("Saved");
        Settle(h);
        SemanticRecord status = FindElement(tree, SemanticRole.Status, "Saved");
        Assert.AreEqual(LiveRegion.Polite, status.Properties.Live);
        h.Host.Announce("Saved");
        Settle(h);
        Assert.AreNotEqual(status.Id, FindElement(tree, SemanticRole.Status, "Saved").Id, "The same message again is a new element, so it is read again.");
    }

    [TestMethod]
    public void IdleAndRepeatedFramesAllocateNothingWhileActive()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        Activate(h);
        Node root = h.Root;
        for (int i = 0; i < 3; i++)
        {
            root.InvalidateOwnPaint();
            Settle(h);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
        {
            root.InvalidateOwnPaint();
            Settle(h);
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine("allocation: 50 repaints with an active semantic tree: " + bytes.ToString(CultureInfo.InvariantCulture) + " bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ChurnKeepsTheTreeConsistent()
    {
        var items = new StateList<int>();
        var mode = new Signal<int>(0);
        using var h = Harness.Open(() => Column(
            For(() => items, i => i, i => Button("B" + i.ToString(CultureInfo.InvariantCulture), () => { })),
            Dynamic(() => mode.Value switch { 0 => Text("zero"), 1 => Button("one", () => { }), _ => null })), 400, 2000);
        SemanticTree tree = Activate(h);
        var random = new Random(7);
        for (int step = 0; step < 200; step++)
        {
            switch (random.Next(4))
            {
                case 0:
                    items.Add(step);
                    break;
                case 1 when items.Count > 0:
                    items.RemoveAt(random.Next(items.Count));
                    break;
                case 2 when items.Count > 1:
                    items.Move(0, items.Count - 1);
                    break;
                default:
                    mode.Value = random.Next(3);
                    break;
            }

            Settle(h);
            CheckConsistent(tree);
            _ = AccessKitUpdate(tree);
        }
    }

    /// <summary>Every element is its parent's child, every child's parent is the element, identifiers are unique.</summary>
    internal static void CheckConsistent(SemanticTree tree)
    {
        var seen = new HashSet<ulong>();
        Visit(tree.Root!);
        Assert.AreEqual(tree.Count, seen.Count, "Every element is reachable and none is unreachable.");

        void Visit(SemanticRecord record)
        {
            Assert.IsTrue(seen.Add(record.Id), "An element appears twice.");
            Assert.IsFalse(record.Dropped);
            if (record.Node is { } node)
                Assert.AreSame(record, node.SemanticRecord);
            for (int i = 0; i < record.ChildCount; i++)
            {
                SemanticRecord child = record.Children[i];
                Assert.AreSame(record, child.Parent);
                // The runs of one line are linked to the runs beside them, both ways, and to nothing else.
                SemanticRecord? before = i > 0 ? record.Children[i - 1] : null, after = i + 1 < record.ChildCount ? record.Children[i + 1] : null;
                Assert.AreSame(SameLine(before, child) ? before : null, child.PreviousOnLine, "A run's previous run on its line.");
                Assert.AreSame(SameLine(child, after) ? after : null, child.NextOnLine, "A run's next run on its line.");
                Visit(child);
            }
        }

        static bool SameLine(SemanticRecord? a, SemanticRecord? b) =>
            a?.Run is { } x && b?.Run is { } y && x.Paragraph == y.Paragraph && x.Line == y.Line;
    }

    /// <summary>Consumes the pending changes as the platform would, without AccessKit (the native tests write real updates).</summary>
    private static int AccessKitUpdate(SemanticTree tree) => tree.TakeUpdate(false, []).Length;

    [TestMethod]
    public void AnElementInsideOneScaledToNothingIsAtItsPlaceWithNoSize()
    {
        // A node a style scales to 0: what is inside it has no size, at its origin, not a position divided by zero.
        var scale = new Signal<float>(0f);
        using var h = Harness.Open(() => Column(
            Stack(Text("Inside").Clickable(() => { }).Role(SemanticRole.Button)).Padding(10)
                .AccessibleName("Outer").Role(SemanticRole.Group)
                .Style(() => new Fuju.Styling.Style().Scale(scale.Value))).Padding(start: 20, top: 20), width: 200, height: 200);

        Activate(h);
        Settle(h);
        AccessibleElement inside = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Inside");
        AccessibleElement outer = inside.Parent!;
        Assert.AreEqual("Outer", outer.Name);
        Assert.IsTrue(float.IsFinite(inside.Bounds.X) && float.IsFinite(inside.Bounds.Y), $"{inside.Bounds.X}, {inside.Bounds.Y}");
        Assert.AreEqual(0f, inside.Bounds.Width);
        Assert.AreEqual(0f, inside.Bounds.Height);

        // Scaling in, it grows from its centre, with what is inside it at its place in it.
        scale.Value = 0.5f;
        Settle(h);
        AccessibleElement half = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Inside");
        Assert.AreEqual(outer.Bounds.X - (half.Bounds.Width / 2), half.Bounds.X, 0.5f);
        Assert.IsGreaterThan(0f, half.Bounds.Width);
    }

    [TestMethod]
    public void AnElementScaledFromNothingStraightToItsSizeHasItsSize()
    {
        // The scale it had when the tree was built is the one its next paint is compared with, though nothing painted
        // it while the tree was active.
        var scale = new Signal<float>(0f);
        using var h = Harness.Open(() => Column(
            Stack(Text("Inside").Clickable(() => { }).Role(SemanticRole.Button))
                .AccessibleName("Outer").Role(SemanticRole.Group)
                .Style(() => new Fuju.Styling.Style().Scale(scale.Value))), width: 200, height: 200);

        Activate(h);
        Settle(h);
        scale.Value = 1f;
        Settle(h);
        AccessibleElement inside = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Inside");
        Assert.IsGreaterThan(0f, inside.Parent!.Bounds.Width);
        Assert.IsGreaterThan(0f, inside.Bounds.Width);
    }

    [TestMethod]
    public void ScrollActionsBlurDisabledScrollIntoViewRestartAndTransformBoundsWorkCleanly()
    {
        var tx = new Signal<float>(20);
        var ty = new Signal<float>(10);
        var scale = new Signal<float>(1f);
        ScrollViewNode scroller = null!;
        StackLayout disabledInside = null!;
        StackLayout transformed = null!;

        using var h = Harness.Open(() => Column(
            scroller = ScrollView(Column(
                    transformed = Stack().Width(40).Height(20).Background(Color.Rgb(200, 0, 0))
                        .AccessibleName("Moved")
                        .Style(() => new Fuju.Styling.Style().Translate(tx.Value, ty.Value).Scale(scale.Value)),
                    Spacer().Width(200).Height(240),
                    disabledInside = Button("Far", () => { }).Enabled(false)),
                ScrollAxes.Both).Width(100).Height(100)), width: 200, height: 200);

        SemanticTree tree = Activate(h);
        SemanticRecord scrollEl = FindElement(tree, SemanticRole.ScrollView);

        // ScrollDown / ScrollUp / ScrollRight / ScrollLeft / SetScrollOffset.
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.ScrollDown)));
        Settle(h);
        Assert.IsGreaterThan(0f, scroller.ScrollOffset.Y);
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.ScrollRight)));
        Settle(h);
        Assert.IsGreaterThan(0f, scroller.ScrollOffset.X);
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.SetScrollOffset) { Point = new Point(30, 80) }));
        Settle(h);
        Assert.AreEqual(new Point(30, 80), scroller.ScrollOffset);

        // ScrollIntoView works even on a disabled node.
        SemanticRecord disabledEl = FindElement(tree, SemanticRole.Button, "Far");
        Assert.IsTrue(tree.Perform(disabledEl.Id, new SemanticActionRequest(SemanticAction.ScrollIntoView)));
        Settle(h);
        Assert.IsGreaterThan(80f, scroller.ScrollOffset.Y);

        // Blur clears focus from focused ScrollView.
        scroller.Focus();
        Settle(h);
        Assert.IsTrue(scroller.IsFocused);
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.Blur)));
        Settle(h);
        Assert.IsFalse(scroller.IsFocused);

        // Transform updates AccessibleElement.Bounds and returning to identity restores exact layout bounds.
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.SetScrollOffset) { Point = Point.Zero }));
        Settle(h);
        Rect atTranslated = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Moved").Bounds;
        Assert.AreEqual(20f, atTranslated.X, 0.5f);
        Assert.AreEqual(10f, atTranslated.Y, 0.5f);

        scale.Value = 2f;
        Settle(h);
        Rect atScaled = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Moved").Bounds;
        Assert.AreEqual(80f, atScaled.Width, 1f);
        Assert.AreEqual(40f, atScaled.Height, 1f);

        tx.Value = 0f;
        ty.Value = 0f;
        scale.Value = 1f;
        Settle(h);
        Rect atIdentity = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Moved").Bounds;
        Assert.AreEqual(new Rect(0, 0, 40, 20), atIdentity);

        // Deactivate -> Activate lifecycle keeps tree consistent.
        h.Host.Semantics!.Deactivate();
        h.Platform.DrainPosted();
        Assert.IsFalse(h.Host.Semantics.IsActive);
        SemanticTree restarted = Activate(h);
        Assert.IsTrue(restarted.IsActive);
        CheckConsistent(restarted);
    }
}
