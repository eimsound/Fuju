using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class PagerControlTests
{
    private static Node FindButtonWithText(Node root, string text)
    {
        foreach (Node child in root.Children)
        {
            if (ContainsText(child, text))
                return child;
        }

        throw new AssertFailedException($"No button containing '{text}' found.");
    }

    private static bool ContainsText(Node node, string text)
    {
        if (node is TextNode t && string.Equals(t.Content, text, StringComparison.Ordinal))
            return true;
        foreach (Node child in node.Children)
        {
            if (ContainsText(child, text))
                return true;
        }

        return false;
    }

    private static bool HasText(Node root, string text)
    {
        foreach (Node child in root.Children)
        {
            if (ContainsText(child, text))
                return true;
        }

        return false;
    }

    private static int CountText(Node root, string text)
    {
        int count = root is TextNode t && string.Equals(t.Content, text, StringComparison.Ordinal) ? 1 : 0;
        foreach (Node child in root.Children)
            count += CountText(child, text);
        return count;
    }

    [TestMethod]
    public void AutoModeUsesComboBoxUpToThresholdAndNumberBoxBeyond()
    {
        var count = new Signal<int>(5);
        var page = new Signal<int>(0);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(() => count.Value, () => page.Value, i => page.Value = i)), 600, 120);
        Assert.AreEqual(PagerControlDisplayMode.ComboBox, pager.EffectiveDisplayMode);
        Assert.IsTrue(pager.ComboBoxSelector.IsVisible);
        Assert.IsFalse(pager.NumberBoxSlot.IsVisible);

        count.Value = PagerControlStyles.AutoComboBoxThreshold + 5;
        ui.Settle();
        Assert.AreEqual(PagerControlDisplayMode.NumberBox, pager.EffectiveDisplayMode);
        Assert.IsFalse(pager.ComboBoxSelector.IsVisible);
        Assert.IsTrue(pager.NumberBoxSlot.IsVisible);
        Assert.AreEqual(1, pager.NumberBoxSlot.Children.Length);
    }

    [TestMethod]
    public void ButtonPanelShowsSlidingWindowAndSelectsPages()
    {
        var page = new Signal<int>(0);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(12, () => page.Value, i => page.Value = i,
            displayMode: PagerControlDisplayMode.ButtonPanel)), 700, 120);
        Assert.AreEqual(7, pager.ButtonPanel.Children.Length);
        Assert.IsFalse(HasText(pager.ButtonPanel, "6"));

        ui.Window.Click(FindButtonWithText(pager.ButtonPanel, "12"));
        ui.Settle();
        Assert.AreEqual(11, page.Value);
        Assert.IsTrue(HasText(pager.ButtonPanel, "8"));
        Assert.IsTrue(HasText(pager.ButtonPanel, "1"));

        page.Value = 5;
        ui.Settle();
        Assert.IsTrue(HasText(pager.ButtonPanel, "5"));
        Assert.IsTrue(HasText(pager.ButtonPanel, "6"));
        Assert.IsTrue(HasText(pager.ButtonPanel, "7"));
        Assert.AreEqual(2, CountText(pager.ButtonPanel, "…"));
    }

    [TestMethod]
    public void KeyboardNavigationHandlesPageUpDownHomeEndExceptInsideTextEditor()
    {
        var page = new Signal<int>(2);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(12, () => page.Value, i => page.Value = i,
            displayMode: PagerControlDisplayMode.NumberBox)), 600, 120);
        pager.PreviousButton.Focus();

        PressKey(ui, NamedKey.PageDown);
        Assert.AreEqual(3, page.Value);

        PressKey(ui, NamedKey.PageUp);
        Assert.AreEqual(2, page.Value);

        PressKey(ui, NamedKey.End);
        Assert.AreEqual(11, page.Value);

        PressKey(ui, NamedKey.Home);
        Assert.AreEqual(0, page.Value);

        NumberBoxNode box = (NumberBoxNode)pager.NumberBoxSlot.Children[0];
        box.Field.Focus();
        page.Value = 4;
        ui.Settle();
        PressKey(ui, NamedKey.Home);
        Assert.AreEqual(4, page.Value);
    }

    [TestMethod]
    public void ThePageButtonsAreOneTabStopWhoseArrowsMoveFocusWithoutTurningThePage()
    {
        var page = new Signal<int>(2);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(12, () => page.Value, i => page.Value = i,
            displayMode: PagerControlDisplayMode.ButtonPanel)), 700, 120);
        pager.PreviousButton.Focus();

        PressKey(ui, NamedKey.Tab);
        Assert.IsTrue(ContainsText(ui.Host.FocusedNode!, "3"), "Tab enters the pages at the current one");
        PressKey(ui, NamedKey.Tab);
        Assert.AreEqual(pager.NextButton, ui.Host.FocusedNode, "one Tab leaves the pages");
        PressKey(ui, NamedKey.Tab, KeyModifiers.Shift);
        Assert.IsTrue(ContainsText(ui.Host.FocusedNode!, "3"));

        PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.IsTrue(ContainsText(ui.Host.FocusedNode!, "3"), "an arrow with a modifier is not the pager's");
        PressKey(ui, NamedKey.ArrowRight);
        PressKey(ui, NamedKey.ArrowRight);
        Assert.IsTrue(ContainsText(ui.Host.FocusedNode!, "5"));
        Assert.AreEqual(2, page.Value, "an arrow turns no page");
        PressKey(ui, NamedKey.ArrowRight);
        PressKey(ui, NamedKey.ArrowRight);
        Assert.IsTrue(ContainsText(ui.Host.FocusedNode!, "12"), "past the ellipsis, and no further than the last");
        PressKey(ui, NamedKey.Tab);
        Assert.AreEqual(pager.NextButton, ui.Host.FocusedNode, "one Tab leaves the pages from any of them");

        FindButtonWithText(pager.ButtonPanel, "3").Focus();
        PressKey(ui, NamedKey.ArrowLeft);
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(1, page.Value);
        Assert.IsTrue(ContainsText(ui.Host.FocusedNode!, "2"), "focus stays on the page it turned to");
        PressKey(ui, NamedKey.PageDown);
        Assert.AreEqual(2, page.Value);
        Assert.IsTrue(ContainsText(ui.Host.FocusedNode!, "3"));
    }

    [TestMethod]
    public void ANumberTypedAndNotCommittedOutlivesAChangeOfThePageCount()
    {
        var count = new Signal<int>(20);
        var page = new Signal<int>(0);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(() => count.Value, () => page.Value, i => page.Value = i)), 600, 120);
        NumberBoxNode box = (NumberBoxNode)pager.NumberBoxSlot.Children[0];
        box.Field.Focus();
        box.Field.Text = "25";

        count.Value = 30;
        ui.Settle();
        NumberBoxNode replaced = (NumberBoxNode)pager.NumberBoxSlot.Children[0];
        Assert.AreEqual(30, replaced.Maximum);
        Assert.AreSame(replaced.Field, ui.Host.FocusedNode);
        Assert.AreEqual("25", replaced.Field.Text);
        Assert.AreEqual(0, page.Value);

        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(24, page.Value);
    }

    [TestMethod]
    public void ThePageButtonsCanLeaveOutTheFirstAndLastPages()
    {
        var page = new Signal<int>(5);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(12, () => page.Value, i => page.Value = i,
            displayMode: PagerControlDisplayMode.ButtonPanel)), 700, 120);
        pager.ButtonPanelAlwaysShowFirstLastPageIndex = false;
        ui.Settle();
        Assert.AreEqual(3, pager.ButtonPanel.Children.Length);
        Assert.IsFalse(HasText(pager.ButtonPanel, "12"));
    }

    [TestMethod]
    public void AnUnknownPageCountOffersTheNextPageAndNoLastOne()
    {
        var page = new Signal<int>(0);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(-1, () => page.Value, i => page.Value = i)), 700, 120);
        Assert.AreEqual(PagerControlDisplayMode.NumberBox, pager.EffectiveDisplayMode);
        Assert.IsFalse(pager.LastButton.IsVisible);

        ui.Window.Click(pager.NextButton);
        ui.Settle();
        Assert.AreEqual(1, page.Value);

        pager.DisplayMode = PagerControlDisplayMode.ButtonPanel;
        page.Value = 40;
        ui.Settle();
        Assert.IsTrue(HasText(pager.ButtonPanel, "40"));
        Assert.IsTrue(HasText(pager.ButtonPanel, "42"));
        Assert.IsTrue(pager.NextButton.IsEffectivelyEnabled);
    }

    [TestMethod]
    public void TheLabelsBesideTheSelectorTakeContentAndGoBackToTheirDefaults()
    {
        PagerControlNode pager = null!;
        using var ui = Harness.Open(() => Stack(pager = PagerControl(5, prefixText: Slot(() => Row(Text("Sheet"))))), 600, 120);
        Assert.IsTrue(HasText(ui.Host.Root!, "Sheet"));

        pager.SuffixText(Slot(() => Row(Text("in all"))));
        pager.PrefixText = null;
        ui.Settle();
        Assert.IsTrue(HasText(ui.Host.Root!, "in all"));
        Assert.IsTrue(HasText(ui.Host.Root!, "Page"));
        Assert.IsFalse(HasText(ui.Host.Root!, "Sheet"));
    }
}
