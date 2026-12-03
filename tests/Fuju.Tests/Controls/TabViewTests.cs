using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TabViewTests
{
    private sealed class Model : Observable
    {
        public int Selected { get => Get(ref field); set => Set(ref field, value); }

        public int Closed { get; set; } = -1;
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Harness Ui, TabViewNode Tabs, Model Model) Open(int count = 3, float width = 600, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        var model = new Model();
        TabViewNode tabs = null!;
        var items = new TabViewItem[count];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            items[i] = TabViewItem("Tab " + i, () => Text("Content " + index), () => model.Closed = index);
        }

        Harness ui = Harness.Open(() => Column(Button("Before", () => { }), tabs = TabView(() => model.Selected, i => model.Selected = i, items).Height(200)).Direction(direction),
            width: width, height: 300);
        return (ui, tabs, model);
    }

    [TestMethod]
    public void ArrowsMoveFocusOnlyEnterSelectsAndTheStripIsOneTabStop()
    {
        var (ui, tabs, model) = Open();
        using (ui)
        {
            ui.Window.Tab();
            ui.Window.Tab();
            Assert.AreEqual(tabs.Headers[0], ui.Host.FocusedNode);
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(tabs.Headers[1], ui.Host.FocusedNode);
            Assert.AreEqual(0, model.Selected, "selection does not follow focus");
            ui.Window.Press(Key.Enter);
            Assert.AreEqual(1, model.Selected);
            PressKey(ui, NamedKey.End);
            Assert.AreEqual(tabs.Headers[2], ui.Host.FocusedNode);
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(tabs.Headers[0], ui.Host.FocusedNode, "wraps");
            ui.Window.Press(Key.Space);
            Assert.AreEqual(0, model.Selected);
        }
    }

    [TestMethod]
    public void ControlTabCyclesTheSelectionAndControlF4AsksToClose()
    {
        var (ui, tabs, model) = Open();
        using (ui)
        {
            tabs.Headers[0].Focus();
            ui.Window.Press(Key.Tab, KeyModifiers.Control);
            Assert.AreEqual(1, model.Selected);
            ui.Window.Press(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
            ui.Window.Press(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
            Assert.AreEqual(2, model.Selected, "wraps backwards");
            ui.Window.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
            Assert.AreEqual(2, model.Closed);
            Finish(ui);

            Node close = Find<StackLayout>(tabs.Headers[1], n => !ReferenceEquals(n, tabs.Headers[1]) && n.InteractionState?.Click is not null);
            Click(ui, close);
            Assert.AreEqual(1, model.Closed, "the close button asks to close its tab");
            Assert.AreEqual(2, model.Selected, "and does not select it");
        }
    }
}
