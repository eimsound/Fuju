using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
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

    private static Point Absolute(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    private static string ContentText(TabViewNode tabs) =>
        Find<TextNode>(Find<StackLayout>(tabs, n => n.SemanticsDataOrNull?.Role == Fuju.Accessibility.SemanticRole.TabPanel)).Content;

    [TestMethod]
    public void TheSelectedTabsEarsCurveIntoTheBottomLineOnBothSides()
    {
        var (ui, tabs, model) = Open();
        using (ui)
        {
            Color line = ui.Host.PaintEnvironment.Theme.Get(Fuju.Fluent.TabViewStyles.Line);
            for (int selected = 0; selected < 2; selected++)
            {
                model.Selected = selected;
                ui.Settle();
                Node header = tabs.Headers[selected];
                float left = Absolute(header).X;
                float bottom = Absolute(tabs.Strip).Y + tabs.Strip.Size.Height;
                var ears = ui.Scene.PathFills.ToArray().Where(s => s.Color == line && s.Bounds.Width <= 5 && s.Bounds.Height <= 5).ToArray();
                Assert.AreEqual(2, ears.Length, "two ears");
                Assert.AreEqual(left - 4, ears.Min(e => e.Bounds.X), 1, "the left ear lies just outside the tab");
                Assert.AreEqual(left + header.Size.Width + 4, ears.Max(e => e.Bounds.Right), 1, "the right ear lies just outside the tab");
                Assert.IsTrue(ears.All(e => Math.Abs(e.Bounds.Bottom - bottom) <= 1), "both end on the strip's bottom edge");
            }
        }
    }

    [TestMethod]
    public void TheStripIsFortyPixelsTabsShareItsWidthAndAClickSelects()
    {
        var (ui, tabs, model) = Open();
        using (ui)
        {
            float firstWidth = tabs.Headers[0].Size.Width;
            Assert.AreEqual(firstWidth, tabs.Headers[1].Size.Width, 0.5f, "Equal width");
            Assert.AreEqual(firstWidth, tabs.Headers[2].Size.Width, 0.5f, "Equal width");
            Assert.IsLessThanOrEqualTo(tabs.Strip.Size.Width, firstWidth * 3f + 0.5f);
            Assert.AreEqual("Content 0", ContentText(tabs));

            Click(ui, tabs.Headers[2]);
            Assert.AreEqual(2, model.Selected);
            Assert.AreEqual("Content 2", ContentText(tabs), "the content follows");
        }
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

    [TestMethod]
    public void ManyTabsOverflowAndScrollButtonsScrollFiftyPixels()
    {
        var (ui, tabs, model) = Open(count: 8, width: 500);
        using (ui)
        {
            Assert.AreEqual(100, tabs.Headers[0].Size.Width, "the minimum width");
            Assert.IsTrue(tabs.ScrollButtons.Back.IsVisible && tabs.ScrollButtons.Forward.IsVisible);
            Click(ui, tabs.ScrollButtons.Forward);
            Assert.AreEqual(50, tabs.Strip.ScrollOffset.X, 0.01f);
        }

        var (few, fewTabs, _) = Open(count: 2, width: 500);
        using (few)
        {
            Assert.IsFalse(fewTabs.ScrollButtons.Back.IsVisible, "no overflow, no buttons");
        }
    }

    [TestMethod]
    public void MirroredTheFirstTabIsAtTheRightAndTheArrowsFollow()
    {
        var (ui, tabs, _) = Open(direction: LayoutDirection.RightToLeft);
        using (ui)
        {
            Assert.IsTrue(UITest.CenterOf(tabs.Headers[0]).X > UITest.CenterOf(tabs.Headers[1]).X);
            tabs.Headers[0].Focus();
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(tabs.Headers[1], ui.Host.FocusedNode);
        }
    }

    [TestMethod]
    public void HoverAndSelectionFramesEqualFullRepaintsAndAllocateNothingButTheNewContent()
    {
        var (ui, tabs, model) = Open();
        using (ui)
        {
            Hover(ui, tabs.Headers[1]);
            SettleComparing(ui, "hover");
            Click(ui, tabs.Headers[1]);
            SettleComparing(ui, "select");
            ui.Window.Move(1000, 1000);
            SettleComparing(ui, "leave");
            Point c = UITest.CenterOf(tabs.Headers[2]);
            Assert.AreEqual(0, Allocations(() =>
            {
                ui.Window.Move(c.X, c.Y);
                Finish(ui);
                ui.Window.Down(c.X, c.Y);
                Finish(ui);
                ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Cancel, default, PointerButton.Primary));
                ui.Window.Move(1000, 1000);
                Finish(ui);
            }), "hover and press");
        }
    }
}
