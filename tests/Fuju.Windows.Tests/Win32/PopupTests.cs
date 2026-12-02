using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Popups on real windows: an owned, non-activating window placed by the shared rule on the anchor's monitor, shown
/// after its first frame, transparent unless asked otherwise, closed before its owner, and dismissed by what only the
/// owner's window sees. Nothing takes the focus: the owner opens inactive and focus is simulated with messages.
/// </summary>
[TestClass]
public sealed unsafe partial class PopupTests
{
    [LibraryImport("user32")]
    private static partial nint GetWindow(nint window, uint command);

    [LibraryImport("user32")]
    private static partial nint GetWindowLongPtrW(nint window, int index);

    private const uint GW_OWNER = 4;

    private static readonly PopupRequest Request = new(new Rect(10, 20, 60, 24), new Size(120, 50)) { Gap = 4, Margin = 6 };

    /// <summary>Opens an owner and a popup of it, runs <paramref name="body"/> once the popup's first frame is presented, and closes the owner.</summary>
    private static void WithPopup(Action<WindowsPlatform, Win32Window, Win32Window, Recorder> body, PopupRequest? request = null)
    {
        InteractiveSession.Require();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Recorder ownerEvents = new(), popupEvents = new();
            Scene scene = new();
            Win32Window? owner = null, popup = null;
            Loop.Run(platform, () =>
            {
                owner = (Win32Window)platform.CreateWindow(new WindowOptions("Owner", new Size(240, 160)) { ShowInactive = true }, ownerEvents);
                popup = (Win32Window)owner.CreatePopup(request ?? Request, popupEvents)!;
                popupEvents.Frame = _ =>
                {
                    scene.Clear();
                    scene.Finish();
                    popup.Renderer.Render(scene, new Color(0.2f, 0.4f, 0.8f, 0.5f));
                    platform.Post(() =>
                    {
                        try
                        {
                            body(platform, owner, popup, popupEvents);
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
        });
    }

    [TestMethod]
    public void APopupIsAnOwnedNonActivatingWindowShownAfterItsFirstFrame()
    {
        bool hiddenBeforeFrame = false, visible = false, noActivate = false, transparent = false, focused = true;
        nint ownerOf = 0, ownerHandle = 0, foregroundBefore = 0, foregroundAfter = 1;
        nint mouseActivate = 0;
        InteractiveSession.Require();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Recorder ownerEvents = new(), popupEvents = new();
            Scene scene = new();
            Loop.Run(platform, () =>
            {
                foregroundBefore = GetForegroundWindow();
                Win32Window owner = (Win32Window)platform.CreateWindow(new WindowOptions("Owner", new Size(240, 160)) { ShowInactive = true }, ownerEvents);
                Win32Window popup = (Win32Window)owner.CreatePopup(Request, popupEvents)!;
                hiddenBeforeFrame = IsWindowVisible(popup.NativeWindow) == 0;
                popupEvents.Frame = _ =>
                {
                    scene.Clear();
                    scene.Finish();
                    popup.Renderer.Render(scene, default);
                    platform.Post(() =>
                    {
                        visible = IsWindowVisible(popup.NativeWindow) != 0;
                        ownerOf = GetWindow(popup.NativeWindow, GW_OWNER);
                        ownerHandle = owner.NativeWindow;
                        noActivate = (GetWindowLongPtrW(popup.NativeWindow, User32.GWL_EXSTYLE) & (nint)User32.WS_EX_NOACTIVATE) != 0;
                        transparent = ((D3D11Renderer)popup.Renderer).IsTransparent;
                        mouseActivate = SendMessageW(popup.NativeWindow, User32.WM_MOUSEACTIVATE, owner.NativeWindow, 1);
                        focused = popup.IsFocused;
                        foregroundAfter = GetForegroundWindow();
                        owner.Close();
                        Assert.IsTrue(popupEvents.Closed == 1, "the popup closed with its owner");
                    });
                };
                popup.RequestFrame();
            });
        });

        Assert.IsTrue(hiddenBeforeFrame, "hidden until its first frame");
        Assert.IsTrue(visible, "shown after it");
        Assert.AreEqual(ownerHandle, ownerOf, "owned by its owner");
        Assert.IsTrue(noActivate);
        Assert.IsTrue(transparent, "a transparent surface unless the request is opaque");
        Assert.AreEqual(User32.MA_NOACTIVATE, mouseActivate);
        Assert.IsFalse(focused);
        Assert.AreEqual(foregroundBefore, foregroundAfter, "nothing was activated");
    }

    [TestMethod]
    public void APopupGoesWhereTheSharedRuleSaysOnTheAnchorsMonitor()
    {
        RECT rect = default;
        RECT expected = default;
        PopupPlacement placement = default;
        Size size = default;
        float scale = 0;
        WithPopup((_, owner, popup, _) =>
        {
            RECT r;
            GetWindowRect(popup.NativeWindow, &r);
            rect = r;
            POINT origin = ToScreen(owner.NativeWindow, 0, 0);
            float s = owner.Scale;
            Rect anchor = new(origin.X + 10 * s, origin.Y + 20 * s, 60 * s, 24 * s);
            nint monitor = User32.MonitorFromPoint(new POINT { X = (int)(anchor.X + anchor.Width / 2), Y = (int)(anchor.Y + anchor.Height / 2) }, User32.MONITOR_DEFAULTTONEAREST);
            MONITORINFO info = new() { Size = (uint)sizeof(MONITORINFO) };
            User32.GetMonitorInfoW(monitor, &info);
            uint dpiX, dpiY;
            Shcore.GetDpiForMonitor(monitor, Shcore.MDT_EFFECTIVE_DPI, &dpiX, &dpiY);
            Rect placed = PopupPositioner.Place(Request, anchor, new Rect(info.Work.Left, info.Work.Top, info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top), dpiX / 96f).Bounds;
            int m = (int)MathF.Round(6 * dpiX / 96f);
            expected = new RECT { Left = (int)placed.X - m, Top = (int)placed.Y - m, Right = (int)placed.Right + m, Bottom = (int)placed.Bottom + m };
            placement = popup.Placement;
            size = popup.Size;
            scale = popup.Scale;
        });

        Assert.AreEqual(expected.Left, rect.Left);
        Assert.AreEqual(expected.Top, rect.Top);
        Assert.AreEqual(expected.Right, rect.Right);
        Assert.AreEqual(expected.Bottom, rect.Bottom);
        Assert.AreEqual(PopupSide.Below, placement.Side);
        Assert.AreEqual(10f, placement.Bounds.X, 0.5f, "relative to the owner's content");
        Assert.AreEqual(48f, placement.Bounds.Y, 0.5f);
        Assert.AreEqual(132f, size.Width, 0.5f, "the surface is the content and the margin");
        Assert.IsTrue(scale >= 1);
    }

    [TestMethod]
    public void PlacingAgainMovesAndResizesAndReportsTheNewSize()
    {
        Size before = default, after = default;
        int resizes = 0;
        WithPopup((_, _, popup, events) =>
        {
            before = popup.Size;
            popup.Place(Request with { Size = new Size(200, 80) });
            after = popup.Size;
            resizes = events.Resizes.Count;
        });
        Assert.AreEqual(new Size(132, 62), before);
        Assert.AreEqual(new Size(212, 92), after);
        Assert.AreEqual(1, resizes);
    }

    [TestMethod]
    public void APressOnTheOwnersFrameOrMovingItAsksThePopupToClose()
    {
        int afterFrame = -1, afterMove = -1;
        WithPopup((_, owner, _, events) =>
        {
            SendMessageW(owner.NativeWindow, User32.WM_NCLBUTTONDOWN, 2 /* HTCAPTION */, 0);
            afterFrame = events.CloseRequests;
            SendMessageW(owner.NativeWindow, WM_ENTERSIZEMOVE, 0, 0);
            SendMessageW(owner.NativeWindow, WM_EXITSIZEMOVE, 0, 0);
            afterMove = events.CloseRequests;
        });
        Assert.AreEqual(1, afterFrame);
        Assert.AreEqual(2, afterMove);
    }

    [TestMethod]
    public void APopupsTextInputAppliesToItsOwnerUntilItStops()
    {
        TextInputState whilePopup = default, afterPopup = default;
        Point popupOrigin = default;
        WithPopup((_, owner, popup, _) =>
        {
            owner.SetTextInput(new TextInputState(true, new Rect(5, 5, 1, 16), TextInputPurpose.Text));
            popup.SetTextInput(new TextInputState(true, new Rect(10, 10, 1, 16), TextInputPurpose.Text));
            whilePopup = owner.TextInput;
            popupOrigin = new Point(popup.Placement.Bounds.X - 6, popup.Placement.Bounds.Y - 6);
            popup.SetTextInput(TextInputState.Inactive);
            afterPopup = owner.TextInput;
        });
        Assert.IsTrue(whilePopup.IsActive);
        Assert.AreEqual(popupOrigin.X + 10, whilePopup.CaretBounds.X, 0.6f, "the caret moved into the owner's coordinates");
        Assert.AreEqual(popupOrigin.Y + 10, whilePopup.CaretBounds.Y, 0.6f);
        Assert.AreEqual(new Rect(5, 5, 1, 16), afterPopup.CaretBounds, "the owner's own state again");
    }

    [TestMethod]
    public void ANestedPopupIsOwnedByItsPopupAndAWindowFromStateIsAWindowOfItsOwn()
    {
        InteractiveSession.Require();
        bool nested = false, secondOpen = false, secondClosed = false;
        int windows = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Signal<bool> second = new(true);
            IDisposable? first = null, later = null;
            Loop.Run(platform, () =>
            {
                WindowHost host = WindowHost.Open(platform, new Window("Nested", new Size(240, 160), () => Column(
                    Column().Width(40).Height(20),
                    ShowPopup(() => true, () => Column(
                        Column(Text("More")).Width(100).Height(30),
                        ShowPopup(() => true, () => Column(Text("Sub")).Width(100).Height(30), new PopupOptions { Direction = PopupDirection.End }))),
                    ShowWindow(() => second.Value, new Window("Second", new Size(160, 100), () => Text("second")) { ShowInactive = true }))));
                Win32Window? FindSubmenu(Win32Window? menu)
                {
                    if (menu is null)
                        return null;
                    foreach (Win32Window w in platform.Windows)
                    {
                        if (w.IsPopup && GetWindow(w.NativeWindow, GW_OWNER) == menu.NativeWindow)
                            return w;
                    }

                    return null;
                }

                Win32Window? FindMenu()
                {
                    foreach (Win32Window w in platform.Windows)
                    {
                        if (w.IsPopup && GetWindow(w.NativeWindow, GW_OWNER) == ((Win32Window)host.Window).NativeWindow)
                            return w;
                    }

                    return null;
                }

                first = Loop.When(platform,
                    () => FindSubmenu(FindMenu()) is { PopupShown: true } && host.Root is not null && ((WindowNode)host.Root.Children[2]).IsOpen,
                    () =>
                    {
                        windows = platform.Windows.Count;
                        Win32Window? menu = FindMenu();
                        Win32Window? submenu = FindSubmenu(menu);
                        nested = menu is not null && submenu is not null && submenu.PopupShown;
                        secondOpen = ((WindowNode)host.Root!.Children[2]).IsOpen;
                        second.Value = false;
                        later = Loop.When(platform, () => !((WindowNode)host.Root!.Children[2]).IsOpen, () =>
                        {
                            secondClosed = !((WindowNode)host.Root!.Children[2]).IsOpen;
                            host.Close();
                        });
                    });
            });
            first?.Dispose();
            later?.Dispose();
        });
        Assert.IsTrue(nested, "the submenu is owned by the menu");
        Assert.IsTrue(secondOpen);
        Assert.AreEqual(4, windows, "the window, two popups and the second window");
        Assert.IsTrue(secondClosed);
    }

    [TestMethod]
    public void TheCoresPopupOpensOnTheWindowAndAPressInTheWindowDismissesIt()
    {
        InteractiveSession.Require();
        bool openedOnPlatform = false, closedAfterPress = false;
        int dismissed = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Signal<bool> open = new(true);
            IDisposable? first = null, second = null;
            Loop.Run(platform, () =>
            {
                WindowHost host = WindowHost.Open(platform, new Window("Popup", new Size(240, 160), () => Column(
                    Column().Width(40).Height(20),
                    ShowPopup(() => open.Value, () => Column(Text("Item")).Width(100).Height(40).Background(Color.White).CornerRadius(8),
                        new PopupOptions { Margin = 8, Dismissed = () => { dismissed++; open.Value = false; } }))));
                first = Loop.When(platform,
                    () => platform.Windows.Count == 2 && platform.Windows[1].IsPopup && platform.Windows[1].PopupShown,
                    () =>
                    {
                        Win32Window window = (Win32Window)host.Window;
                        openedOnPlatform = platform.Windows.Count == 2 && platform.Windows[1].IsPopup && platform.Windows[1].PopupShown;
                        PostMessageW(window.NativeWindow, WM_LBUTTONDOWN, MK_LBUTTON, Position(200, 140));
                        PostMessageW(window.NativeWindow, WM_LBUTTONUP, 0, Position(200, 140));
                        second = Loop.When(platform, () => platform.Windows.Count == 1, () =>
                        {
                            closedAfterPress = platform.Windows.Count == 1;
                            host.Close();
                        });
                    });
            });
            first?.Dispose();
            second?.Dispose();
        });
        Assert.IsTrue(openedOnPlatform, "the popup is a window of its own, shown");
        Assert.IsTrue(closedAfterPress);
        Assert.AreEqual(1, dismissed);
    }
}
