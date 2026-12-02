using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Localization;

[TestClass]
public sealed class ControlStringsTests
{
    [TestCleanup]
    public void Cleanup() => ControlStrings.Current = ControlStrings.English;

    [TestMethod]
    public void EnglishDefaultsAndPartialOverridesFallBackToEnglish()
    {
        Assert.AreEqual("Close", ControlStrings.English.Close);
        Assert.AreEqual("Close Tab", ControlStrings.English.CloseTab);
        Assert.AreEqual("Add New Tab", ControlStrings.English.AddNewTab);
        Assert.AreEqual("Delete", ControlStrings.English.Delete);
        Assert.AreEqual("Show Password", ControlStrings.English.ShowPassword);
        Assert.AreEqual("On", ControlStrings.English.ToggleOn);
        Assert.AreEqual("Off", ControlStrings.English.ToggleOff);
        Assert.AreEqual("toggle switch", ControlStrings.English.ToggleSwitchRole);
        Assert.AreEqual("Busy", ControlStrings.English.ProgressBusy);
        Assert.AreEqual("Paused", ControlStrings.English.ProgressPaused);
        Assert.AreEqual("Error", ControlStrings.English.ProgressError);
        Assert.AreEqual("Sorted ascending", ControlStrings.English.SortedAscending);
        Assert.AreEqual("Sorted descending", ControlStrings.English.SortedDescending);

        var partial = new ControlStrings { ToggleOn = "开", ToggleOff = "关" };
        Assert.AreEqual("开", partial.ToggleOn);
        Assert.AreEqual("关", partial.ToggleOff);
        Assert.AreEqual("Close Tab", partial.CloseTab, "unmodified entries fall back to English");
    }

    [TestMethod]
    public void SwappingControlStringsUpdatesControlsAndSemanticsLive()
    {
        var items = new StateList<string>(["A"]);
        bool on = false;
        ColumnLayout toggle = null!;
        ProgressBarNode bar = null!;
        TextEditorNode field = null!;
        TextEditorNode password = null!;
        using var ui = Harness.Open(() => Column(
            toggle = ToggleSwitch(() => on, v => on = v),
            TabView(TabViewItem("One", () => Text("1"), () => { })),
            TabView(() => items, static s => s, static s => TabViewItem(s, () => Text(s), () => { }), () => "A", static _ => { }, add: () => { }),
            InfoBar(InfoBarSeverity.Informational, "Notice", "Body", closed: () => { }),
            bar = ProgressBar(showPaused: () => true),
            field = TextField(() => "abc", static _ => { }),
            password = PasswordBox(() => "secret", static _ => { })).Width(400));

        SemanticTree tree = Activate(ui);
        TextNode toggleLabel = Find<TextNode>(toggle, static t => t.Content == "Off");
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "Close Tab"));
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "Add New Tab"));
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "Close"));
        field.Focus();
        Settle(ui);
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "Delete"));
        password.Focus();
        Settle(ui);
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "Show Password"));
        Assert.AreEqual("toggle switch", FindElement(tree, SemanticRole.Switch).Properties.RoleDescription);
        Assert.AreEqual("Paused", bar.SemanticRecord!.Properties.Description);

        ControlStrings.Current = new ControlStrings
        {
            ToggleOff = "关",
            ToggleOn = "开",
            ToggleSwitchRole = "开关",
            CloseTab = "关闭标签页",
            AddNewTab = "新建标签页",
            Close = "关闭",
            ProgressPaused = "已暂停",
            Delete = "清除",
            ShowPassword = "显示密码",
        };
        ui.Window.RequestFrame();
        Settle(ui);

        Assert.AreEqual("关", toggleLabel.Content);
        Assert.AreEqual("开关", FindElement(tree, SemanticRole.Switch).Properties.RoleDescription);
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "关闭标签页"));
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "新建标签页"));
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "关闭"));
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "显示密码"));
        field.Focus();
        Settle(ui);
        Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "清除"));
        Assert.AreEqual("已暂停", bar.SemanticRecord!.Properties.Description);
    }

    [TestMethod]
    public void DialogShowUsesLocalizedDefaultCloseLabelOnlyWhenOmitted()
    {
        ControlStrings.Current = new ControlStrings { Close = "关闭" };
        using UITest ui = UITest.Mount(() => Column(
            Button("DefaultClose", () => _ = Dialog.Show("T1", "Body1")),
            Button("NoClose", () => _ = Dialog.Show("T2", "Body2", primary: "OK", close: null)),
            Button("CustomClose", () => _ = Dialog.Show("T3", "Body3", close: "Cancel"))));

        ui.Click(ui.FindByText("DefaultClose"));
        Assert.AreEqual(1, ui.FindAllContainingText("关闭").Count, "omitting close uses ControlStrings.Current.Close");
        ui.Click(ui.FindByText("关闭"));
        ui.RunAnimations();

        ui.Click(ui.FindByText("NoClose"));
        Assert.AreEqual(1, ui.FindAllContainingText("OK").Count);
        Assert.AreEqual(0, ui.FindAllContainingText("关闭").Count, "explicit close: null omits the close button");
        ui.Click(ui.FindByText("OK"));
        ui.RunAnimations();

        ui.Click(ui.FindByText("CustomClose"));
        Assert.AreEqual(1, ui.FindAllContainingText("Cancel").Count, "explicit close overrides ControlStrings.Current.Close");
        ui.Click(ui.FindByText("Cancel"));
        ui.RunAnimations();
    }
}
