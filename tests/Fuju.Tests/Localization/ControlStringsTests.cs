using Fuju.Accessibility;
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
            password = PasswordBox(() => "secret", static _ => { }),
            Fuju.Fluent.FluentUI.ColorPicker(Color.Black)).Width(400));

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
        Assert.IsNotNull(FindElement(tree, SemanticRole.Canvas, "Color spectrum"));
        Assert.IsNotNull(FindElement(tree, SemanticRole.Slider, "Hue"));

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
            ColorSpectrum = "色谱",
            Hue = "色调",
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
        Assert.IsNotNull(FindElement(tree, SemanticRole.Canvas, "色谱"));
        Assert.IsNotNull(FindElement(tree, SemanticRole.Slider, "色调"));
    }
}
