using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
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
    public void NavigationButtonsStepClampAndRespectVisibilityRules()
    {
        var page = new Signal<int>(0);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(5, () => page.Value, i => page.Value = i)), 600, 120);
        Assert.IsFalse(pager.FirstButton.IsEffectivelyEnabled);
        Assert.IsFalse(pager.PreviousButton.IsEffectivelyEnabled);
        Assert.IsTrue(pager.NextButton.IsEffectivelyEnabled);
        Assert.IsTrue(pager.LastButton.IsEffectivelyEnabled);

        ui.Window.Click(pager.NextButton);
        ui.Settle();
        Assert.AreEqual(1, page.Value);
        Assert.IsTrue(pager.FirstButton.IsEffectivelyEnabled);
        Assert.IsTrue(pager.PreviousButton.IsEffectivelyEnabled);

        ui.Window.Click(pager.LastButton);
        ui.Settle();
        Assert.AreEqual(4, page.Value);
        Assert.IsFalse(pager.NextButton.IsEffectivelyEnabled);
        Assert.IsFalse(pager.LastButton.IsEffectivelyEnabled);

        ui.Window.Click(pager.PreviousButton);
        ui.Settle();
        Assert.AreEqual(3, page.Value);

        ui.Window.Click(pager.FirstButton);
        ui.Settle();
        Assert.AreEqual(0, page.Value);

        pager.FirstButtonVisibility = PagerControlButtonVisibility.HiddenOnEdge;
        pager.LastButtonVisibility = PagerControlButtonVisibility.Hidden;
        ui.Settle();

        Assert.IsFalse(pager.FirstButton.IsVisible);
        Assert.IsFalse(pager.LastButton.IsVisible);

        page.Value = 2;
        ui.Settle();
        Assert.IsTrue(pager.FirstButton.IsVisible);
        Assert.IsFalse(pager.LastButton.IsVisible);
    }

    [TestMethod]
    public void ComboBoxSelectsPage()
    {
        var page = new Signal<int>(0);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(5, () => page.Value, i => page.Value = i,
            displayMode: PagerControlDisplayMode.ComboBox)), 600, 400);
        ui.Window.Click(pager.ComboBoxSelector);
        ui.Pump();

        ui.Window.Popups[0].Click(pager.ComboBoxSelector.ItemRows[2]);
        ui.Pump();
        Assert.AreEqual(2, page.Value);
    }

    [TestMethod]
    public void NumberBoxCommitsAndStepsWithinBounds()
    {
        var page = new Signal<int>(0);
        PagerControlNode pager = null!;

        using var ui = Harness.Open(() => Stack(pager = PagerControl(15, () => page.Value, i => page.Value = i,
            displayMode: PagerControlDisplayMode.NumberBox)), 600, 120);
        NumberBoxNode box = (NumberBoxNode)pager.NumberBoxSlot.Children[0];
        Assert.AreEqual(1.0, box.Minimum);
        Assert.AreEqual(15.0, box.Maximum);

        ui.Window.Click(box.UpButton!);
        ui.Settle();
        Assert.AreEqual(1, page.Value);

        box.Field.Focus();
        box.Field.Text = "12";
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(11, page.Value);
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
    public void ZeroPagesAccessibilityAndRightToLeftLayoutWork()
    {
        PagerControlNode empty = null!;
        using (var ui = Harness.Open(() => Stack(empty = PagerControl(0)), 600, 120))
        {
            Assert.AreEqual(-1, empty.SelectedPageIndex);
            Assert.IsFalse(empty.FirstButton.IsEffectivelyEnabled);
            Assert.IsFalse(empty.PreviousButton.IsEffectivelyEnabled);
            Assert.IsFalse(empty.NextButton.IsEffectivelyEnabled);
            Assert.IsFalse(empty.LastButton.IsEffectivelyEnabled);
            Assert.IsFalse(empty.ComboBoxSelector.IsEffectivelyEnabled);

            SemanticTree tree = ui.Host.Semantics!;
            tree.Activate();
            ui.Settle();

            _ = FindElement(tree, SemanticRole.Navigation);
            _ = FindElement(tree, SemanticRole.Button, ControlStrings.Current.First);
            _ = FindElement(tree, SemanticRole.Button, ControlStrings.Current.Previous);
            _ = FindElement(tree, SemanticRole.Button, ControlStrings.Current.Next);
            _ = FindElement(tree, SemanticRole.Button, ControlStrings.Current.Last);
        }

        PagerControlNode rtl = null!;
        using (var ui = Harness.Open(() => Stack((rtl = PagerControl(5)).Direction(LayoutDirection.RightToLeft)), 600, 120))
        {
            Assert.IsGreaterThan(rtl.PreviousButton.Bounds.Origin.X, rtl.FirstButton.Bounds.Origin.X);
            Assert.IsGreaterThan(rtl.LastButton.Bounds.Origin.X, rtl.NextButton.Bounds.Origin.X);
        }

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.DisplayMode = (PagerControlDisplayMode)99);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.FirstButtonVisibility = (PagerControlButtonVisibility)99);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.PreviousButtonVisibility = (PagerControlButtonVisibility)99);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.NextButtonVisibility = (PagerControlButtonVisibility)99);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.LastButtonVisibility = (PagerControlButtonVisibility)99);
    }
}
