using Fuju.Input;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Split, toggle split and drop-down buttons: their labels, their menus and the keys that open them.</summary>
[TestClass]
public sealed class SplitButtonTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static string MenuText(Harness ui) => Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content;

    [TestMethod]
    public void TheHalvesRunTheActionAndOpenTheMenuWhoseEntriesAreMadeAtEachOpening()
    {
        int clicks = 0, opened = 0;
        SplitButtonNode split = null!;
        using Harness ui = Harness.Open(() => Column(split = SplitButton("Paste", () => clicks++, () => [MenuFlyoutItem("Entry " + ++opened, () => { })])), 400, 300);
        Click(ui, split.PrimaryButton);
        Assert.AreEqual(1, clicks);
        Assert.IsEmpty(ui.Window.Popups);
        for (int i = 1; i < 3; i++)
        {
            Click(ui, split.SecondaryButton);
            Assert.AreEqual("Entry " + i, MenuText(ui));
            PressKey(ui, NamedKey.Escape);
            Finish(ui);
        }

        split.PrimaryButton.Focus();
        PressKey(ui, NamedKey.F4);
        Assert.AreEqual("Entry 3", MenuText(ui));
    }

    [TestMethod]
    public void AToggleSplitButtonTogglesAndMakesItsEntriesAtEachOpening()
    {
        var on = new Signal<bool>(false);
        SplitButtonNode split = null!;
        using Harness ui = Harness.Open(() => Column(split = ToggleSplitButton(Slot(() => on.Value ? "On" : "Off"), () => on.Value, v => on.Value = v,
            () => [MenuFlyoutItem("While " + on.Peek(), () => { })])), 400, 300);
        Click(ui, split.PrimaryButton);
        Assert.IsTrue(on.Value);
        Assert.AreEqual("On", Find<TextNode>(split.PrimaryButton).Content);
        Click(ui, split.SecondaryButton);
        Assert.AreEqual("While True", MenuText(ui));
    }

    [TestMethod]
    public void TheLabelsTakeContentWithANameAndADropDownButtonMakesItsEntriesAtEachOpening()
    {
        var folders = new List<string> { "Inbox" };
        SplitButtonNode split = null!;
        StackLayout drop = null!;
        using Harness ui = Harness.Open(() => Column(
            split = SplitButton(Slot(() => Stack().Width(16).Height(16), "Red"), () => { }, MenuFlyoutItem("Blue", () => { })),
            drop = DropDownButton(Slot(() => Icon(Glyphs.Close), "Folder"), () => [.. folders.Select(f => MenuFlyoutItem(f, () => { }))], Glyphs.Checkmark)), 400, 300);
        Assert.AreEqual("Red", Semantics(ui, split.PrimaryButton).Name);
        Assert.AreEqual("Folder", Semantics(ui, drop).Name);
        folders[0] = "Archive";
        Click(ui, drop);
        Assert.AreEqual("Archive", MenuText(ui));
    }
}
