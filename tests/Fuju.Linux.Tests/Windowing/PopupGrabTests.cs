using Fuju.Linux.Platform;
using Fuju.Linux.Wayland;
using Fuju.Linux.X11;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Light dismissal outside the application (<see cref="PopupRequest.LightDismiss"/>): on Wayland a light-dismissed popup
/// grabs (<c>xdg_popup.grab</c>) and the compositor's <c>popup_done</c> dismisses it on a press on another client; on X11
/// it grabs the pointer and a press outside every window of the application dismisses it. Tooltips never grab. On
/// headless sway with virtual input (another client's window is the "outside"), on weston (no virtual input there: a
/// popup without a user action to name does not grab, and works as before), and on Xvfb with xdotool.
/// </summary>
[TestClass]
public sealed class PopupGrabTests
{
    private const uint KeyA = 30;

    private static readonly PopupRequest Menu = new(new Rect(40, 50, 100, 20), new Size(120, 80)) { Gap = 4, LightDismiss = true };

    private sealed class SwaySession : IDisposable
    {
        public Sway Sway { get; } = new();
        public Injector Input { get; }
        public LinuxPlatform Platform { get; }
        public IPlatformWindow Window { get; }
        public RecordingEvents Events { get; }
        public LinuxPlatform? Other { get; private set; }
        public RecordingEvents? OtherEvents { get; private set; }

        public SwaySession()
        {
            Input = new Injector(Sway);
            (Platform, Window, Events) = WaylandWindowTests.Open(Sway);
            WaylandWindowTests.DrawAndSettle(Platform, Window, Events);
            Input.Extent(Sway.Width, Sway.Height);
        }

        public void Pump(Func<bool> condition, string what) => Assert.IsTrue(Platform.Pump(condition, 5000), what);

        /// <summary>A window of another client at (600, 400), then a click in the test window to give it the focus back.</summary>
        public void OpenOtherClient()
        {
            Other = new LinuxPlatform(null, LinuxBackend.Wayland, Sway.ConnectionName);
            RecordingEvents otherEvents = new();
            OtherEvents = otherEvents;
            IPlatformWindow other = Other.CreateWindow(new WindowOptions("Other", new Size(200, 150)), otherEvents);
            otherEvents.Window = other;
            WaylandWindowTests.DrawAndSettle(Other, other, otherEvents);
            Sway.Message("[title=\"Other\"] move position 600 400");
            Other.Pump(() => false, 60);
            ClickInWindow();
        }

        /// <summary>A click in the test window's content, which gives it the focus; returns once the release arrived.</summary>
        public void ClickInWindow()
        {
            int ups = Events.Pointer.FindAll(p => p.Kind == PointerEventKind.Up).Count;
            Input.Click(200, 150);
            Pump(() => Events.Pointer.FindAll(p => p.Kind == PointerEventKind.Up).Count > ups && Window.IsFocused, "the click in the window did not arrive, or the window has no focus");
        }

        public void Dispose()
        {
            Other?.Dispose();
            Window.Dispose();
            Platform.Dispose();
            Input.Dispose();
            Sway.Dispose();
        }
    }

    [TestMethod]
    public void OnSwayALightDismissedPopupGrabsAndAPressOnAnotherClientDismissesIt()
    {
        using SwaySession s = new();
        s.OpenOtherClient();
        RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(0);
        IPlatformPopup popup = WaylandPopupTests.Open(s.Platform, s.Window, Menu, popupEvents);
        Assert.IsTrue(((WaylandWindow)popup).PopupGrabs, "a light-dismissed popup opened after a click grabs");
        s.Platform.Pump(() => false, 60);
        Assert.IsTrue(s.Window.IsFocused, "the owner keeps the focus");
        Assert.IsFalse(s.Events.Focus.Contains(false), "the core never saw the owner lose the focus: " + string.Join(",", s.Events.Focus));
        Assert.AreEqual(0, popupEvents.CloseRequests);

        // Keys still arrive at the owner, which the core passes to the popup.
        s.Input.Tap(KeyA);
        s.Pump(() => s.Events.Keys.Exists(k => k.Kind == KeyEventKind.Down && k.Key == Key.FromCodePoint('a')), "the key did not reach the owner during the grab");
        Assert.AreEqual(0, popupEvents.Keys.Count, "a popup's keys go through its owner");

        // A press in the popup is the popup's.
        s.Input.Click(100, 110);
        s.Pump(() => popupEvents.Pointer.Exists(p => p.Kind == PointerEventKind.Up), "the press in the popup did not reach it");
        Assert.AreEqual(0, popupEvents.CloseRequests);

        // A press on another client: the compositor dismisses the popup.
        s.Input.Click(650, 450);
        s.Pump(() => popupEvents.CloseRequests > 0, "no popup_done for a press on another client");
        popup.Close();
        Assert.IsFalse(s.Platform.HasPendingError);
    }

    [TestMethod]
    public void OnSwayATooltipDoesNotGrabAndAPressOnAnotherClientLeavesItOpen()
    {
        using SwaySession s = new();
        s.OpenOtherClient();
        RecordingEvents tipEvents = WaylandPopupTests.PopupEvents(0);
        IPlatformPopup tip = WaylandPopupTests.Open(s.Platform, s.Window, Menu with { LightDismiss = false }, tipEvents);
        Assert.IsFalse(((WaylandWindow)tip).PopupGrabs, "a tooltip never grabs");
        s.Input.Click(650, 450);
        Assert.IsTrue(s.Other!.Pump(() => s.OtherEvents!.Pointer.Exists(p => p.Kind == PointerEventKind.Down), 5000), "without a grab the press is the other client's");
        s.Pump(() => !s.Window.IsFocused, "the press on the other client did not take the focus");
        // sway itself dismisses the popups of a window that loses the focus (popup_done); the core does too.
        tip.Close();
        Assert.IsFalse(s.Platform.HasPendingError);
    }

    [TestMethod]
    public void OnSwayGrabsFollowXdgShellsRulesAndFallBackToNoGrabWhereTheyForbidOne()
    {
        using SwaySession s = new();

        // Before any user action there is nothing to name: no grab.
        IPlatformPopup early = WaylandPopupTests.Open(s.Platform, s.Window, Menu, WaylandPopupTests.PopupEvents(0));
        Assert.IsFalse(((WaylandWindow)early).PopupGrabs, "no input yet");
        early.Close();

        // A key press is not named either: weston refuses key serials and would dismiss the popup at once.
        s.Input.Tap(KeyA);
        s.Pump(() => s.Events.Keys.Exists(k => k.Kind == KeyEventKind.Down), "the key did not arrive");
        IPlatformPopup byKey = WaylandPopupTests.Open(s.Platform, s.Window, Menu, WaylandPopupTests.PopupEvents(0));
        Assert.IsFalse(((WaylandWindow)byKey).PopupGrabs, "only a press is named");
        byKey.Close();

        s.ClickInWindow();
        IPlatformPopup menu = WaylandPopupTests.Open(s.Platform, s.Window, Menu, WaylandPopupTests.PopupEvents(0));
        Assert.IsTrue(((WaylandWindow)menu).PopupGrabs);

        // On the topmost grabbing popup: a nested light-dismissed popup grabs too.
        PopupRequest beside = new(new Rect(120, 0, 0, 30), new Size(80, 60), PopupSide.Right) { LightDismiss = true };
        IPlatformPopup sub = WaylandPopupTests.Open(s.Platform, menu, beside, WaylandPopupTests.PopupEvents(0));
        Assert.IsTrue(((WaylandWindow)sub).PopupGrabs, "nested on the topmost grabbing popup");

        // A second light-dismissed popup on the window, while the menu grabs, is not the topmost: no grab.
        IPlatformPopup sibling = WaylandPopupTests.Open(s.Platform, s.Window, Menu with { Anchor = new Rect(200, 200, 10, 10) }, WaylandPopupTests.PopupEvents(0));
        Assert.IsFalse(((WaylandWindow)sibling).PopupGrabs, "a sibling of a grabbing popup");

        // A tooltip on the nested popup, and a light-dismissed popup on that tooltip: neither grabs.
        IPlatformPopup tip = WaylandPopupTests.Open(s.Platform, sub, beside with { LightDismiss = false }, WaylandPopupTests.PopupEvents(0));
        Assert.IsFalse(((WaylandWindow)tip).PopupGrabs);
        IPlatformPopup onTip = WaylandPopupTests.Open(s.Platform, tip, beside, WaylandPopupTests.PopupEvents(0));
        Assert.IsFalse(((WaylandWindow)onTip).PopupGrabs, "a grabbing popup's parent must grab");

        // Closing in reverse order, the grab returns to the menu: a new nested popup grabs again.
        onTip.Close();
        tip.Close();
        sub.Close();
        sibling.Close();
        IPlatformPopup again = WaylandPopupTests.Open(s.Platform, menu, beside, WaylandPopupTests.PopupEvents(0));
        Assert.IsTrue(((WaylandWindow)again).PopupGrabs, "the menu is the topmost grabbing popup again");
        again.Close();
        menu.Close();

        // No protocol error on the way: the connection is alive and the window still draws.
        Assert.IsFalse(s.Platform.HasPendingError);
        WaylandWindowTests.DrawAndSettle(s.Platform, s.Window, s.Events);
        Assert.IsTrue(s.Window.IsFocused);
    }

    [TestMethod]
    public void OnWestonAPopupWithoutAUserActionToNameOpensWithoutAGrab()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(0);
            IPlatformPopup popup = WaylandPopupTests.Open(platform, window, Menu, popupEvents);
            Assert.IsFalse(((WaylandWindow)popup).PopupGrabs, "weston has sent no press or key to name");
            platform.Pump(() => false, 60);
            Assert.AreEqual(0, popupEvents.CloseRequests, "weston would dismiss a grab it refuses; there is none");
            popup.Close();
            window.Close();
            Assert.IsFalse(platform.HasPendingError);
        }
    }

    [TestMethod]
    public void OnWestonAGrabNamingThePressIsAcceptedAndTheOwnerKeepsTheKeyboard()
    {
        // weston checks the serial (weston_desktop_seat_popup_grab_start) and dismisses a popup whose grab it refuses;
        // nested in sway, it gets sway's virtual input.
        using Sway sway = new();
        using Injector input = new(sway);
        input.Extent(Sway.Width, Sway.Height);
        using NestedWeston weston = new(sway);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            Assert.IsTrue(platform.Pump(() => window.Size.Width == 1000, 5000), $"kiosk shell resize did not arrive (size={window.Size})"); // The kiosk shell's full-screen configure.
            WaylandWindowTests.DrawAndSettle(platform, window, events);

            input.Click(300, 300);
            Assert.IsTrue(platform.Pump(() => events.Pointer.Exists(p => p.Kind == PointerEventKind.Up) && window.IsFocused, 5000),
                "the click did not reach the window through weston, or it has no focus: " + weston.Log);
            RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(0);
            IPlatformPopup popup = window.CreatePopup(Menu, popupEvents)!;
            popupEvents.Window = popup;
            popup.RequestFrame();
            Assert.IsTrue(((WaylandWindow)popup).PopupGrabs, "a light-dismissed popup opened after a press grabs");
            Assert.IsTrue(platform.Pump(() => !((LinuxWindow)popup).IsThrottled || popupEvents.CloseRequests > 0, 5000), "no answer: " + weston.Log);
            Assert.AreEqual(0, popupEvents.CloseRequests, "weston refused the grab (popup_done at once): " + weston.Log);
            platform.Pump(() => false, 150);
            Assert.AreEqual(0, popupEvents.CloseRequests, "weston accepted the press's serial (a refused grab is dismissed at once)");
            Assert.IsTrue(window.IsFocused, "the owner has the keyboard as the core sees it");
            Assert.IsFalse(events.Focus.Contains(false), "no loss of focus reached the core: " + string.Join(",", events.Focus));
            input.Tap(KeyA);
            Assert.IsTrue(platform.Pump(() => events.Keys.Exists(k => k.Kind == KeyEventKind.Down && k.Key == Key.FromCodePoint('a')), 5000),
                "keys typed during weston's grab reach the owner");
            popup.Close();
            platform.Pump(() => false, 60);
            Assert.IsTrue(window.IsFocused, "and keep it after the popup closes");

            // Opened by a key after the press: the press's serial is still the pointer's latest, which weston accepts.
            input.Tap(KeyA);
            Assert.IsTrue(platform.Pump(() => events.Keys.FindAll(k => k.Kind == KeyEventKind.Down).Count >= 2, 5000));
            RecordingEvents byKey = WaylandPopupTests.PopupEvents(0);
            IPlatformPopup keyed = WaylandPopupTests.Open(platform, window, Menu, byKey);
            Assert.IsTrue(((WaylandWindow)keyed).PopupGrabs);
            platform.Pump(() => false, 150);
            Assert.AreEqual(0, byKey.CloseRequests, "weston accepted the earlier press's serial");
            keyed.Close();
            Assert.IsFalse(platform.HasPendingError);
            window.Close();
        }
    }

    private static (LinuxPlatform Platform, X11Window Window, RecordingEvents Events) OpenX11(Xvfb x)
    {
        LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions("Owner", new Size(400, 300)) { Position = new Point(100, 100) }, events);
        events.Window = window;
        Settle(platform, (LinuxWindow)window, events);
        Assert.IsTrue(platform.Pump(() => window.IsFocused, 5000), "the window takes the focus");
        return (platform, (X11Window)window, events);
    }

    private static void Settle(LinuxPlatform platform, LinuxWindow window, RecordingEvents events)
    {
        int frames = events.Frames;
        window.RequestFrame();
        Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000), "no frame was delivered");
        Assert.IsTrue(platform.Pump(() => !window.IsThrottled, 5000), "the next vertical blank never came");
    }

    private static X11Window OpenX11Popup(LinuxPlatform platform, IPlatformWindow owner, PopupRequest request, RecordingEvents events, Xvfb x)
    {
        X11Window popup = (X11Window)owner.CreatePopup(request, events)!;
        events.Window = popup;
        Settle(platform, popup, events);
        Assert.IsTrue(platform.Pump(() => popup.PopupShown, 5000), "the popup was not mapped");
        Settle(platform, popup, events);
        return popup;
    }

    [TestMethod]
    public void OnX11ALightDismissedPopupGrabsThePointerAndAPressOutsideTheApplicationDismissesIt()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = OpenX11(x);
        using (platform)
        {
            RecordingEvents popupEvents = WaylandPopupTests.PopupEvents(0);
            X11Window popup = OpenX11Popup(platform, window, Menu, popupEvents, x);
            Assert.IsTrue(popup.PopupGrabs);

            // In the owner: an ordinary press for the core, which dismisses by itself; the platform asks nothing.
            x.XDoTool("mousemove 400 350 click 1");
            Assert.IsTrue(platform.Pump(() => events.Pointer.Exists(p => p.Kind == PointerEventKind.Up), 5000), "the press in the owner did not reach it");
            Assert.AreEqual(new Point(300, 250), events.Pointer.FindLast(p => p.Kind == PointerEventKind.Up).Position);
            // In the popup (content at 140,174 on the screen).
            x.XDoTool("mousemove 200 210 click 1");
            Assert.IsTrue(platform.Pump(() => popupEvents.Pointer.Exists(p => p.Kind == PointerEventKind.Up), 5000), "the press in the popup did not reach it");
            Assert.AreEqual(0, popupEvents.CloseRequests);

            // On the desktop, outside every window: the grab sees it, and it goes no further.
            int ownerButtons = events.Pointer.FindAll(p => p.Kind != PointerEventKind.Move).Count;
            int popupButtons = popupEvents.Pointer.FindAll(p => p.Kind != PointerEventKind.Move).Count;
            x.XDoTool("mousemove 900 700 click 1");
            Assert.IsTrue(platform.Pump(() => popupEvents.CloseRequests > 0, 5000), "no close request for a press outside the application");
            platform.Pump(() => false, 50);
            Assert.AreEqual(ownerButtons, events.Pointer.FindAll(p => p.Kind != PointerEventKind.Move).Count, "the outside press reached neither the owner");
            Assert.AreEqual(popupButtons, popupEvents.Pointer.FindAll(p => p.Kind != PointerEventKind.Move).Count, "nor the popup");

            // A tooltip does not grab; with the menu closed, the pointer is free again.
            popup.Close();
            Assert.IsFalse(popup.PopupGrabs);
            RecordingEvents tipEvents = WaylandPopupTests.PopupEvents(0);
            X11Window tip = OpenX11Popup(platform, window, Menu with { LightDismiss = false }, tipEvents, x);
            Assert.IsFalse(tip.PopupGrabs);
            Assert.IsTrue(window.IsFocused);
            x.XDoTool("mousemove 900 700 click 1");
            platform.Pump(() => false, 60);
            Assert.AreEqual(0, tipEvents.CloseRequests);
            tip.Close();
            window.Close();
        }
    }

    [TestMethod]
    public void OnX11AWindowWithoutTheFocusDoesNotGrab()
    {
        using Xvfb x = new();
        using LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions("Inactive", new Size(400, 300)) { Position = new Point(100, 100), ShowInactive = true }, events);
        events.Window = window;
        Settle(platform, (LinuxWindow)window, events);
        Assert.IsFalse(window.IsFocused);
        X11Window popup = OpenX11Popup(platform, window, Menu, WaylandPopupTests.PopupEvents(0), x);
        Assert.IsFalse(popup.PopupGrabs, "the user's next press in the application they use must not be swallowed");
        window.Close();
    }

    [TestMethod]
    public void OnX11ANestedGrabbingPopupTakesTheGrabAndGivesItBackWhenItCloses()
    {
        using Xvfb x = new();
        (LinuxPlatform platform, X11Window window, RecordingEvents events) = OpenX11(x);
        using (platform)
        {
            RecordingEvents menuEvents = WaylandPopupTests.PopupEvents(0);
            X11Window menu = OpenX11Popup(platform, window, Menu, menuEvents, x);
            RecordingEvents subEvents = WaylandPopupTests.PopupEvents(0);
            X11Window sub = OpenX11Popup(platform, menu, new PopupRequest(new Rect(120, 0, 0, 30), new Size(80, 60), PopupSide.Right) { LightDismiss = true }, subEvents, x);
            Assert.IsTrue(menu.PopupGrabs && sub.PopupGrabs);

            // The press in the menu, under the submenu's grab, is the menu's.
            x.XDoTool("mousemove 160 190 click 1");
            Assert.IsTrue(platform.Pump(() => menuEvents.Pointer.Exists(p => p.Kind == PointerEventKind.Up), 5000), "the press in the menu did not reach it");

            sub.Close();
            x.XDoTool("mousemove 900 700 click 1");
            Assert.IsTrue(platform.Pump(() => menuEvents.CloseRequests > 0, 5000), "the menu took the grab back");
            Assert.AreEqual(0, subEvents.CloseRequests);
            window.Close();
        }
    }
}
