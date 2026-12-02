using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Metal;
using Fuju.Apple.Tests.Support;
using Fuju.Graphics;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// Popups on real windows: a non-activating child panel placed by the shared rule on the anchor's screen, invisible
/// until its first frame, transparent unless asked otherwise, closed before its owner, and dismissed by what only the
/// owner window sees. Nothing activates the application.
/// </summary>
[TestClass]
public sealed unsafe class PopupTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private static readonly PopupRequest Request = new(new Rect(10, 20, 60, 24), new Size(120, 50)) { Gap = 4, Margin = 6 };

    private static readonly nint SelParentWindow = ObjC.Sel("parentWindow"u8);
    private static readonly nint SelAlphaValue = ObjC.Sel("alphaValue"u8);
    private static readonly nint SelFrame = ObjC.Sel("frame"u8);
    private static readonly nint SelCanBecomeKey = ObjC.Sel("canBecomeKeyWindow"u8);
    private static readonly nint SelWindowWillMove = ObjC.Sel("windowWillMove:"u8);
    private static readonly nint SelIsKindOfClass = ObjC.Sel("isKindOfClass:"u8);
    private static readonly nint SelIsKeyWindow = ObjC.Sel("isKeyWindow"u8);

    private sealed class Events : IWindowEvents
    {
        public int Frames, Resizes, CloseRequests, Closed;
        public Action? Frame;
        public readonly List<PointerEvent> Pointers = [];

        public void OnFrame(TimeSpan timestamp)
        {
            Frames++;
            Frame?.Invoke();
        }

        public void OnResize(Size size, float scale) => Resizes++;

        public void OnPointer(in PointerEvent pointerEvent) => Pointers.Add(pointerEvent);

        public void OnCloseRequested() => CloseRequests++;

        public void OnClosed() => Closed++;
    }

    private static void Run(ApplePlatform platform, Action onReady)
    {
        MainThread.Invoke(() =>
        {
            IDisposable? watchdog = null;
            try
            {
                platform.Run(() =>
                {
                    watchdog = RunLoopTimer.After(10, platform.Quit);
                    onReady();
                });
            }
            finally
            {
                watchdog?.Dispose();
            }
        }, TestTimeout);
    }

    /// <summary>Opens an owner and a popup of it, runs <paramref name="body"/> after the popup's first frame, and closes the owner.</summary>
    private static void WithPopup(Action<MacWindow, MacWindow, Events> body) =>
        WithPopup((owner, popup, _, popupEvents) => body(owner, popup, popupEvents));

    /// <summary>As the other overload, with the owner's events too.</summary>
    private static void WithPopup(Action<MacWindow, MacWindow, Events, Events> body)
    {
        ApplePlatform platform = new();
        Events ownerEvents = new(), popupEvents = new();
        Scene scene = new();
        MacWindow? owner = null, popup = null;
        Run(platform, () =>
        {
            owner = (MacWindow)platform.CreateWindow(new WindowOptions("Owner", new Size(240, 160)), ownerEvents);
            popup = (MacWindow)owner.CreatePopup(Request, popupEvents)!;
            popupEvents.Frame = () =>
            {
                scene.Clear();
                scene.Finish();
                popup.Renderer.Render(scene, new Color(0.2f, 0.4f, 0.8f, 0.5f));
                platform.Post(() =>
                {
                    try
                    {
                        body(owner, popup, ownerEvents, popupEvents);
                    }
                    finally
                    {
                        owner.Close();
                    }
                });
            };
            popup.RequestFrame();
        });
        popup?.Dispose();
        owner?.Dispose();
        Assert.AreEqual(1, popupEvents.Closed, "the popup closed with its owner");
    }

    [TestMethod]
    public void APopupIsANonActivatingChildPanelShownAfterItsFirstFrame()
    {
        ApplePlatform platform = new();
        Events ownerEvents = new(), popupEvents = new();
        Scene scene = new();
        double alphaBefore = -1, alphaAfter = -1;
        bool child = false, panel = false, canBecomeKey = true, transparent = false, ownerKeyUnchanged = false;
        Run(platform, () =>
        {
            MacWindow owner = (MacWindow)platform.CreateWindow(new WindowOptions("Owner", new Size(240, 160)), ownerEvents);
            bool ownerKey = Msg.Bool(owner.NativeWindow, SelIsKeyWindow) != 0;
            MacWindow popup = (MacWindow)owner.CreatePopup(Request, popupEvents)!;
            alphaBefore = Msg.Double(popup.NativeWindow, SelAlphaValue);
            popupEvents.Frame = () =>
            {
                scene.Clear();
                scene.Finish();
                popup.Renderer.Render(scene, default);
                platform.Post(() =>
                {
                    alphaAfter = Msg.Double(popup.NativeWindow, SelAlphaValue);
                    child = Msg.Id(popup.NativeWindow, SelParentWindow) == owner.NativeWindow;
                    panel = Msg.Bool(popup.NativeWindow, SelIsKindOfClass, ObjC.Class("NSPanel"u8)) != 0;
                    canBecomeKey = Msg.Bool(popup.NativeWindow, SelCanBecomeKey) != 0;
                    transparent = ((MetalRenderer)popup.Renderer).IsTransparent;
                    ownerKeyUnchanged = (!ownerKey || Msg.Bool(owner.NativeWindow, SelIsKeyWindow) != 0) && Msg.Bool(popup.NativeWindow, SelIsKeyWindow) == 0 && !popup.IsFocused;
                    owner.Close();
                });
            };
            popup.RequestFrame();
        });

        Assert.AreEqual(0.0, alphaBefore, "invisible until its first frame");
        Assert.AreEqual(1.0, alphaAfter, "visible after it");
        Assert.IsTrue(child, "a child window of its owner");
        Assert.IsTrue(panel);
        Assert.IsFalse(canBecomeKey, "it never takes the keyboard");
        Assert.IsTrue(transparent, "a transparent layer unless the request is opaque");
        Assert.IsTrue(ownerKeyUnchanged);
        Assert.AreEqual(1, popupEvents.Closed, "closed with its owner");
    }

    [TestMethod]
    public void APopupGoesWhereTheSharedRuleSaysAndPlacingAgainResizesIt()
    {
        PopupPlacement placement = default;
        Size before = default, after = default;
        int resizes = -1;
        CGRect frame = default;
        WithPopup((_, popup, events) =>
        {
            placement = popup.Placement;
            before = popup.Size;
            frame = Msg.Rect(popup.NativeWindow, SelFrame);
            popup.Place(Request with { Size = new Size(200, 80) });
            after = popup.Size;
            resizes = events.Resizes;
        });

        Assert.AreEqual(PopupSide.Below, placement.Side);
        Assert.AreEqual(10f, placement.Bounds.X, 0.01f, "relative to the owner's content");
        Assert.AreEqual(48f, placement.Bounds.Y, 0.01f);
        Assert.AreEqual(new Size(132, 62), before, "the surface is the content and the margin");
        Assert.AreEqual(132.0, frame.Size.Width, 0.01);
        Assert.AreEqual(new Size(212, 92), after);
        Assert.AreEqual(1, resizes);
    }

    [TestMethod]
    public void TheOwnerStartingToMoveAsksThePopupToClose()
    {
        int requests = -1;
        WithPopup((owner, _, events) =>
        {
            Msg.Void(owner.NativeDelegate, SelWindowWillMove, 0);
            requests = events.CloseRequests;
        });
        Assert.AreEqual(1, requests);
    }

    /// <summary>
    /// After a system menu closed, a move over a shown popup goes to the popup, whichever window AppKit gives it to,
    /// until the pointer leaves the popups. The moves are handed to the resync as its event monitor would hand them.
    /// </summary>
    [TestMethod]
    public void AfterASystemMenuClosedAMoveOverAPopupUnderThePointerGoesToThePopupUntilThePointerLeavesIt()
    {
        nint inPopup = 1, overOwner = 1, afterStop = 1;
        bool installed = false, activeInside = false, activeAfter = true;
        List<PointerEvent> ownerPointers = [], popupPointers = [];
        WithPopup((owner, popup, ownerEvents, popupEvents) =>
        {
            // Only what the resync reports counts: the user's own pointer may reach the windows before the test runs.
            int ownerBefore = ownerEvents.Pointers.Count, popupBefore = popupEvents.Pointers.Count;
            var resync = new MacWindow.MenuPointerResync(owner);
            resync.Start();
            installed = resync.IsActive;
            nint number = (nint)Msg.Int(owner.NativeWindow, ObjC.Sel("windowNumber"u8));

            // A point 30 across and 20 down the popup's surface, as a move the window server gave to the owner.
            CGRect frame = Msg.Rect(popup.NativeWindow, SelFrame);
            CGPoint screen = new(frame.Origin.X + 30, frame.Origin.Y + frame.Size.Height - 20);
            CGPoint inOwner = Msg.Rect(owner.NativeWindow, ObjC.Sel("convertRectFromScreen:"u8), new CGRect(screen.X, screen.Y, 0, 0)).Origin;
            using (ObjC.AutoreleasePool())
                inPopup = resync.Moved(NativeEvents.Mouse(NativeEvents.MouseMoved, inOwner.X, inOwner.Y, number));
            activeInside = resync.IsActive;

            // The owner's content, 5 points in from its bottom-left corner: outside the popup.
            using (ObjC.AutoreleasePool())
            {
                nint ev = NativeEvents.Mouse(NativeEvents.MouseMoved, 5, 5, number);
                overOwner = resync.Moved(ev) == ev ? 0 : 1;
                activeAfter = resync.IsActive;
                afterStop = resync.Moved(ev) == ev ? 0 : 1;
            }

            ownerPointers.AddRange(ownerEvents.Pointers.GetRange(ownerBefore, ownerEvents.Pointers.Count - ownerBefore));
            popupPointers.AddRange(popupEvents.Pointers.GetRange(popupBefore, popupEvents.Pointers.Count - popupBefore));
        });

        Assert.IsTrue(installed);
        Assert.AreEqual(0, inPopup, "the move over the popup is not passed on to the owner");
        Assert.IsTrue(activeInside);
        Assert.AreEqual(0, overOwner, "a move outside the popups is passed on");
        Assert.IsFalse(activeAfter, "it stops once the pointer has left the popup");
        Assert.AreEqual(0, afterStop, "and then passes everything on");
        Assert.HasCount(2, popupPointers);
        Assert.AreEqual(PointerEventKind.Move, popupPointers[0].Kind);
        Assert.AreEqual(new Point(30, 20), popupPointers[0].Position, "in the popup's view");
        Assert.AreEqual(PointerEventKind.Leave, popupPointers[1].Kind);
        Assert.HasCount(1, ownerPointers);
        Assert.AreEqual(PointerEventKind.Leave, ownerPointers[0].Kind, "the pointer went from the owner to the popup");
    }

    [TestMethod]
    public void APopupsTextInputAppliesToItsOwnerUntilItStops()
    {
        TextInputState whilePopup = default, afterPopup = default;
        Rect content = default;
        WithPopup((owner, popup, _) =>
        {
            owner.SetTextInput(new TextInputState(true, new Rect(5, 5, 1, 16), TextInputPurpose.Text));
            popup.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
            whilePopup = owner.TextInput;
            content = popup.Placement.Bounds;
            popup.SetTextInput(TextInputState.Inactive);
            afterPopup = owner.TextInput;
        });
        Assert.AreEqual(new Rect(content.X - 6 + 10, content.Y - 6 + 10, 1, 16), whilePopup.CaretBounds, "in the owner's view");
        Assert.AreEqual(new Rect(5, 5, 1, 16), afterPopup.CaretBounds, "the owner's own state again");
    }

    [TestMethod]
    public void ANestedPopupIsAChildOfItsPopupAndAWindowFromStateIsAWindowOfItsOwn()
    {
        using ApplePlatform platform = new();
        Signal<bool> second = new(true);
        bool nested = false, secondOpen = false, secondClosed = false;
        int windowsWithSecond = 0;
        IDisposable? waitOpen = null, waitClosed = null;
        try
        {
            Run(platform, () =>
            {
                WindowHost host = WindowHost.Open(platform, new Window("Nested", new Size(240, 160), () => Column(
                    Column().Width(40).Height(20),
                    ShowPopup(() => true, () => Column(
                        Column(Text("More")).Width(100).Height(30),
                        ShowPopup(() => true, () => Column(Text("Sub")).Width(100).Height(30), new PopupOptions { Direction = PopupDirection.End }))),
                    ShowWindow(() => second.Value, new Window("Second", new Size(160, 100), () => Text("second")) { ShowInactive = true }))));
                waitOpen = RunLoopTimer.When(
                    () => host.OpenPopupHosts.Count == 1
                        && ((MacWindow)host.OpenPopupHosts[0].Window).PopupShown
                        && host.OpenPopupHosts[0].OpenPopupHosts.Count == 1
                        && ((MacWindow)host.OpenPopupHosts[0].OpenPopupHosts[0].Window).PopupShown
                        && host.Root is not null
                        && ((WindowNode)host.Root.Children[2]).IsOpen,
                    () =>
                    {
                        MacWindow window = (MacWindow)host.Window;
                        MacWindow? menu = null;
                        foreach (MacWindow w in MacApplication.Instance.Windows)
                        {
                            if (w.IsPopup && w.OpenPopupCount == 1)
                                menu = w;
                        }

                        nested = window.OpenPopupCount == 1 && menu is not null && host.OpenPopupHosts.Count == 1 && host.OpenPopupHosts[0].OpenPopupHosts.Count == 1;
                        windowsWithSecond = MacApplication.Instance.Windows.Count;
                        secondOpen = ((WindowNode)host.Root!.Children[2]).IsOpen;
                        second.Value = false;
                        waitClosed = RunLoopTimer.When(
                            () => !((WindowNode)host.Root!.Children[2]).IsOpen,
                            () =>
                            {
                                secondClosed = !((WindowNode)host.Root!.Children[2]).IsOpen;
                                host.Close();
                            });
                    });
            });
        }
        finally
        {
            MainThread.Invoke(() =>
            {
                waitClosed?.Dispose();
                waitOpen?.Dispose();
            }, TimeSpan.FromSeconds(10));
        }
        Assert.IsTrue(nested, "the submenu is a popup of the menu");
        Assert.IsTrue(secondOpen);
        Assert.AreEqual(4, windowsWithSecond, "the window, two popups and the second window");
        Assert.IsTrue(secondClosed);
        Assert.AreEqual(0, MacApplication.Instance.Windows.Count);
    }

    [TestMethod]
    public void TheCoresPopupOpensOnTheWindowAndAPressInTheWindowDismissesIt()
    {
        using ApplePlatform platform = new();
        Signal<bool> open = new(true);
        int dismissed = 0;
        bool opened = false, closed = false;
        IDisposable? waitOpen = null, waitClosed = null;
        try
        {
            Run(platform, () =>
            {
                WindowHost host = WindowHost.Open(platform, new Window("Popup", new Size(240, 160), () => Column(
                    Column().Width(40).Height(20),
                    ShowPopup(() => open.Value, () => Column(Text("Item")).Width(100).Height(40).Background(Color.White).CornerRadius(8),
                        new PopupOptions { Margin = 8, Dismissed = () => { dismissed++; open.Value = false; } }))));
                waitOpen = RunLoopTimer.When(
                    () => host.OpenPopupHosts.Count == 1 && ((MacWindow)host.OpenPopupHosts[0].Window).PopupShown,
                    () =>
                    {
                        MacWindow window = (MacWindow)host.Window;
                        opened = window.OpenPopupCount == 1 && host.OpenPopupHosts.Count == 1;
                        window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(200, 140), PointerButton.Primary));
                        window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, new Point(200, 140), PointerButton.Primary));
                        waitClosed = RunLoopTimer.When(
                            () => window.OpenPopupCount == 0,
                            () =>
                            {
                                closed = window.OpenPopupCount == 0;
                                host.Close();
                            });
                    });
            });
        }
        finally
        {
            MainThread.Invoke(() =>
            {
                waitClosed?.Dispose();
                waitOpen?.Dispose();
            }, TimeSpan.FromSeconds(10));
        }
        Assert.IsTrue(opened);
        Assert.IsTrue(closed);
        Assert.AreEqual(1, dismissed);
    }
}
