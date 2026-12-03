using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class FluentCompositeControlsTests
{
    [TestMethod]
    public void TeachingTipOpensTargetedAndUntargetedFiresActionsAndLightDismisses()
    {
        int actions = 0;
        int closed = 0;
        var isOpen = new Signal<bool>(false);
        Node target = null!;
        TeachingTipNode targeted = null!;
        TeachingTipNode untargeted = null!;

        using var ui = Harness.Open(() => Column(
            target = Button("Anchor", () => { }).TeachingTip(
                title: "Tip",
                subtitle: "Details",
                actionButtonContent: "Learn",
                onActionClick: () => actions++,
                closeButtonContent: "Dismiss",
                onCloseClick: () => closed++,
                isLightDismissEnabled: true,
                placement: TeachingTipPlacement.Bottom),
            untargeted = TeachingTip(
                title: "Notice",
                subtitle: "Global",
                isOpen: () => isOpen.Value,
                onClosed: () => closed++)).Padding(20), 600, 500);

        targeted = TeachingTipNode.Of(target)!;
        targeted.Open();
        ui.Settle();
        Assert.IsTrue(targeted.IsOpen);
        Assert.HasCount(2, ui.Platform.Windows);

        TestWindow popup = ui.Platform.Windows[1];
        popup.Settle(400);
        popup.Click(Find<TextNode>(targeted.Popup.Opened!.Root!, t => t.Content == "Learn"));
        ui.Settle();
        Assert.AreEqual(1, actions);

        popup.Click(Find<TextNode>(targeted.Popup.Opened!.Root!, t => t.Content == "Dismiss"));
        ui.Settle();
        Assert.IsFalse(targeted.IsOpen);
        Assert.AreEqual(1, closed);

        // Light-dismiss Escape closes targeted tip.
        targeted.Open();
        ui.Settle();
        Assert.IsTrue(targeted.IsOpen);
        ui.Window.Press(NamedKey.Escape);
        ui.Settle();
        Assert.IsFalse(targeted.IsOpen);

        // Untargeted tip opens via reactive isOpen and closes via Close().
        isOpen.Value = true;
        ui.Settle();
        Assert.IsTrue(untargeted.IsOpen);
        untargeted.Close();
        ui.Settle();
        Assert.IsFalse(untargeted.IsOpen);
    }

    [TestMethod]
    public void SettingsCardAndSettingsExpanderClickExpandKeyboardAndReplayWork()
    {
        int cardClicks = 0;
        var expanded = new Signal<bool>(false);
        SettingsCardNode card = null!;
        SettingsExpanderNode expander = null!;

        using var ui = Harness.Open(() => Column(
            card = SettingsCard("Network", description: "Configure proxy", onClick: () => cardClicks++),
            expander = SettingsExpander(
                "Advanced",
                items: [Text("Hidden setting")],
                description: "More options",
                isExpanded: () => expanded.Value,
                setExpanded: v => expanded.Value = v)).Gap(8).Padding(12), 480, 400);

        AssertSameAsFullRepaint(ui, "SettingsCard and collapsed SettingsExpander");
        Assert.IsTrue(card.IsClickable);
        Assert.IsFalse(expander.IsExpanded);

        ui.Window.Click(card);
        Finish(ui);
        Assert.AreEqual(1, cardClicks);

        ui.Window.Click(expander.HeaderRow);
        Finish(ui);
        Assert.IsTrue(expander.IsExpanded);
        Assert.IsNotNull(TryFind<TextNode>(ui.Root, t => t.Content == "Hidden setting"));
        AssertSameAsFullRepaint(ui, "SettingsExpander expanded");

        expander.HeaderRow.Focus();
        Finish(ui);
        Space(ui);
        Assert.IsFalse(expander.IsExpanded);
    }

    [TestMethod]
    public void SplitButtonAndToggleSplitButtonSeparatePrimaryClickAndFlyoutOpen()
    {
        int primaryClicks = 0;
        var toggleChecked = new Signal<bool>(false);
        int menuClicks = 0;
        SplitButtonNode split = null!;
        SplitButtonNode toggleSplit = null!;

        using var ui = Harness.Open(() => Column(
            split = SplitButton("Run", () => primaryClicks++, MenuFlyoutItem("Option", () => menuClicks++)),
            toggleSplit = ToggleSplitButton("Pin", () => toggleChecked.Value, v => toggleChecked.Value = v,
                () => Text("Flyout body"))).Gap(8).Padding(12), 400, 300);

        AssertSameAsFullRepaint(ui, "SplitButton initial");

        ui.Window.Click(split.PrimaryButton);
        Finish(ui);
        Assert.AreEqual(1, primaryClicks);
        Assert.HasCount(1, ui.Platform.Windows, "primary click does not open flyout");

        // Alt+Down on PrimaryButton opens the secondary menu without clicking PrimaryButton again.
        split.PrimaryButton.Focus();
        Finish(ui);
        PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Alt);
        Assert.AreEqual(1, primaryClicks);
        Assert.HasCount(2, ui.Platform.Windows, "Alt+Down opens secondary flyout");
        ui.Window.Press(NamedKey.Escape);
        Finish(ui);

        // ToggleSplitButton toggles state on PrimaryButton and opens custom flyout on SecondaryButton.
        ui.Window.Click(toggleSplit.PrimaryButton);
        Finish(ui);
        Assert.IsTrue(toggleChecked.Value);
        ui.Window.Click(toggleSplit.SecondaryButton);
        Finish(ui);
        Assert.HasCount(2, ui.Platform.Windows);
    }

    [TestMethod]
    public void SegmentedPersonPictureAndTagWorkWithKeyboardSemanticsAndReplay()
    {
        var segIndex = new Signal<int>(0);
        SegmentedNode seg = null!;
        PersonPictureNode pic = null!;
        int dismissed = 0;
        var tagChecked = new Signal<bool>(false);

        using var ui = Harness.Open(() => Column(
            seg = Segmented(
                () => segIndex.Value,
                i => segIndex.Value = i,
                SegmentedItem("Day"),
                SegmentedItem("Week"),
                SegmentedItem("Month")),
            pic = PersonPicture(displayName: "Ada Lovelace"),
            Tag("v1.0", onDismiss: () => dismissed++),
            ToggleTag("Pinned", () => tagChecked.Value, v => tagChecked.Value = v)).Gap(8).Padding(12), 480, 300);

        Assert.AreEqual(0, seg.Selected);
        Assert.IsNotNull(TryFind<TextNode>(pic, t => t.Content == "AL"), "PersonPicture derives two-letter initials");
        AssertSameAsFullRepaint(ui, "Segmented, PersonPicture, Tag initial");

        // Click second segment then ArrowRight to third segment.
        ui.Window.Click(seg.SegmentButtons[1]);
        Finish(ui);
        Assert.AreEqual(1, segIndex.Value);
        seg.SegmentButtons[1].Focus();
        Finish(ui);
        PressKey(ui, NamedKey.ArrowRight);
        Assert.AreEqual(2, segIndex.Value);
        AssertSameAsFullRepaint(ui, "Segmented after transition settles");

        // Dismissible Tag and ToggleTag interaction + semantics.
        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "Pinned"));
        Finish(ui);
        Assert.IsTrue(tagChecked.Value);

        ui.Host.Semantics!.Activate();
        Finish(ui);
        AccessibleElement dismissBtn = ui.Host.ReadAccessibility()!.DescendantsAndSelf()
            .First(e => e.Role == SemanticRole.Button && (e.Name?.Contains("Dismiss", StringComparison.OrdinalIgnoreCase) == true || e.Name?.Contains("Close", StringComparison.OrdinalIgnoreCase) == true));
        ui.Window.Click(new Point(dismissBtn.Bounds.X + dismissBtn.Bounds.Width * 0.5f, dismissBtn.Bounds.Y + dismissBtn.Bounds.Height * 0.5f));
        Finish(ui);
        Assert.AreEqual(1, dismissed);
    }
}
