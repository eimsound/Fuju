using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>Content that fills the screen and comes back (<see cref="UI.FullScreenArea"/>): what it keeps, the window's state, the ways out.</summary>
[TestClass]
public sealed class FullScreenAreaTests
{
    private static readonly Color s_red = new(1, 0, 0, 1), s_blue = new(0, 0, 1, 1);

    private sealed class Counter : Component
    {
        private readonly Signal<int> _count = new(0);

        public int Mounts { get; private set; }

        public int Unmounts { get; private set; }

        public Node Button => Children[0];

        protected override Node Build()
        {
            Mounts++;
            return Column(Text(() => $"Count {_count.Value}")).Width(80).Height(20).Focusable().Clickable(() => _count.Value++);
        }

        protected override void OnUnmount()
        {
            Unmounts++;
            base.OnUnmount();
        }
    }

    [TestMethod]
    public void TheContentFillsTheWindowAndComesBackWithItsStateFocusAndScrolling()
    {
        var full = new Signal<bool>(false);
        var counter = new Counter();
        Node? tall = null;
        ScrollViewNode? scroll = null;
        FullScreenAreaNode? area = null;
        using var ui = Harness.Open(() => Column(
            Text("Above").Height(20),
            area = FullScreenArea(() => full.Value, v => full.Value = v,
                Column(counter, scroll = ScrollView(tall = Column().Height(2000)).Height(60)).Width(200).Height(100))));
        Node content = area!.Children[0];
        Node button = counter.Button;
        button.InteractionState!.Click!();
        button.Focus();
        scroll!.ScrollTo(0, 50);
        ui.Pump();
        Rect place = content.BoundsInWindow;

        full.Value = true;
        ui.Pump();
        Assert.IsTrue(area.IsFullScreen);
        Assert.AreEqual(WindowState.FullScreen, ui.Window.State);
        Assert.AreEqual(new Rect(0, 0, 400, 300), content.BoundsInWindow);
        Assert.AreEqual(new Size(200, 100), area.Bounds.Size, "its place keeps its size");
        Assert.AreSame(button, ui.Host.FocusedNode);
        Assert.AreEqual(50, scroll.ScrollOffset.Y);
        button.InteractionState!.Click!();
        ui.Pump();
        Assert.IsTrue(FullScreenAreaNode.Covers(ui.Root));
        Assert.IsFalse(FullScreenAreaNode.Covers(content));

        full.Value = false;
        ui.Pump();
        Assert.IsFalse(area.IsFullScreen);
        Assert.AreEqual(WindowState.Normal, ui.Window.State);
        Assert.AreEqual(place, content.BoundsInWindow);
        Assert.AreSame(button, ui.Host.FocusedNode);
        Assert.AreEqual(50, scroll.ScrollOffset.Y);
        Assert.AreEqual((1, 0), (counter.Mounts, counter.Unmounts), "it was never taken down");
        Assert.AreEqual("Count 2", ((TextNode)button.Children[0]).Content);
        Assert.IsFalse(FullScreenAreaNode.Covers(ui.Root));
    }

    [TestMethod]
    public void WhatTheContentInheritsAtItsPlaceItInheritsInFullScreenAndFollows()
    {
        var full = new Signal<bool>(false);
        var enabled = new Signal<bool>(true);
        var size = new Signal<float>(30f);
        var key = new ContextKey<string>("none");
        TextNode? text = null;
        Node? page = null;
        using var ui = Harness.Open(() => page = Column(FullScreenArea(() => full.Value, v => full.Value = v, Column(text = Text("Hello"))))
            .FontSize(() => size.Value).Foreground(s_red).Theme(Theme.Dark).Direction(LayoutDirection.RightToLeft).Provide(key, "page").Enabled(() => enabled.Value));
        float height = text!.Bounds.Height;
        full.Value = true;
        ui.Pump();
        Assert.AreEqual(height, text.Bounds.Height, "the font size");
        Assert.AreEqual(s_red, text.ResolvedColors.Foreground);
        Assert.IsTrue(text.EffectiveTheme.IsDark);
        Assert.IsTrue(text.IsRightToLeft);
        Assert.AreEqual("page", key.Get(text));
        Assert.IsTrue(text.IsEffectivelyEnabled);

        size.Value = 60f;
        enabled.Value = false;
        page!.Foreground(s_blue);
        ui.Pump();
        Assert.IsGreaterThan(height, text.Bounds.Height);
        Assert.IsFalse(text.IsEffectivelyEnabled);
        Assert.AreEqual(s_blue, text.ResolvedColors.Foreground);
    }

    [TestMethod]
    public void EscapeAndTheSystemsOwnWayOutLeaveIt()
    {
        var full = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(FullScreenArea(() => full.Value, v => full.Value = v, Text("Picture"))));
        ui.Pump();
        Assert.AreEqual(WindowState.FullScreen, ui.Window.State, "full screen from the start");

        ui.Window.KeyDown(NamedKey.Escape);
        ui.Pump();
        Assert.IsFalse(full.Value);
        Assert.AreEqual(WindowState.Normal, ui.Window.State);

        full.Value = true;
        ui.Pump();
        ui.Window.UserSetsState(WindowState.Minimized);
        ui.Pump();
        Assert.IsTrue(full.Value, "minimising is not leaving");
        ui.Window.UserSetsState(WindowState.FullScreen);
        ui.Window.UserSetsState(WindowState.Maximized);
        ui.Pump();
        Assert.IsFalse(full.Value);
        Assert.AreEqual(WindowState.Maximized, ui.Window.State, "as the system left it");
    }

    [TestMethod]
    [DataRow(WindowState.Maximized)]
    [DataRow(WindowState.FullScreen)]
    public void TheWindowGoesBackToTheStateItHad(WindowState before)
    {
        var full = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(FullScreenArea(() => full.Value, v => full.Value = v, Text("Picture"))));
        ui.Host.AppWindow.State = before;
        full.Value = true;
        ui.Pump();
        Assert.AreEqual(WindowState.FullScreen, ui.Window.State);
        full.Value = false;
        ui.Pump();
        Assert.AreEqual(before, ui.Window.State);
    }

    [TestMethod]
    public void WhereTheWindowCannotBeFullScreenTheContentStillFillsIt()
    {
        var full = new Signal<bool>(false);
        FullScreenAreaNode? area = null;
        using var ui = Harness.Open(() => Column(area = FullScreenArea(() => full.Value, v => full.Value = v, Text("Picture"))));
        ui.Window.AllowsFullScreen = false;
        full.Value = true;
        ui.Pump();
        Assert.IsTrue(full.Value);
        Assert.IsTrue(area!.IsFullScreen);
        Assert.AreEqual(WindowState.Normal, ui.Host.AppWindow.State);
        ui.Window.KeyDown(NamedKey.Escape);
        ui.Pump();
        Assert.IsFalse(area.IsFullScreen);
    }

    [TestMethod]
    public void RemovingTheAreaRestoresTheWindowAndTellsTheApplication()
    {
        var full = new Signal<bool>(false);
        var shown = new Signal<bool>(true);
        var counter = new Counter();
        using var ui = Harness.Open(() => Column(
            Show(() => shown.Value, () => FullScreenArea(() => full.Value, v => full.Value = v, counter))));
        full.Value = true;
        ui.Pump();
        counter.Button.Focus();
        shown.Value = false;
        ui.Pump();
        Assert.AreEqual(1, counter.Unmounts);
        Assert.IsFalse(counter.IsMounted);
        Assert.IsNull(ui.Host.FocusedNode);
        Assert.AreEqual(0, ui.Host.OverlayRoots.Length);
        Assert.AreEqual(WindowState.Normal, ui.Window.State);
        Assert.IsFalse(full.Value);
    }

    [TestMethod]
    public void ClosingTheWindowInFullScreenTakesTheContentDownOnce()
    {
        var counter = new Counter();
        using var ui = Harness.Open(() => Column(FullScreenArea(() => true, _ => { }, counter)));
        ui.Host.Close();
        Assert.AreEqual(1, counter.Unmounts);
        Assert.IsFalse(counter.IsMounted);
    }

    [TestMethod]
    public void FocusOutsideIsGivenUpTabStaysInsideAndFocusComesBack()
    {
        var full = new Signal<bool>(false);
        Node? outside = null, first = null, second = null;
        using var ui = Harness.Open(() => Column(
            outside = Column().Width(10).Height(10).Focusable(),
            FullScreenArea(() => full.Value, v => full.Value = v,
                Column(first = Column().Width(10).Height(10).Focusable(), second = Column().Width(10).Height(10).Focusable()))));
        outside!.Focus();
        full.Value = true;
        ui.Pump();
        Assert.IsNull(ui.Host.FocusedNode);
        ui.Window.KeyDown(NamedKey.Tab);
        Assert.AreSame(first, ui.Host.FocusedNode);
        ui.Window.KeyDown(NamedKey.Tab);
        Assert.AreSame(second, ui.Host.FocusedNode);
        ui.Window.KeyDown(NamedKey.Tab);
        Assert.AreSame(first, ui.Host.FocusedNode);
        ui.Host.Input.ClearFocus();
        full.Value = false;
        ui.Pump();
        Assert.AreSame(outside, ui.Host.FocusedNode);
    }

    [TestMethod]
    public void AreasStackAndWhatIsShownOverThePageStaysAboveThem()
    {
        var one = new Signal<bool>(false);
        var two = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            FullScreenArea(() => one.Value, v => one.Value = v,
                Column(Text("Outer"), FullScreenArea(() => two.Value, v => two.Value = v, Text("Inner"))))));
        Node toast = Column().Width(10).Height(10);
        ui.Host.ShowOverlay(toast, modal: false);
        one.Value = true;
        ui.Pump();
        two.Value = true;
        ui.Pump();
        Assert.AreSame(toast, ui.Host.OverlayRoots[2]);

        Node dialog = Column();
        ui.Host.ShowOverlay(dialog, modal: true);
        ui.Window.KeyDown(NamedKey.Escape);
        ui.Pump();
        Assert.IsTrue(two.Value, "something modal above keeps Escape to itself");
        ui.Host.RemoveOverlay(dialog);

        ui.Window.KeyDown(NamedKey.Escape);
        ui.Pump();
        Assert.AreEqual((true, false), (one.Value, two.Value));
        Assert.AreEqual(WindowState.FullScreen, ui.Window.State);
        ui.Window.KeyDown(NamedKey.Escape);
        ui.Pump();
        Assert.IsFalse(one.Value);
        Assert.AreEqual(WindowState.Normal, ui.Window.State);
    }

    [TestMethod]
    public void InAPopupItDoesNothingAndSaysSo()
    {
        var full = new Signal<bool>(false);
        FullScreenAreaNode? area = null;
        using var ui = Harness.Open(() => Column(ShowPopup(() => true,
            () => area = FullScreenArea(() => full.Value, v => full.Value = v, Text("Picture").Width(20).Height(20)))));
        full.Value = true;
        ui.Pump();
        Assert.IsFalse(area!.IsFullScreen);
        Assert.IsFalse(full.Value);
        Assert.AreEqual(WindowState.Normal, ui.Window.State);
    }

    [TestMethod]
    public void AssistiveTechnologiesFindTheSameElementsAndNothingBehind()
    {
        var full = new Signal<bool>(false);
        using var ui = UITest.Mount(() => Column(Button("Behind", () => { }),
            FullScreenArea(() => full.Value, v => full.Value = v, Column(Button("Inside", () => { })))), new Size(400, 300));
        AccessibleElement inside = ui.FindAccessible(SemanticRole.Button, "Inside");
        full.Value = true;
        ui.RunUntilIdle();
        Assert.AreEqual(inside.Id, ui.FindAccessible(SemanticRole.Button, "Inside").Id);
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Name == "Behind"));
        full.Value = false;
        ui.RunUntilIdle();
        Assert.AreEqual(inside.Id, ui.FindAccessible(SemanticRole.Button, "Inside").Id);
        _ = ui.FindAccessible(SemanticRole.Button, "Behind");
    }

    [TestMethod]
    public void APressInTheContentDoesNotLeaveItsPlacePressedOrHovered()
    {
        var full = new Signal<bool>(false);
        Node? place = null, content = null;
        using var ui = Harness.Open(() => place = Column(
            FullScreenArea(() => full.Value, v => full.Value = v, content = Column().Width(100).Height(50).Clickable(() => { }))).Hover(s => s.Background(s_red)));
        ui.Window.Move(new Point(10, 10));
        ui.Window.Down(new Point(10, 10));
        Assert.IsTrue(place!.InteractionState!.IsHovered);
        full.Value = true;
        ui.Pump();
        Assert.IsFalse(place.InteractionState!.IsHovered);
        Assert.IsFalse(content!.InteractionState!.IsPressed);
        Assert.IsTrue(content.InteractionState!.IsHovered, "found again where it is now");
    }
}
