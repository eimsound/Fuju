using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>The nodes of an <see cref="InlineDocument"/>'s tokens in a text box: their place, their input and how long they live.</summary>
[TestClass]
public sealed class InlineViewTests
{
    private static readonly InlineToken Ada = new("ada", "@Ada");

    /// <summary>A token's node with something still, a name to open and a button that removes it.</summary>
    private sealed class Chip
    {
        public required InlineTokenContext Token { get; init; }

        public required Node Still { get; init; }

        public required Node Name { get; init; }

        public required Node Remove { get; init; }

        public required Node Root { get; init; }

        public int Opened { get; private set; }

        public static Chip Create(InlineTokenContext token)
        {
            Chip chip = null!;
            Node still = Stack().Width(10).Height(10);
            Node name = Stack().Width(20).Height(10).Clickable(() => chip.Opened++);
            Node remove = Stack().Width(10).Height(10).Clickable(() => { token.TryRemove(); }).Enabled(() => token.CanRemove);
            return chip = new Chip { Token = token, Still = still, Name = name, Remove = remove, Root = Row(still, name, remove) };
        }
    }

    /// <summary>A document from words, where each <c>*</c> is an occurrence of the same token.</summary>
    private static InlineDocument Document(string text)
    {
        var parts = new List<InlineSegment>();
        string[] words = text.Split('*');
        for (int i = 0; i < words.Length; i++)
        {
            if (i > 0)
                parts.Add(InlineSegment.FromToken(Ada));
            if (words[i].Length > 0)
                parts.Add(InlineSegment.FromText(words[i]));
        }

        var document = new InlineDocument();
        document.TryReset(new InlineFragment([.. parts]));
        return document;
    }

    private static TextEditorNode Area(InlineDocument document, List<Chip> chips) => TextArea(document, token =>
    {
        Chip chip = Chip.Create(token);
        chips.Add(chip);
        return chip.Root;
    });

    /// <summary>Runs frames; a focused box's caret keeps the clock running, so settling would not end.</summary>
    private static void Frames(Harness ui)
    {
        for (int i = 0; i < 4 && ui.Window.Frame(); i++)
        {
        }
    }

    private static Point Middle(Node node)
    {
        Rect bounds = node.BoundsInWindow;
        return new Point(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
    }

    [TestMethod]
    public void AButtonInATokenActsOnItsOwnOccurrenceAndLeavesTheFocusAndTheSelection()
    {
        InlineDocument document = Document("ab * *");
        var chips = new List<Chip>();
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = Area(document, chips).Width(300)));
        Chip first = chips[0], second = chips[1];
        box.Focus();
        box.Select(2, 0);
        Frames(ui);

        ui.Window.Click(Middle(first.Name));
        Assert.AreEqual((1, 0), (first.Opened, second.Opened));
        Assert.IsTrue(box.IsFocused, "the caret and the on-screen keyboard stay");
        Assert.AreEqual((2, 0), box.Selection);

        document.TryReplace(0, 0, new InlineFragment(InlineSegment.FromText("xyz ")));
        Frames(ui);
        Assert.HasCount(2, chips, "text before the tokens moves their nodes, and makes none");
        ui.Window.Click(Middle(second.Remove));
        Frames(ui);
        Assert.AreEqual("xyz ab @Ada ", document.ToPlainText(), "the occurrence pressed, not the first of the same token");
        Assert.AreEqual((6, 0), box.Selection);

        document.Undo();
        Frames(ui);
        Assert.AreEqual("xyz ab @Ada @Ada", document.ToPlainText());
        Assert.HasCount(3, chips, "the occurrence that came back has a node of its own");
        Assert.IsFalse(second.Token.CanRemove);
        Assert.IsFalse(second.Token.TryRemove(), "what its old node kept does nothing");
        Assert.IsTrue(chips[2].Token.TryRemove());
    }

    [TestMethod]
    public void APressOnTheStillPartSelectsTheTokenAndADragAcrossATokenPressesNothingInIt()
    {
        InlineDocument document = Document("ab * cd");
        var chips = new List<Chip>();
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = Area(document, chips).Width(300)));
        Chip chip = chips[0];
        ui.Window.Click(Middle(chip.Still));
        Frames(ui);
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual((3, 4), box.Selection);

        Rect token = chip.Root.BoundsInWindow;
        var before = new Point(token.X - 20, token.Y + 5);
        ui.Window.Click(before);
        int start = box.Selection.Caret;
        Assert.AreEqual((start, start), box.Selection, "beside the token a press places the caret");
        ui.Window.Down(before);
        ui.Window.Move(Middle(chip.Remove));
        ui.Window.Up(Middle(chip.Remove));
        Assert.AreEqual((start, 4), box.Selection, "the token is taken whole");
        Assert.AreEqual("ab @Ada cd", document.ToPlainText());

        ui.Window.TouchDown(Middle(chip.Name));
        ui.Window.TouchUp(Middle(chip.Name));
        Assert.AreEqual(1, chip.Opened, "a tap on a button is the button's");
        Assert.AreEqual((start, 4), box.Selection);
    }

    [TestMethod]
    public void TabEntersTheTokensInReadingOrderAndBringsThemIntoView()
    {
        InlineDocument document = Document("*\n" + string.Concat(Enumerable.Repeat("line\n", 200)) + "*");
        var chips = new List<Chip>();
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = Area(document, chips).Width(300).Height(100)));
        box.Focus();
        box.Select(1, 1);
        Frames(ui);
        ui.Window.Press(NamedKey.Tab);
        Assert.IsTrue(chips[0].Name.IsFocused);
        ui.Window.Press(NamedKey.Tab);
        ui.Window.Press(NamedKey.Tab);
        Assert.IsTrue(chips[1].Name.IsFocused);
        Frames(ui);
        Rect view = box.BoundsInWindow, token = chips[1].Root.BoundsInWindow;
        Assert.IsTrue(token.Y >= view.Y && token.Bottom <= view.Bottom, $"{token} in {view}");
        Assert.IsFalse(box.Editor.Layout.IsShapedUnchecked(100), "the lines passed over are not laid out");

        ui.Window.Press(NamedKey.Tab);
        ui.Window.Press(NamedKey.Enter);
        ui.Window.Press(Key.Space);
        Frames(ui);
        Assert.HasCount(1, document.GetFragment().Segments.Where(part => part.Token is not null).ToList());
        Assert.IsTrue(box.IsFocused, "the focus of a token that goes returns to the box");
        Assert.AreEqual((document.Length, document.Length), box.Selection, "with the caret where the token was");
    }

    [TestMethod]
    public void ATokenThatGrowsMovesTheTextAfterItAndWraps()
    {
        Node chip = null!;
        InlineDocument document = Document("aaa *bbb");
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = TextArea(document, _ => chip = Stack().Width(20).Height(10)).Width(200)));
        Rect before = chip.BoundsInWindow;
        float caret = box.Editor.CaretRect(5, upstream: false).X;
        chip.Width(100);
        ui.Settle();
        Assert.AreEqual(caret + 80, box.Editor.CaretRect(5, upstream: false).X);
        Assert.AreEqual(before.X, chip.BoundsInWindow.X);

        box.Width(120);
        ui.Settle();
        Assert.IsTrue(chip.BoundsInWindow.Y > before.Y, "it no longer fits beside the text before it");
        Assert.IsTrue(chip.BoundsInWindow.X < before.X);

        document.TryReplace(document.Length, document.Length, new InlineFragment(InlineSegment.FromText(string.Concat(Enumerable.Repeat("\nline", 200)))));
        ui.Settle();
        chip.Width(20);
        ui.Settle();
        Assert.AreEqual(caret, box.Editor.CaretRect(5, upstream: false).X, "also once more text was brought into view");
    }

    [TestMethod]
    public void AnEditOverSeveralTokensLeavesTheCaretWhereTheFocusWasInOneReport()
    {
        InlineDocument document = Document("ab * * cd");
        List<Chip> chips = [], others = [];
        TextEditorNode box = null!, other = null!;
        using Harness ui = Harness.Open(() => Column(box = Area(document, chips).Width(300), other = Area(document, others).Width(300)));
        int reports = 0;
        box.OnEditStateChanged(_ => reports++);
        box.Select(0, 0);
        chips[0].Name.Focus();
        Frames(ui);
        reports = 0;
        other.Select(2, 7);
        other.Editor.UpdateComposition("xyz", 3, 0);
        Assert.AreEqual("abxyzcd", document.ToPlainText());
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual((2, 2), box.Selection);
        Assert.AreEqual(1, reports);

        other.Editor.EndComposition();
        Frames(ui);
        chips[^1].Name.Focus();
        reports = 0;
        document.TryReplace(2, 7, new InlineFragment(InlineSegment.FromText("-")));
        Assert.AreEqual("ab-cd", document.ToPlainText());
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual((3, 3), box.Selection, "after what replaced it, however much went around the token");
        Assert.AreEqual(1, reports);
    }

    [TestMethod]
    public void ABoxThatIsNotMountedEditsItsDocumentWithoutBeingHeldByIt()
    {
        InlineDocument document = Document("ab");
        var chips = new List<Chip>();
        TextEditorNode box = Area(document, chips);
        Assert.AreEqual(0, document.Store.AttachedCount);
        Assert.IsTrue(box.TryReplaceToken(1, 2, Ada));
        Assert.AreEqual("a@Ada", document.ToPlainText());
        Assert.AreEqual((2, 2), box.Selection);
        Assert.AreEqual(0, document.Store.AttachedCount);

        box.IsEnabled = false;
        Assert.IsFalse(box.TryReplace(0, 1, InlineFragment.Empty));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => box.TryReplace(0, 3, InlineFragment.Empty));

        document.TryReplace(0, 0, new InlineFragment(InlineSegment.FromToken(Ada)));
        using Harness ui = Harness.Open(() => Column(box));
        Assert.HasCount(2, chips, "mounted, it shows the document as it is");
        Assert.AreEqual(1, document.Store.AttachedCount);
    }

    [TestMethod]
    public void ADisabledAncestorDisablesTheTokensButtonsAndRefusesTheirRemoval()
    {
        InlineDocument document = Document("*");
        var chips = new List<Chip>();
        Node parent = null!;
        using Harness ui = Harness.Open(() => parent = Column(Area(document, chips).Width(300)));
        parent.IsEnabled = false;
        ui.Settle();
        Assert.IsFalse(chips[0].Remove.IsEffectivelyEnabled);
        Assert.IsFalse(chips[0].Token.TryRemove());
        parent.IsEnabled = true;
        Assert.IsTrue(chips[0].Token.TryRemove());
    }

    [TestMethod]
    public void AReadOnlyBoxKeepsItsTokensAndTheirOtherButtons()
    {
        InlineDocument document = Document("*");
        var chips = new List<Chip>();
        TextEditorNode box = null!;
        using Harness ui = Harness.Open(() => Column(box = Area(document, chips).Width(300)));
        box.IsReadOnly = true;
        ui.Settle();
        Assert.IsFalse(chips[0].Remove.IsEnabled, "CanRemove is tracked");
        Assert.IsFalse(chips[0].Token.TryRemove());
        ui.Window.Click(Middle(chips[0].Name));
        Assert.AreEqual(1, chips[0].Opened);
        Assert.AreEqual(1, document.Length);
    }

    [TestMethod]
    public void EachViewHasNodesOfItsOwnForAsLongAsItIsMounted()
    {
        InlineDocument document = Document("*");
        var shown = new Signal<bool>(true);
        List<Chip> here = [], there = [];
        using Harness ui = Harness.Open(() => Column(Area(document, here), Show(() => shown.Value, () => Area(document, there))));
        Assert.AreEqual((1, 1), (here.Count, there.Count));

        shown.Value = false;
        ui.Settle();
        Assert.IsFalse(there[0].Token.TryRemove(), "the view is gone, though the occurrence is not");
        Assert.IsTrue(here[0].Token.CanRemove);
        document.TryReplace(1, 1, new InlineFragment(InlineSegment.FromToken(Ada)));
        Assert.HasCount(1, there, "a view that is gone makes no nodes");

        shown.Value = true;
        ui.Settle();
        Assert.AreEqual((2, 3), (here.Count, there.Count), "shown again, it shows the document as it is");
        Assert.IsTrue(there[1].Token.TryRemove());
        Assert.IsFalse(here[0].Token.TryRemove(), "every view lets go of an occurrence that is removed");
    }
}
