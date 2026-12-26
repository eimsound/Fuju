using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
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
        nint ownerOf = 0, ownerHandle = 0, popupHandle = 0, foregroundAfter = 0;
        nint mouseActivate = 0;
        InteractiveSession.Require();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Recorder ownerEvents = new(), popupEvents = new();
            Scene scene = new();
            Loop.Run(platform, () =>
            {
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
                        popupHandle = popup.NativeWindow;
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
        Assert.AreNotEqual(ownerHandle, foregroundAfter, "the inactive owner stayed inactive");
        Assert.AreNotEqual(popupHandle, foregroundAfter, "the popup took no focus");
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

}
