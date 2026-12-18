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
        public Ui(Func<PopupOptions>? options = null, Func<Node>? content = null)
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
            }, 400, 300);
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

    // ---- Theme, direction and scale ----

    [TestMethod]
    public void APopupTakesTheThemeWhereItIsDeclaredAndFollowsChanges()
    {
        Signal<bool> open = new(true);
        ColumnLayout scope = null!;
        using var ui = Harness.Open(() => Column(scope = Column(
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

        scope.Theme(ThemeVariant.Light);
        ui.Pump();
        Assert.AreEqual(ThemeVariant.Light, popup.Theme.Variant, "a theme changed above the anchor reaches the open popup");
    }

    [TestMethod]
    public void PlacedInPointsAPopupKeepsTheSizeItsContentWasMeasuredAt()
    {
        // A tooltip measured on a 3x screen is a whole number of device pixels, a third of a point here and there; a
        // popup a third of a point narrower than its content wraps the content's last word onto a second line.
        var size = new Size(217 / 3f, 50 / 3f);
        var anchor = new Rect(100, 200, 40, 36);
        var work = new Rect(0, 0, 400, 800);
        PopupPlacement placed = PopupPositioner.Place(new PopupRequest(anchor, size, PopupSide.Above, PopupAlignment.Center), anchor, work, 1, 3);
        Assert.AreEqual(size, placed.Bounds.Size, "exactly the measured size, in points on the 3x grid");
        Assert.AreEqual(Math.Round(placed.Bounds.X * 3), placed.Bounds.X * 3, 1e-3, "on the device pixel grid");

        // Where the units are coarser than the content's grid, the content still gets at least what it needs.
        PopupPlacement whole = PopupPositioner.Place(new PopupRequest(anchor, size, PopupSide.Above, PopupAlignment.Center), anchor, work, 1);
        Assert.IsGreaterThanOrEqualTo(size.Width, whole.Bounds.Width);
        Assert.IsGreaterThanOrEqualTo(size.Height, whole.Bounds.Height);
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
