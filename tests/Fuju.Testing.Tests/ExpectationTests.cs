using System.Text;
using Fuju.Accessibility;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Testing.Tests;

/// <summary>A settings page with one control of each kind, as an application writes it.</summary>
internal sealed partial class SettingsPage : Component
{
    [State] public partial bool WiFi { get; set; }
    [State] public partial bool? Sync { get; set; } = true;
    [State] public partial bool Bold { get; set; } = true;
    [State] public partial double Volume { get; set; } = 30;
    [State] public partial double Copies { get; set; } = 2;
    [State] public partial string Name { get; set; } = "Ada";
    [State] public partial string? Colour { get; set; } = "Red";
    [State] public partial int Size { get; set; }
    [State] public partial int View { get; set; }
    [State] public partial int Tab { get; set; } = 1;
    [State] public partial bool ShowError { get; set; }

    /// <summary>How many times each setter was called, to see that an action on a control already so does nothing.</summary>
    public int Changes { get; private set; }

    protected override Node Build() =>
        Column(
            ToggleSwitch("Wi-Fi", () => WiFi, v => { WiFi = v; Changes++; }).TestId("wifi"),
            CheckBox("Sync", () => Sync, v => { Sync = v; Changes++; }).TestId("sync"),
            ToggleButton("Bold", () => Bold, v => { Bold = v; Changes++; }).TestId("bold"),
            Slider(() => Volume, v => { Volume = v; Changes++; }).AccessibleName("Volume").TestId("volume"),
            NumberBox(() => Copies, v => { Copies = v; Changes++; }, minimum: 1, maximum: 10).AccessibleName("Copies").TestId("copies"),
            TextField(() => Name, v => { Name = v; Changes++; }).AccessibleName("Name").TestId("name")
                .Validation(Validation.Error("Too short")),
            ComboBox(() => Colour, v => { Colour = v; Changes++; }, ["Red", "Green", "Blue"]).AccessibleName("Colour").TestId("colour"),
            RadioButtons(() => Size, v => { Size = v; Changes++; }, "Small", "Large").TestId("size"),
            SelectorBar(() => View, v => { View = v; Changes++; }, SelectorBarItem("List"), SelectorBarItem("Grid")).TestId("view"),
            Expander("Advanced", () => Text("Nothing here")).TestId("advanced"),
            TabView(() => Tab, v => { Tab = v; Changes++; }, TabViewItem("General", () => Text("g")), TabViewItem("Privacy", () => Text("p"))).TestId("tabs"),
            Button("Save", () => ShowError = true).TestId("save").Enabled(true),
            Button("Delete", () => { }).TestId("delete").Enabled(false),
            Show(() => ShowError, () => Text("Could not save").TestId("error").Background(ThemeColors.Foreground).Exit(s => s.Opacity(0)))
        ).Padding(8).Gap(4);
}

[TestClass]
public sealed class ExpectationTests
{
    private static UITest MountSettings(out SettingsPage page)
    {
        SettingsPage? mounted = null;
        var ui = UITest.Mount(() => mounted = new SettingsPage(), new Size(500, 900));
        page = mounted!;
        return ui;
    }

    [TestMethod]
    public void ExpectationsReadWhatEachControlIsSetToThroughTheSemanticTree()
    {
        using UITest ui = MountSettings(out _);
        ui.Expect("wifi").IsUnchecked().HasName("Wi-Fi").IsEnabled().IsVisible();
        ui.Expect("sync").IsChecked();
        ui.Expect("bold").IsChecked();
        ui.Expect("volume").HasValue(30);
        ui.Expect("copies").HasValue(2).HasName("Copies");
        ui.Expect("name").HasValue("Ada").HasText("Ada").IsInvalid();
        ui.Expect("colour").HasValue("Red").IsCollapsed();
        ui.Expect("size").HasSelected("Small");
        ui.Expect("view").HasSelected("List");
        ui.Expect("tabs").HasSelected("Privacy");
        ui.Expect("advanced").IsCollapsed();
        ui.Expect(ui.FindByRole(SemanticRole.Tab, "Privacy")).IsSelected();
        ui.Expect(ui.FindByRole(SemanticRole.Tab, "General")).IsNotSelected();
        ui.Expect("save").IsValid().HasText("Save");
        ui.Expect("delete").IsDisabled();
        ui.Expect(ui.FindByLabel("Colour")).HasValue("Red");
        Assert.HasCount(1, ui.FindAllAccessible(SemanticRole.Switch));

        ui.Click("save");
        ui.Expect("error").IsVisible().ContainsText("save").HasBackground(ThemeColors.Foreground)
            .HasBackground(ui.Theme.Get(ThemeColors.Foreground));
    }

    [TestMethod]
    public void AFailureSaysWhatWasExpectedWhereTheNodeIsAndWhatTheWindowHolds()
    {
        using UITest ui = MountSettings(out _);
        var wrongText = Assert.ThrowsExactly<UITestException>(() => ui.Within("tabs").Expect("name").Exists());
        StringAssert.StartsWith(wrongText.Message, "Expected \"name\" inside TabViewNode \"tabs\" to be in the window, but there is no node with that test identifier.");

        var e = Assert.ThrowsExactly<UITestException>(() => ui.Expect("name").HasText("Grace"));
        string[] lines = e.Message.Split('\n');
        Assert.AreEqual("Expected \"name\" to have the text \"Grace\", but it has \"Ada\".", lines[0]);
        StringAssert.StartsWith(lines[1], "Where: TextEditorNode \"name\"");
        Assert.AreEqual("The window as assistive technology sees it:", lines[2]);
        StringAssert.Contains(e.Message, "Switch \"Wi-Fi\", off  [test id \"wifi\"]");
        StringAssert.Contains(e.Message, "      Tab \"Privacy\", selected");

        var notCheckable = Assert.ThrowsExactly<UITestException>(() => ui.Expect("save").IsChecked());
        StringAssert.StartsWith(notCheckable.Message, "Expected \"save\" to be on, but it is a Button, which is neither on nor off.");

        var noElement = Assert.ThrowsExactly<UITestException>(() => ui.Expect(ui.FindByText("Wi-Fi")).HasName("Wi-Fi"));
        StringAssert.Contains(noElement.Message, "has no accessible element of its own");

        var absent = Assert.ThrowsExactly<UITestException>(() => ui.Expect("advanced").IsAbsent());
        StringAssert.StartsWith(absent.Message, "Expected \"advanced\" to be absent, but it is there.");
    }

    [TestMethod]
    public void AMessageShortensAValueWithoutSplittingACharacter()
    {
        using UITest ui = MountSettings(out SettingsPage page);
        page.Name = new string('a', 39) + "\U0001F600 and more";
        var e = Assert.ThrowsExactly<UITestException>(() => ui.Expect("name").HasText("Grace"));
        StringAssert.Contains(e.Message, "value \"" + new string('a', 39) + "...\"");
        _ = new UTF8Encoding(false, throwOnInvalidBytes: true).GetByteCount(e.Message); // A lone surrogate throws.
    }

    [TestMethod]
    public void AnExpectationFindsItsNodeAgainOnEveryCall()
    {
        using UITest ui = MountSettings(out SettingsPage page);
        Expectation error = ui.Expect("error");
        Expectation message = ui.ExpectText("Could not save");
        error.IsAbsent();
        message.IsAbsent();
        ui.Click("save");
        error.IsVisible().HasText("Could not save");
        ui.ExpectText("Could not save").IsVisible();
        ui.Within("tabs").ExpectText("Could not save").IsAbsent();
        ui.Within("tabs").ExpectText("p").IsVisible();
        var notThere = Assert.ThrowsExactly<UITestException>(() => ui.Within("tabs").ExpectText("Could not save").IsVisible());
        StringAssert.StartsWith(notThere.Message, "Expected the text \"Could not save\" inside TabViewNode \"tabs\" to be visible, but no text node has that text.");

        page.ShowError = false;
        var leaving = Assert.ThrowsExactly<UITestException>(() => error.IsAbsent());
        StringAssert.Contains(leaving.Message, "leaving: run its exit to the end first");
        ui.RunAnimations();
        error.IsAbsent();
        message.IsAbsent();
    }

    [TestMethod]
    public void FocusOnAPartOfAControlIsTheControlsFocus()
    {
        using UITest ui = MountSettings(out _);
        Node wifi = ui.FindByTestId("wifi");
        Assert.IsFalse(ui.Focus(wifi), "a toggle switch takes focus on a part of itself");
        ui.Tab();
        Assert.AreNotEqual(wifi, ui.FocusedNode);
        ui.Expect("wifi").IsFocused();
        ui.Expect("copies").IsNotFocused();
        ui.Fill("copies", "3");
        ui.Expect("copies").IsFocused();
        ui.Expect("wifi").IsNotFocused();
    }

    [TestMethod]
    public void IntentActionsReachTheirControlAndDoNothingWhenItIsAlreadySo()
    {
        using UITest ui = MountSettings(out SettingsPage page);

        ui.Check("wifi");
        ui.Expect("wifi").IsChecked();
        ui.Uncheck("sync");
        ui.Expect("sync").IsUnchecked();
        ui.Uncheck("bold");
        ui.Expect("bold").IsUnchecked();
        ui.Select("size", "Large");
        ui.Expect("size").HasSelected("Large");
        ui.Select("view", "Grid");
        ui.Expect("view").HasSelected("Grid");
        ui.Select("tabs", "General");
        ui.Expect("tabs").HasSelected("General");
        ui.SetValue("volume", 70);
        ui.Expect("volume").HasValue(70);
        ui.SetValue("copies", 5);
        ui.Expect("copies").HasValue(5);
        ui.Fill("name", "Grace");
        ui.Expect("name").HasText("Grace");
        ui.Expect("name").HasValue("Grace");
        Assert.AreEqual("Grace", page.Name);
        ui.Expand("advanced");
        ui.Expect("advanced").IsExpanded();
        ui.Collapse("advanced");
        ui.Expect("advanced").IsCollapsed();

        int changes = page.Changes;
        ui.Check("wifi");
        ui.Uncheck("sync");
        ui.Uncheck("bold");
        ui.Select("size", "Large");
        ui.Select("tabs", "General");
        ui.Collapse("advanced");
        ui.Select("colour", "Red");
        Assert.AreEqual(changes, page.Changes, "an action on a control already in the wanted state does nothing");

        ui.Fill("name", "");
        Assert.AreEqual("", page.Name);

        var notToggle = Assert.ThrowsExactly<UITestException>(() => ui.Check("save"));
        StringAssert.Contains(notToggle.Message, "it is a Button, which is neither on nor off");
    }

    [TestMethod]
    public void SelectOpensAComboBoxAndChoosesFromItsList()
    {
        using UITest ui = MountSettings(out SettingsPage page);
        ui.Expand("colour");
        ui.Expect("colour").IsExpanded();
        ui.Collapse("colour");
        ui.Expect("colour").IsCollapsed();

        ui.Select("colour", "Blue");
        ui.Expect("colour").HasValue("Blue").IsCollapsed();
        Assert.AreEqual("Blue", page.Colour);

        var missing = Assert.ThrowsExactly<UITestException>(() => ui.Select("colour", "Purple"));
        StringAssert.Contains(missing.Message, "no option named \"Purple\"");
    }

    [TestMethod]
    public void AScopedQueryExpectsAndFindsByRoleInsideItsContainer()
    {
        var first = new Signal<bool>(true);
        var second = new Signal<bool>(false);
        using var ui = UITest.Mount(() => Column(
            Column(Text("Terms"), CheckBox("Agree", () => first.Value, v => first.Value = v)).TestId("a"),
            Column(Text("Privacy"), CheckBox("Agree", () => second.Value, v => second.Value = v)).TestId("b"),
            Button("Continue", () => { }).TestId("continue")));
        ui.Audit();

        ui.Expect(ui.Within("a").FindByRole(SemanticRole.CheckBox, "Agree")).IsChecked();
        ui.Expect(ui.Within("b").FindByLabel("Agree")).IsUnchecked();
        Assert.AreNotEqual(ui.Within("a").FindByLabel("Agree"), ui.Within("b").FindByRole(SemanticRole.CheckBox, "Agree"));
        ui.Within("a").ExpectText("Terms").IsVisible();
        ui.Within("a").ExpectText("Privacy").IsAbsent();
        ui.Within("b").ExpectText("Privacy").IsVisible();
        Assert.HasCount(2, ui.FindAllByRole(SemanticRole.CheckBox));
        Assert.HasCount(1, ui.Within("a").FindAllByRole(SemanticRole.CheckBox));
        ui.Expect("continue").IsEnabled();

        var ambiguous = Assert.ThrowsExactly<UITestException>(() => ui.FindByLabel("Agree"));
        StringAssert.StartsWith(ambiguous.Message, "2 accessible elements, each control named \"Agree\", were found, not one:");
        var outside = Assert.ThrowsExactly<UITestException>(() => ui.Within("a").Expect("continue").Exists());
        StringAssert.StartsWith(outside.Message, "Expected \"continue\" inside ColumnLayout \"a\" to be in the window, but there is no node with that test identifier.");
        var none = Assert.ThrowsExactly<UITestException>(() => ui.Within("a").FindByRole(SemanticRole.Switch));
        StringAssert.StartsWith(none.Message, "No accessible Switch was found inside ColumnLayout \"a\".");
    }

    [TestMethod]
    public void AuditPassesAWellMadeWindowAndListsEveryFailure()
    {
        using (UITest good = MountSettings(out _))
            good.Audit();

        var on = new Signal<bool>(false);
        using var ui = UITest.Mount(() => Column(
            ToggleSwitch(() => on.Value, v => on.Value = v).TestId("switch"),
            TextField().TestId("field"),
            Column(Text("one").TestId("row"), Text("two").TestId("row")),
            Column(Button("", () => { }), Button("", () => { })).TestId("toolbar")));
        var e = Assert.ThrowsExactly<UITestException>(ui.Audit);
        StringAssert.StartsWith(e.Message, "The window fails its audit in 5 places:");
        string[] unnamed = e.Message.Split('\n').Where(l => l.Contains("in ColumnLayout \"toolbar\"", StringComparison.Ordinal)).ToArray();
        Assert.HasCount(2, unnamed);
        Assert.AreNotEqual(unnamed[0], unnamed[1], "each line locates its own button");
        StringAssert.Contains(unnamed[0], "has no name a screen reader can say");
        Assert.DoesNotContain("as assistive technology sees it", e.Message, "the failures are the message");
        StringAssert.Contains(e.Message, "The test identifier \"row\" is on 2 nodes:");
        StringAssert.Contains(e.Message, "TextNode \"row\" showing \"one\", at ");
        StringAssert.Contains(e.Message, "TextNode \"row\" showing \"two\", at ");
        var twice = Assert.ThrowsExactly<UITestException>(() => ui.Expect("row").Exists());
        StringAssert.StartsWith(twice.Message, "2 nodes with the test identifier \"row\" were found, not one:");
        StringAssert.Contains(e.Message, "Switch, the node ColumnLayout \"switch\" has no name a screen reader can say");
        StringAssert.Contains(e.Message, "TextInput, the node TextEditorNode \"field\" has no name a screen reader can say");
    }
}
