using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>Popups on the fake platform: opening and closing with state, placement, light dismissal, keyboard routing, nesting.</summary>
[TestClass]
public sealed class PopupTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Ui : IDisposable
    {
        public Ui(Func<PopupOptions>? options = null, Func<Node>? content = null, float scale = 1)
        {
            Harness = Harness.Open(() =>
            {
                Anchor = Column().Width(80).Height(30);
                Behind = Column().Width(200).Height(100).Clickable(() => BehindClicks++);
                PopupOptions o = options?.Invoke() ?? new PopupOptions();
                o = new PopupOptions
                {
                    Direction = o.Direction, Align = o.Align, Gap = o.Gap, Margin = o.Margin, Adjustments = o.Adjustments,
                    MaxSize = o.MaxSize, LightDismiss = o.LightDismiss, AnchorRect = o.AnchorRect, Opaque = o.Opaque,
                    Anchor = o.Anchor ?? Anchor, Dismissed = () => { Dismissals++; Open.Value = false; },
                };
                Popup = ShowPopup(() => Open.Value, content ?? (() => Content = Column(Text("Menu item")).Width(120).Height(60).Focusable()), o);
                return Column(Column(Anchor).Padding(10), Behind, Popup);
            }, 400, 300, scale);
        }

        public Harness Harness { get; }

        public Signal<bool> Open { get; } = new(false);

        public Node Anchor { get; private set; } = null!;

        public Node Behind { get; private set; } = null!;

        public Node? Content { get; private set; }

        public PopupNode Popup { get; private set; } = null!;

        public int BehindClicks;

        public int Dismissals;

        public TestWindow Window => Harness.Window;

        public TestPopup? Surface => Window.Popups.Count > 0 ? Window.Popups[^1] : null;

        public void Show()
        {
            Open.Value = true;
            Harness.Pump();
        }

        public void Dispose() => Harness.Dispose();
    }

    // ---- Placement rule ----

    private static readonly Rect Work = new(0, 0, 1000, 800);

    [TestMethod]
    public void APopupGoesBelowItsAnchorAlignedAsAsked()
    {
        Rect anchor = new(100, 100, 80, 30);
        PopupPlacement below = PopupPositioner.Place(new PopupRequest(default, new Size(120, 60)) { Gap = 4 }, anchor, Work, 1);
        Assert.AreEqual(new Rect(100, 134, 120, 60), below.Bounds);
        Assert.AreEqual(PopupSide.Below, below.Side);

        PopupPlacement centred = PopupPositioner.Place(new PopupRequest(default, new Size(120, 60), PopupSide.Below, PopupAlignment.Center), anchor, Work, 1);
        Assert.AreEqual(80f, centred.Bounds.X);
        PopupPlacement trailing = PopupPositioner.Place(new PopupRequest(default, new Size(120, 60), PopupSide.Right, PopupAlignment.Trailing), anchor, Work, 1);
        Assert.AreEqual(new Rect(180, 70, 120, 60), trailing.Bounds);
    }

    [TestMethod]
    public void APopupFlipsWhenTheOtherSideHasMoreRoom()
    {
        Rect anchor = new(100, 740, 80, 30);
        PopupPlacement placed = PopupPositioner.Place(new PopupRequest(default, new Size(120, 60)), anchor, Work, 1);
        Assert.AreEqual(PopupSide.Above, placed.Side);
        Assert.AreEqual(680f, placed.Bounds.Y);

        // Without permission to flip it slides up over the anchor instead.
        PopupPlacement slid = PopupPositioner.Place(new PopupRequest(default, new Size(120, 60)) { Adjustments = PopupAdjustments.Slide }, anchor, Work, 1);
        Assert.AreEqual(PopupSide.Below, slid.Side);
        Assert.AreEqual(740f, slid.Bounds.Y);

        // A submenu at the right edge opens to the left.
        PopupPlacement submenu = PopupPositioner.Place(new PopupRequest(default, new Size(150, 60), PopupSide.Right), new Rect(900, 100, 90, 30), Work, 1);
        Assert.AreEqual(PopupSide.Left, submenu.Side);
        Assert.AreEqual(750f, submenu.Bounds.X);
    }

    [TestMethod]
    public void APopupSlidesIntoTheWorkAreaAndShrinksToIt()
    {
        PopupPlacement slid = PopupPositioner.Place(new PopupRequest(default, new Size(200, 60)), new Rect(950, 100, 40, 20), Work, 1);
        Assert.AreEqual(800f, slid.Bounds.X);
        PopupPlacement big = PopupPositioner.Place(new PopupRequest(default, new Size(1200, 2000)), new Rect(10, 10, 40, 20), Work, 1);
        Assert.AreEqual(new Rect(0, 0, 1000, 800), big.Bounds);
        PopupPlacement unconstrained = PopupPositioner.Place(new PopupRequest(default, new Size(200, 60)) { Adjustments = PopupAdjustments.None }, new Rect(950, 100, 40, 20), Work, 1);
        Assert.AreEqual(950f, unconstrained.Bounds.X);
    }

    [TestMethod]
    public void SizesAndGapsAreConvertedAtTheTargetScreensScale()
    {
        Rect anchor = new(200, 200, 160, 60);
        PopupPlacement placed = PopupPositioner.Place(new PopupRequest(default, new Size(120, 60)) { Gap = 4 }, anchor, new Rect(0, 0, 2000, 1600), 2);
        Assert.AreEqual(new Rect(200, 268, 240, 120), placed.Bounds);
    }

    // ---- Opening and closing ----

    [TestMethod]
    public void APopupOpensWhileItsConditionHoldsAndIsShownWithItsFirstFrame()
    {
        using var ui = new Ui(() => new PopupOptions { Gap = 4, Margin = 8 });
        Assert.IsNull(ui.Surface);
        Assert.IsFalse(ui.Popup.IsOpen);

        ui.Show();
        TestPopup popup = ui.Surface!;
        Assert.IsTrue(ui.Popup.IsOpen);
        Assert.IsTrue(popup.IsShown);
        Assert.AreEqual(new Rect(10, 10, 80, 30), popup.Request.Anchor, "the anchor in the window's coordinates");
        Assert.AreEqual(new Size(120, 60), popup.Request.Size, "the content's measured size");
        Assert.AreEqual(new Size(136, 76), popup.Size, "the surface is the content and the margin");
        Assert.AreEqual(new Rect(10, 44, 120, 60), popup.Placement.Bounds);
        Assert.AreEqual(new Point(8, 8), ui.Content!.Position, "the content is laid out inside the margin");
        Assert.IsFalse(popup.Request.Opaque);
        Assert.IsTrue(popup.Request.LightDismiss, "a light-dismissed popup says so to the platform, which may grab for it");
        Assert.AreEqual(Color.Transparent, popup.TestRenderer.LastClear, "a transparent surface is cleared to transparent");
        Assert.IsTrue(ui.Window.IsFocused, "the window keeps the focus");
        Assert.IsFalse(popup.IsFocused);

        ui.Open.Value = false;
        ui.Harness.Pump();
        Assert.IsNull(ui.Surface);
        Assert.IsTrue(popup.IsClosed);
        Assert.IsFalse(ui.Content!.IsMounted, "the content was torn down");
        Assert.AreEqual(0, ui.Dismissals);
    }

    [TestMethod]
    public void APopupFollowsItsAnchorAndItsContentsSize()
    {
        Signal<float> width = new(120);
        using var ui = new Ui(content: () => Column(Text("x")).Width(() => width.Value).Height(60));
        ui.Show();
        TestPopup popup = ui.Surface!;
        int placements = popup.Placements;
        Assert.AreEqual(120f, popup.Size.Width);

        width.Value = 180;
        ui.Harness.Pump();
        Assert.AreEqual(180f, popup.Size.Width);
        Assert.AreEqual(placements + 1, popup.Placements);

        ui.Anchor.Parent!.Padding(40);
        ui.Harness.Pump();
        Assert.AreEqual(new Rect(40, 40, 80, 30), popup.Request.Anchor);
        Assert.AreEqual(new Rect(40, 70, 180, 60), popup.Placement.Bounds);
    }

    [TestMethod]
    public void APopupAnchoredToARectangleMovesWithIt()
    {
        Signal<Rect> at = new(new Rect(50, 50, 0, 0));
        using var ui = new Ui(() => new PopupOptions { AnchorRect = () => at.Value });
        ui.Show();
        Assert.AreEqual(new Rect(50, 50, 120, 60), ui.Surface!.Placement.Bounds);
        at.Value = new Rect(60, 200, 0, 0);
        ui.Harness.Pump();
        Assert.AreEqual(new Rect(60, 200, 120, 60), ui.Surface!.Placement.Bounds);
    }

    [TestMethod]
    public void APopupClosesWithTheScopeThatDeclaredIt()
    {
        Signal<bool> section = new(true);
        Signal<bool> open = new(true);
        Node? content = null;
        using var ui = Harness.Open(() => Column(Show(() => section.Value, () => Column(
            Column().Width(10).Height(10),
            ShowPopup(() => open.Value, () => content = Text("in popup"))))));
        Assert.AreEqual(1, ui.Window.Popups.Count);
        section.Value = false;
        ui.Pump();
        Assert.AreEqual(0, ui.Window.Popups.Count);
        Assert.IsFalse(content!.IsMounted);
    }

    [TestMethod]
    public void HidingTheWindowClosesItsPopupsAndOpensThemAgainOnlyOnceItShows()
    {
        using var ui = new Ui();
        ui.Show();
        Assert.AreEqual(1, ui.Window.Popups.Count);
        ui.Harness.Host.AppWindow.Hide();
        ui.Harness.Pump();
        Assert.AreEqual(0, ui.Window.Popups.Count, "a hidden window's popups close");
        Assert.AreEqual(1, ui.Dismissals, "a light-dismissed popup as if the user had dismissed it");
        Assert.IsFalse(ui.Open.Value);

        using var tip = new Ui(() => new PopupOptions { LightDismiss = false });
        tip.Show();
        tip.Harness.Host.AppWindow.Hide();
        tip.Harness.Pump();
        Assert.AreEqual(0, tip.Window.Popups.Count);
        Assert.AreEqual(0, tip.Dismissals, "a popup that is not light-dismissed just closes");
        Assert.IsTrue(tip.Open.Value);
        tip.Harness.Host.AppWindow.Show();
        tip.Harness.Pump();
        Assert.AreEqual(1, tip.Window.Popups.Count, "its condition still holds: it opens again once the window shows");
    }

    [TestMethod]
    public void ClosingTheWindowClosesItsPopupsFirst()
    {
        using var ui = new Ui();
        ui.Show();
        TestPopup popup = ui.Surface!;
        List<string> order = [];
        ui.Popup.Popup!.Closed += _ => order.Add("popup");
        ui.Harness.Host.Closed += _ => order.Add("window");
        ui.Harness.Host.Close();
        CollectionAssert.AreEqual(new[] { "popup", "window" }, order);
        Assert.IsTrue(popup.IsClosed);
    }

    [TestMethod]
    public void WithoutPopupsOnThePlatformNothingOpens()
    {
        using var ui = new Ui();
        ui.Harness.Platform.SupportsPopups = false;
        ui.Show();
        Assert.IsFalse(ui.Popup.IsOpen);
        Assert.AreEqual(1, ui.Harness.Platform.Windows.Count);
    }

    // ---- Light dismissal ----

    [TestMethod]
    public void APressInTheWindowDismissesThePopupAndDoesNothingElse()
    {
        using var ui = new Ui();
        ui.Show();
        Point behind = UITest.CenterOf(ui.Behind);
        ui.Window.Click(behind.X, behind.Y);
        ui.Harness.Pump();
        Assert.IsNull(ui.Surface);
        Assert.AreEqual(1, ui.Dismissals);
        Assert.IsFalse(ui.Open.Value, "the application's state was told");
        Assert.AreEqual(0, ui.BehindClicks, "the press that dismissed was not a click");

        ui.Window.Click(behind.X, behind.Y);
        Assert.AreEqual(1, ui.BehindClicks, "the next one is");
    }

    [TestMethod]
    public void APressInThePopupsMarginDismissesIt()
    {
        using var ui = new Ui(() => new PopupOptions { Margin = 10 });
        ui.Show();
        ui.Surface!.Down(3, 3);
        ui.Harness.Pump();
        Assert.IsNull(ui.Surface);
        Assert.AreEqual(1, ui.Dismissals);
    }

    [TestMethod]
    public void ADismissedPopupStaysClosedUntilItsConditionHoldsAgain()
    {
        using var ui = new Ui();
        ui.Show();
        ui.Open.Value = true; // Already true: nothing changes.
        PopupNode node = ui.Popup;
        ui.Window.SetFocused(false);
        ui.Harness.Pump();
        Assert.IsFalse(node.IsOpen);
        Assert.AreEqual(1, ui.Dismissals);
        ui.Window.SetFocused(true);
        ui.Show();
        Assert.IsTrue(node.IsOpen);
    }

    [TestMethod]
    public void EscapeAndLosingFocusDismissButNotAPopupThatIsNotLightDismissed()
    {
        using (var ui = new Ui())
        {
            ui.Show();
            Assert.IsTrue(ui.Window.KeyDown(Key.FromNamed(NamedKey.Escape)), "the unhandled Escape was used");
            ui.Harness.Pump();
            Assert.IsNull(ui.Surface);
        }

        using (var ui = new Ui())
        {
            ui.Show();
            ui.Window.SetFocused(false);
            ui.Harness.Pump();
            Assert.IsNull(ui.Surface);
        }

        using (var ui = new Ui(() => new PopupOptions { LightDismiss = false }))
        {
            ui.Show();
            Assert.IsFalse(ui.Surface!.Request.LightDismiss, "the platform must not grab for it");
            ui.Window.SetFocused(false);
            Assert.IsFalse(ui.Window.KeyDown(Key.FromNamed(NamedKey.Escape)));
            Point behind = UITest.CenterOf(ui.Behind);
            ui.Window.Click(behind.X, behind.Y);
            ui.Harness.Pump();
            Assert.IsNotNull(ui.Surface);
            Assert.AreEqual(1, ui.BehindClicks);
        }
    }

    [TestMethod]
    public void TheSystemsDismissalIsADismissal()
    {
        using var ui = new Ui();
        ui.Show();
        ui.Surface!.SystemDismiss();
        ui.Harness.Pump();
        Assert.IsNull(ui.Surface);
        Assert.AreEqual(1, ui.Dismissals);
    }

    // ---- Keyboard ----

    [TestMethod]
    public void TheWindowsKeysAndTextGoToThePopup()
    {
        List<string> popupKeys = [];
        List<string> windowKeys = [];
        Signal<bool> open = new(false);
        Node? item = null;
        using var ui = Harness.Open(() => Column(
            Column().Width(10).Height(10).Focusable().OnKeyDown(e => windowKeys.Add(char.ConvertFromUtf32(e.Key.CodePoint))),
            ShowPopup(() => open.Value, () => item = Column(Text("item")).Focusable().OnKeyDown(e =>
            {
                popupKeys.Add(char.ConvertFromUtf32(e.Key.CodePoint));
                e.Handled = e.Key == Key.FromCodePoint('a');
            }))));
        ui.Root.Children[0].Focus();
        open.Value = true;
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts[0];
        Assert.IsTrue(item!.Focus());
        Assert.AreSame(item, popup.FocusedNode);
        Assert.IsTrue(popup.IsFocused, "the popup's nodes show focus while the window has it");

        Assert.IsTrue(ui.Window.KeyDown(Key.FromCodePoint('a')));
        Assert.IsFalse(ui.Window.KeyDown(Key.FromCodePoint('b')), "unhandled in the popup, and not passed to the window");
        CollectionAssert.AreEqual(new[] { "a", "b" }, popupKeys);
        Assert.AreEqual(0, windowKeys.Count);
    }

    [TestMethod]
    public void APopupThatDoesNotTakeTheKeyboardLeavesItToTheWindow()
    {
        List<string> windowKeys = [];
        Signal<bool> open = new(false);
        int dismissed = 0;
        using var ui = Harness.Open(() => Column(
            Column().Width(10).Height(10).Focusable().OnKeyDown(e => windowKeys.Add(char.ConvertFromUtf32(e.Key.IsCharacter ? e.Key.CodePoint : '?'))),
            ShowPopup(() => open.Value, () => Text("tip"), new PopupOptions { TakesKeyboard = false, Dismissed = () => { dismissed++; open.Value = false; } })));
        ui.Root.Children[0].Focus();
        open.Value = true;
        ui.Pump();
        Assert.AreEqual(1, ui.Host.OpenPopupHosts.Count);

        ui.Window.KeyDown(Key.FromCodePoint('a'));
        CollectionAssert.AreEqual(new[] { "a" }, windowKeys, "the window's focused node still gets the keys");
        Assert.IsTrue(ui.Window.KeyDown(Key.FromNamed(NamedKey.Escape)), "an Escape the window leaves dismisses it");
        ui.Pump();
        Assert.AreEqual(1, dismissed);
        Assert.AreEqual(0, ui.Host.OpenPopupHosts.Count);
    }

    [TestMethod]
    public void APopupThePlatformCannotOpenIsNotTriedAgainUntilItsConditionHoldsAgain()
    {
        using var ui = new Ui();
        ui.Harness.Platform.SupportsPopups = false;
        ui.Show();
        Assert.IsTrue(ui.Popup.IsUnavailable);
        ui.Harness.Host.InvalidatePaint();
        ui.Harness.Pump();
        Assert.IsTrue(ui.Popup.IsUnavailable, "still closed, and not built again on later frames");
        ui.Open.Value = false;
        ui.Harness.Pump();
        Assert.IsFalse(ui.Popup.IsUnavailable);
        ui.Harness.Platform.SupportsPopups = true;
        ui.Show();
        Assert.IsTrue(ui.Popup.IsOpen);
    }

    [TestMethod]
    public void TheNodeKnowsWhereThePopupWentAndOnWhichSide()
    {
        using var ui = new Ui();
        int reads = 0;
        PopupSide seen = default;
        Effect effect = Effect.Start(() =>
        {
            seen = ui.Popup.Side;
            reads++;
        });
        ui.Window.Origin = new Point(100, 1000); // Near the bottom of the 1080-pixel screen: the popup flips.
        ui.Show();
        Assert.AreEqual(PopupSide.Above, ui.Popup.Side);
        Assert.AreEqual(ui.Surface!.Placement.Bounds, ui.Popup.Placement);
        Reactive.Flush();
        Assert.AreEqual(PopupSide.Above, seen, "tracked");
        Assert.IsTrue(reads >= 2);
        effect.Dispose();
    }

    // ---- Nesting ----

    [TestMethod]
    public void NestedPopupsRouteToTheInnermostAndDismissFromTheInside()
    {
        Signal<bool> menu = new(true), submenu = new(true);
        int menuDismissed = 0, submenuDismissed = 0;
        Node? menuItem = null;
        using var ui = Harness.Open(() => Column(
            Column().Width(100).Height(30),
            ShowPopup(() => menu.Value, () => Column(
                menuItem = Column(Text("More")).Width(100).Height(30),
                ShowPopup(() => submenu.Value, () => Column(Text("Sub")).Width(100).Height(30),
                    new PopupOptions { Direction = PopupDirection.End, Dismissed = () => { submenuDismissed++; submenu.Value = false; } })),
                new PopupOptions { Dismissed = () => { menuDismissed++; menu.Value = false; } })));
        ui.Pump();
        WindowHost menuHost = ui.Host.OpenPopupHosts[0];
        Assert.AreEqual(1, menuHost.OpenPopupHosts.Count, "the submenu opened from the menu");
        WindowHost submenuHost = menuHost.OpenPopupHosts[0];
        Assert.AreSame(menuHost, submenuHost.Owner);
        TestPopup menuSurface = ui.Window.Popups[0];
        TestPopup submenuSurface = menuSurface.Popups[0];
        Assert.AreEqual(PopupSide.Right, submenuSurface.Placement.Side);

        // Escape dismisses the innermost only.
        Assert.IsTrue(ui.Window.KeyDown(Key.FromNamed(NamedKey.Escape)));
        ui.Pump();
        Assert.AreEqual(1, submenuDismissed);
        Assert.AreEqual(0, menuDismissed);
        Assert.IsTrue(menuHost.OpenPopupHosts.Count == 0);

        // A press in the menu dismisses the submenu, not the menu; a press in the window dismisses both, inner first.
        submenu.Value = true;
        ui.Pump();
        Point inMenu = UITest.CenterOf(menuItem!);
        menuSurface.Down(inMenu.X, inMenu.Y);
        menuSurface.Up(inMenu.X, inMenu.Y);
        ui.Pump();
        Assert.AreEqual(2, submenuDismissed);
        Assert.AreEqual(0, menuDismissed);

        submenu.Value = true;
        ui.Pump();
        List<string> order = [];
        ui.Host.OpenPopupHosts[0].Closed += _ => order.Add("menu");
        ui.Host.OpenPopupHosts[0].OpenPopupHosts[0].Closed += _ => order.Add("submenu");
        ui.Window.Click(50, 280);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "submenu", "menu" }, order);
        Assert.AreEqual(1, menuDismissed);
        Assert.AreEqual(0, ui.Window.Popups.Count);
    }

    [TestMethod]
    public void FramesOfAWindowAndItsOpenPopupAllocateNothing()
    {
        using var ui = new Ui(content: () => Column(Button("Item", () => { })).Width(120));
        ui.Show();
        TestPopup popup = ui.Surface!;
        Point item = UITest.CenterOf(popup.Size.Width > 0 ? ui.Popup.Popup!.Root!.Children[0] : ui.Anchor);
        long bytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
            {
                popup.Move(item.X, item.Y); // Hover repaints the popup.
                ui.Harness.Settle();
                popup.Move(1, 1);
                ui.Harness.Settle();
                ui.Window.Move(390, 290); // And the window, which checks its popups' anchors.
                ui.Window.Events.OnFrame(TimeSpan.FromSeconds(i));
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes);
    }

    // ---- Theme, direction and scale ----

    [TestMethod]
    public void APopupTakesTheThemeWhereItIsDeclaredAndFollowsChanges()
    {
        Signal<bool> open = new(true);
        using var ui = Harness.Open(() => Column(Column(
            Column().Width(10).Height(10),
            ShowPopup(() => open.Value, () => Text("dark"))).Theme(ThemeVariant.Dark)));
        WindowHost popup = ui.Host.OpenPopupHosts[0];
        Assert.AreEqual(ThemeVariant.Light, ui.Host.Theme.Variant);
        Assert.AreEqual(ThemeVariant.Dark, popup.Theme.Variant);

        Color accent = Color.Rgb(200, 30, 30);
        AppTheme.Accent = accent;
        ui.Pump();
        Assert.AreNotSame(Theme.Dark, popup.Theme, "the owner's accent reached the popup");
        Assert.AreEqual(ThemeVariant.Dark, popup.Theme.Variant);
    }

    [TestMethod]
    public void StartAndEndFollowTheAnchorsDirection()
    {
        using var ui = new Ui(() => new PopupOptions { Direction = PopupDirection.End, Align = PopupAlign.Start });
        ui.Harness.Host.Direction = LayoutDirection.RightToLeft;
        ui.Show();
        Assert.AreEqual(PopupSide.Left, ui.Surface!.Request.Side);
        Assert.AreEqual(LayoutDirection.RightToLeft, ui.Popup.Popup!.Direction);
    }

    [TestMethod]
    public void APopupOnAScreenWithAnotherScaleTakesThatScale()
    {
        using var ui = new Ui();
        ui.Harness.Platform.Screens.Add(new TestScreen(new Rect(0, 0, 1000, 800), new Rect(0, 0, 1000, 760), 1));
        ui.Harness.Platform.Screens.Add(new TestScreen(new Rect(1000, 0, 2000, 1600), new Rect(1000, 0, 2000, 1600), 2));
        ui.Window.Origin = new Point(960, 100); // The anchor's centre (at 10 + 40 logical) is on the second screen.
        ui.Show();
        TestPopup popup = ui.Surface!;
        Assert.AreEqual(2f, popup.Scale);
        Assert.AreEqual(new Size(120, 60), popup.Size, "the same logical size");
        Assert.AreEqual(new Rect(1000, 140, 240, 120), popup.ScreenBounds, "slid onto the second screen, in its device pixels");
        Assert.AreEqual(new PixelSize(240, 120), popup.PixelSize);
    }
}
