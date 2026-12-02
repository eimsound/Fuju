using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Overflow scroll buttons, selected-tab visibility, and live sibling drag-shifting for keyed tabs.</summary>
[TestClass]
public sealed class KeyedTabViewScrollAndDragTests
{
    [TestInitialize]
    public void Init() => Scroller.ResetLatch();

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Doc(int id, string name)
    {
        public int Id { get; } = id;

        public string Name { get; } = name;
    }

    private sealed class Model
    {
        public readonly StateList<Doc> Docs = new();
        public readonly Signal<int> Selected = new(1);
        public int Next = 100;
        public int Moves;
    }

    private static (Harness Ui, KeyedTabViewNode<Doc, int> Tabs, Model Model) Open(
        int count,
        float width = 500,
        LayoutDirection direction = LayoutDirection.LeftToRight,
        bool withAdd = false,
        int selected = 1)
    {
        var model = new Model();
        model.Selected.Value = selected;
        for (int i = 1; i <= count; i++)
            model.Docs.Add(new Doc(i, "Tab " + i));

        KeyedTabViewNode<Doc, int> tabs = null!;
        Harness ui = Harness.Open(() => tabs = TabView(
                () => model.Docs,
                d => d.Id,
                d => TabViewItem(d.Name, () => Text("Content " + d.Name), () => model.Docs.Remove(d)),
                () => model.Selected.Value,
                id => model.Selected.Value = id,
                move: (d, index) =>
                {
                    model.Moves++;
                    model.Docs.Remove(d);
                    model.Docs.Insert(index, d);
                },
                add: withAdd ? () => model.Docs.Add(new Doc(model.Next, "New " + model.Next++)) : null)
            .Direction(direction), width: width, height: 300);
        return (ui, tabs, model);
    }

    private static string[] Names(KeyedTabViewNode<Doc, int> tabs)
    {
        var names = new string[tabs.Headers.Length];
        for (int i = 0; i < names.Length; i++)
            names[i] = ((TextNode)tabs.Headers[i].Children[0]).Content;
        return names;
    }

    private static float ShiftOf(Node header) => header.StyleDataOrNull?.Current.Translation.X ?? 0f;

    [TestMethod]
    public void OverflowScrollButtonsAppearOnlyWhenTabsExceedTheStripAndDisappearWhenTheyFit()
    {
        var (ui, tabs, model) = Open(count: 3, width: 500, withAdd: true);
        using (ui)
        {
            Assert.IsFalse(tabs.ScrollButtons.Back.IsVisible);
            Assert.IsFalse(tabs.ScrollButtons.Forward.IsVisible);
            Assert.AreEqual(0f, tabs.Strip.MaxScrollOffset.X, 0.01f);

            // 5 tabs at min 100 px exceed 500 - 8 - 43 = 449 px.
            model.Docs.Add(new Doc(4, "Tab 4"));
            model.Docs.Add(new Doc(5, "Tab 5"));
            ui.Pump();
            Assert.IsTrue(tabs.ScrollButtons.Back.IsVisible);
            Assert.IsTrue(tabs.ScrollButtons.Forward.IsVisible);
            Assert.IsGreaterThan(0.5f, tabs.Strip.MaxScrollOffset.X);
            Assert.IsLessThan(tabs.AddButton!.Position.X, tabs.ScrollButtons.Forward.Position.X, "forward scroll button sits before the add button");

            // Scroll forward, then remove tabs back below overflow: offset clamps to 0 and buttons hide.
            Click(ui, tabs.ScrollButtons.Forward);
            Assert.IsGreaterThan(0f, tabs.Strip.ScrollOffset.X);
            model.Docs.RemoveAt(4);
            model.Docs.RemoveAt(3);
            ui.Pump();
            Assert.AreEqual(0f, tabs.Strip.ScrollOffset.X, 0.01f);
            Assert.AreEqual(0f, tabs.Strip.MaxScrollOffset.X, 0.01f);
            Assert.IsFalse(tabs.ScrollButtons.Back.IsVisible);
            Assert.IsFalse(tabs.ScrollButtons.Forward.IsVisible);
        }
    }

    [TestMethod]
    public void ScrollButtonsAndWheelScrollAndClampInLeftToRightAndRightToLeft()
    {
        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            var (ui, tabs, _) = Open(count: 10, width: 500, direction: direction, withAdd: true);
            using (ui)
            {
                bool rtl = direction == LayoutDirection.RightToLeft;
                Assert.IsTrue(tabs.ScrollButtons.Back.IsVisible && tabs.ScrollButtons.Forward.IsVisible);
                Assert.AreEqual(rtl, tabs.ScrollButtons.Back.Position.X > tabs.ScrollButtons.Forward.Position.X);
                Assert.AreEqual(rtl, tabs.AddButton!.Position.X < tabs.ScrollButtons.Forward.Position.X);

                // Back at start clamps to 0.
                Click(ui, tabs.ScrollButtons.Back);
                Assert.AreEqual(0f, tabs.Strip.ScrollOffset.X, 0.01f);

                // Forward scrolls 50 px per click.
                Click(ui, tabs.ScrollButtons.Forward);
                Assert.AreEqual(TabViewNode.ScrollStep, tabs.Strip.ScrollOffset.X, 0.01f);
                AssertSameAsFullRepaint(ui, direction + ": scrolled by forward button");

                Click(ui, tabs.ScrollButtons.Forward);
                Assert.AreEqual(2 * TabViewNode.ScrollStep, tabs.Strip.ScrollOffset.X, 0.01f);

                // Back returns by 50 px.
                Click(ui, tabs.ScrollButtons.Back);
                Assert.AreEqual(TabViewNode.ScrollStep, tabs.Strip.ScrollOffset.X, 0.01f);

                // Wheel over the strip scrolls horizontally and clamps at MaxScrollOffset.X.
                Point stripCenter = UITest.CenterOf(tabs.Strip);
                float wheelForward = rtl ? -2000f : 2000f;
                ui.Window.Scroll(stripCenter.X, stripCenter.Y, wheelForward, 0f);
                Finish(ui);
                Assert.AreEqual(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X, 0.01f);
                AssertSameAsFullRepaint(ui, direction + ": clamped at end");

                // Forward click at end clamps at MaxScrollOffset.X.
                Click(ui, tabs.ScrollButtons.Forward);
                Assert.AreEqual(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X, 0.01f);

                // Vertical wheel without Shift leaves horizontal offset alone; with Shift it scrolls horizontally (mirrored in RTL).
                float wheelBackY = rtl ? 40f : -40f;
                float beforeUnshifted = tabs.Strip.ScrollOffset.X;
                ui.Window.Scroll(stripCenter.X, stripCenter.Y, 0f, wheelBackY, precise: false);
                Finish(ui);
                Assert.AreEqual(beforeUnshifted, tabs.Strip.ScrollOffset.X, 0.01f);

                ui.Window.Events.OnScroll(new ScrollEvent(stripCenter, 0f, wheelBackY) { Modifiers = KeyModifiers.Shift });
                Finish(ui);
                Assert.IsLessThan(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X);
            }
        }
    }

    [TestMethod]
    public void SelectingAnOffscreenTabScrollsItIntoView()
    {
        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            var (ui, tabs, model) = Open(count: 10, width: 500, direction: direction);
            using (ui)
            {
                Assert.AreEqual(0f, tabs.Strip.ScrollOffset.X, 0.01f);

                // Select the last tab (offscreen at end).
                model.Selected.Value = 10;
                ui.Pump();
                Assert.AreEqual(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X, 0.01f, direction + ": last tab scrolled into view");
                AssertSameAsFullRepaint(ui, direction + ": selected last tab");

                // Select the first tab (now offscreen at start).
                model.Selected.Value = 1;
                ui.Pump();
                Assert.AreEqual(0f, tabs.Strip.ScrollOffset.X, 0.01f, direction + ": first tab scrolled back into view");

                // Adding a new tab and selecting it immediately scrolls it into view.
                var added = new Doc(11, "Tab 11");
                model.Docs.Add(added);
                model.Selected.Value = added.Id;
                ui.Pump();
                Assert.AreEqual(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X, 0.01f, direction + ": newly added selected tab scrolled into view");
            }
        }
    }

    [TestMethod]
    public void SelectingAnOffscreenTabOnInitialMountAndShrinkingViewportScrollsItIntoView()
    {
        // Initial selection at the last tab scrolls into view on mount.
        var (mounted, mountedTabs, _) = Open(count: 10, width: 500, selected: 10);
        using (mounted)
        {
            Assert.AreEqual(mountedTabs.Strip.MaxScrollOffset.X, mountedTabs.Strip.ScrollOffset.X, 0.01f);
        }

        // Shrinking the viewport reveals the selected tab if it would fall outside the strip.
        var (ui, tabs, _) = Open(count: 6, width: 700, selected: 6);
        using (ui)
        {
            Assert.IsFalse(tabs.ScrollButtons.Forward.IsVisible);
            Assert.AreEqual(0f, tabs.Strip.ScrollOffset.X, 0.01f);

            ui.Window.Resize(new Size(360, 300), 1);
            ui.Pump();
            Assert.IsTrue(tabs.ScrollButtons.Forward.IsVisible);
            Assert.AreEqual(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X, 0.01f, "selected tab stays in view after shrinking");
        }
    }

    [TestMethod]
    public void DraggingShiftsDisplacedNeighboursAndResetsOnDrop()
    {
        var (ui, tabs, model) = Open(count: 4, width: 800, selected: 2);
        using (ui)
        {
            float tabWidth = tabs.Headers[0].Size.Width;
            Point start = UITest.CenterOf(tabs.Headers[0]);
            Point slot1 = UITest.CenterOf(tabs.Headers[1]);
            Point slot2 = UITest.CenterOf(tabs.Headers[2]);

            ui.Window.Move(start.X, start.Y);
            ui.Window.Down(start.X, start.Y);

            // Drag into slot 1: only header 1 (also the selected tab) shifts left by tabWidth.
            ui.Window.Move(slot1.X, slot1.Y);
            Finish(ui);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[1]), 0.01f, "displaced neighbour 1 shifts left");
            Assert.AreEqual(0f, ShiftOf(tabs.Headers[2]), 0.01f, "non-displaced neighbour 2 stays put");
            Assert.AreEqual(0f, ShiftOf(tabs.Headers[3]), 0.01f);
            AssertSameAsFullRepaint(ui, "drag shifted selected neighbour");

            // Continue to slot 2: headers 1 and 2 both shift left.
            ui.Window.Move(slot2.X, slot2.Y);
            Finish(ui);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[1]), 0.01f);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[2]), 0.01f);
            Assert.AreEqual(0f, ShiftOf(tabs.Headers[3]), 0.01f);

            // Move back to slot 1: header 2 returns to zero shift.
            ui.Window.Move(slot1.X, slot1.Y);
            Finish(ui);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[1]), 0.01f);
            Assert.AreEqual(0f, ShiftOf(tabs.Headers[2]), 0.01f);

            // Advance back to slot 2 and drop: commits reorder and resets all translations to 0.
            ui.Window.Move(slot2.X, slot2.Y);
            ui.Window.Up(slot2.X, slot2.Y);
            ui.Pump();

            CollectionAssert.AreEqual(new[] { "Tab 2", "Tab 3", "Tab 1", "Tab 4" }, Names(tabs));
            Assert.AreEqual(1, model.Moves);
            for (int i = 0; i < tabs.Headers.Length; i++)
                Assert.AreEqual(0f, ShiftOf(tabs.Headers[i]), 0.01f, "header " + i + " translation reset");
            AssertSameAsFullRepaint(ui, "after drop");
        }
    }

    [TestMethod]
    public void DraggingBackwardAndInRightToLeftShiftsNeighboursInTheMirroredDirection()
    {
        // Backward drag in LTR: dragging tab 3 to slot 0 shifts tabs 0, 1, 2 right by +tabWidth.
        var (ltr, ltrTabs, _) = Open(count: 4, width: 800, selected: 1);
        using (ltr)
        {
            float tabWidth = ltrTabs.Headers[0].Size.Width;
            Point start = UITest.CenterOf(ltrTabs.Headers[3]);
            Point slot0 = UITest.CenterOf(ltrTabs.Headers[0]);

            ltr.Window.Move(start.X, start.Y);
            ltr.Window.Down(start.X, start.Y);
            ltr.Window.Move(slot0.X, slot0.Y);
            Finish(ltr);

            Assert.AreEqual(tabWidth, ShiftOf(ltrTabs.Headers[0]), 0.01f);
            Assert.AreEqual(tabWidth, ShiftOf(ltrTabs.Headers[1]), 0.01f);
            Assert.AreEqual(tabWidth, ShiftOf(ltrTabs.Headers[2]), 0.01f);

            ltr.Window.Up(slot0.X, slot0.Y);
            ltr.Pump();
            CollectionAssert.AreEqual(new[] { "Tab 4", "Tab 1", "Tab 2", "Tab 3" }, Names(ltrTabs));
            for (int i = 0; i < ltrTabs.Headers.Length; i++)
                Assert.AreEqual(0f, ShiftOf(ltrTabs.Headers[i]), 0.01f);
        }

        // RTL: dragging header 0 (rightmost) leftward onto header 2 shifts headers 1 and 2 right (+tabWidth).
        var (rtl, rtlTabs, _) = Open(count: 4, width: 800, direction: LayoutDirection.RightToLeft, selected: 1);
        using (rtl)
        {
            float tabWidth = rtlTabs.Headers[0].Size.Width;
            Point start = UITest.CenterOf(rtlTabs.Headers[0]);
            Point slot2 = UITest.CenterOf(rtlTabs.Headers[2]);

            rtl.Window.Move(start.X, start.Y);
            rtl.Window.Down(start.X, start.Y);
            rtl.Window.Move(slot2.X, slot2.Y);
            Finish(rtl);

            Assert.AreEqual(tabWidth, ShiftOf(rtlTabs.Headers[1]), 0.01f, "RTL displaced neighbour shifts right");
            Assert.AreEqual(tabWidth, ShiftOf(rtlTabs.Headers[2]), 0.01f);
            Assert.AreEqual(0f, ShiftOf(rtlTabs.Headers[3]), 0.01f);
            AssertSameAsFullRepaint(rtl, "RTL drag shifted neighbours");

            rtl.Window.Up(slot2.X, slot2.Y);
            rtl.Pump();
            CollectionAssert.AreEqual(new[] { "Tab 2", "Tab 3", "Tab 1", "Tab 4" }, Names(rtlTabs));
            for (int i = 0; i < rtlTabs.Headers.Length; i++)
                Assert.AreEqual(0f, ShiftOf(rtlTabs.Headers[i]), 0.01f);
        }
    }

    [TestMethod]
    public void CancellingDragRestoresOriginalOrderAndZeroOffsets()
    {
        var (ui, tabs, model) = Open(count: 4, width: 800, selected: 1);
        using (ui)
        {
            float tabWidth = tabs.Headers[0].Size.Width;
            Point start = UITest.CenterOf(tabs.Headers[0]);
            Point slot2 = UITest.CenterOf(tabs.Headers[2]);

            // Cancel via PointerEventKind.Cancel.
            ui.Window.Move(start.X, start.Y);
            ui.Window.Down(start.X, start.Y);
            ui.Window.Move(slot2.X, slot2.Y);
            Finish(ui);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[1]), 0.01f);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[2]), 0.01f);
            Assert.AreEqual(0.8f, tabs.Headers[0].GroupOpacity, 0.01f);

            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Cancel, default, PointerButton.Primary));
            ui.Pump();
            CollectionAssert.AreEqual(new[] { "Tab 1", "Tab 2", "Tab 3", "Tab 4" }, Names(tabs));
            Assert.AreEqual(0, model.Moves);
            Assert.AreEqual(1f, tabs.Headers[0].GroupOpacity, 0.01f);
            for (int i = 0; i < tabs.Headers.Length; i++)
                Assert.AreEqual(0f, ShiftOf(tabs.Headers[i]), 0.01f);
            AssertSameAsFullRepaint(ui, "after pointer cancel");

            // Cancel via Escape while dragging.
            ui.Window.Move(start.X, start.Y);
            ui.Window.Down(start.X, start.Y);
            ui.Window.Move(slot2.X, slot2.Y);
            Finish(ui);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[1]), 0.01f);

            ui.Window.Press(Key.FromNamed(NamedKey.Escape));
            ui.Window.Up(slot2.X, slot2.Y);
            ui.Pump();
            CollectionAssert.AreEqual(new[] { "Tab 1", "Tab 2", "Tab 3", "Tab 4" }, Names(tabs));
            Assert.AreEqual(0, model.Moves);
            Assert.AreEqual(1f, tabs.Headers[0].GroupOpacity, 0.01f);
            for (int i = 0; i < tabs.Headers.Length; i++)
                Assert.AreEqual(0f, ShiftOf(tabs.Headers[i]), 0.01f);

            // Removing the dragged tab mid-drag resets all surviving sibling offsets cleanly.
            ui.Window.Move(start.X, start.Y);
            ui.Window.Down(start.X, start.Y);
            ui.Window.Move(slot2.X, slot2.Y);
            Finish(ui);
            Assert.AreEqual(-tabWidth, ShiftOf(tabs.Headers[1]), 0.01f);
            model.Docs.RemoveAt(0);
            ui.Pump();
            ui.Window.Up(slot2.X, slot2.Y);
            ui.Pump();
            CollectionAssert.AreEqual(new[] { "Tab 2", "Tab 3", "Tab 4" }, Names(tabs));
            for (int i = 0; i < tabs.Headers.Length; i++)
                Assert.AreEqual(0f, ShiftOf(tabs.Headers[i]), 0.01f);
        }
    }

    [TestMethod]
    public void DraggingWhileScrolledAndPointerMoveAllocationsStayZero()
    {
        var (ui, tabs, _) = Open(count: 10, width: 500, selected: 1);
        using (ui)
        {
            // Scroll forward by 200 px so Tabs 3..6 are visible in the scrolled viewport.
            tabs.Strip.ScrollTo(200, 0);
            Finish(ui);

            Point from = UITest.CenterOf(tabs.Headers[2]);
            Point to = UITest.CenterOf(tabs.Headers[4]);
            ui.Window.Move(from.X, from.Y);
            ui.Window.Down(from.X, from.Y);
            ui.Window.Move(to.X, to.Y);
            Finish(ui);

            Assert.AreEqual(-100f, ShiftOf(tabs.Headers[3]), 0.01f);
            Assert.AreEqual(-100f, ShiftOf(tabs.Headers[4]), 0.01f);
            AssertSameAsFullRepaint(ui, "scrolled drag");

            // Moving within the same target slot allocates nothing once warm.
            Assert.AreEqual(0, Allocations(() =>
            {
                ui.Window.Move(to.X + 4, to.Y);
                Finish(ui);
                ui.Window.Move(to.X - 4, to.Y);
                Finish(ui);
            }), "steady drag move within slot allocates nothing");

            ui.Window.Up(to.X, to.Y);
            ui.Pump();
            Assert.AreEqual("Tab 5", ((TextNode)tabs.Headers[3].Children[0]).Content);
            Assert.AreEqual("Tab 3", ((TextNode)tabs.Headers[4].Children[0]).Content);
            for (int i = 0; i < tabs.Headers.Length; i++)
                Assert.AreEqual(0f, ShiftOf(tabs.Headers[i]), 0.01f);
        }
    }

    [TestMethod]
    public void UITestScrollButtonsAndDragWorkEndToEnd()
    {
        var docs = new StateList<Doc>();
        for (int i = 1; i <= 8; i++)
            docs.Add(new Doc(i, "Doc " + i));
        var selected = new Signal<int>(1);
        KeyedTabViewNode<Doc, int> tabs = null!;

        using UITest ui = UITest.Mount(() => tabs = TabView(
            () => docs,
            d => d.Id,
            d => TabViewItem(d.Name, () => Text("Body " + d.Name)),
            () => selected.Value,
            id => selected.Value = id,
            move: (d, index) =>
            {
                docs.Remove(d);
                docs.Insert(index, d);
            }), new Size(460, 220));

        Assert.IsTrue(tabs.ScrollButtons.Forward.IsVisible);
        ui.Click(tabs.ScrollButtons.Forward);
        ui.RunAnimations();
        Assert.AreEqual(TabViewNode.ScrollStep, tabs.Strip.ScrollOffset.X, 0.01f);

        selected.Value = 8;
        ui.RunUntilIdle();
        Assert.AreEqual(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X, 0.01f);

        selected.Value = 1;
        ui.RunUntilIdle();
        Assert.AreEqual(0f, tabs.Strip.ScrollOffset.X, 0.01f);

        ui.Drag(tabs.Headers[0], tabs.Headers[2]);
        Assert.AreEqual("Doc 2", docs[0].Name);
        Assert.AreEqual("Doc 3", docs[1].Name);
        Assert.AreEqual("Doc 1", docs[2].Name);
        for (int i = 0; i < tabs.Headers.Length; i++)
            Assert.AreEqual(0f, ShiftOf(tabs.Headers[i]), 0.01f);
    }
}
