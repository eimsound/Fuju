using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The notification-area icon of a tray icon (<see cref="Win32TrayIcon"/>). The messages the notification area sends are
/// delivered to the icon's handler directly, in session 0; adding, changing and deleting the real icon, and adding it
/// again after Explorer restarts, need the interactive session, where Explorer runs. A menu is never tracked here: the
/// icon is disposed before the posted action that would track it can run.
/// </summary>
[TestClass]
public sealed unsafe class TrayIconTests
{
    private sealed class Events : ITrayIconEvents
    {
        public int Activations;
        public int SizeChanges;

        public void OnActivated() => Activations++;

        public void OnMenuEntryChosen(MenuEntry entry)
        {
        }

        public void OnIconSizeChanged() => SizeChanges++;
    }

    private static DecodedImage Picture(int width, int height)
    {
        byte[] rgba = new byte[width * height * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = 128; // Premultiplied: half-transparent red.
            rgba[i + 3] = 128;
        }

        return new DecodedImage(width, height, width, height, [new ImageFrame(rgba, 0)]);
    }

    private static nint Notification(uint message) => (nint)message;

    [TestMethod]
    public void TheSizeIsTheSmallIconSizeAtThePrimaryMonitorsDpi()
    {
        using var platform = new WindowsPlatform();
        var tray = (IPlatformTrayIcons)platform;
        PixelSize size = tray.TrayIconPixelSize;
        Assert.AreEqual(size.Width, size.Height);
        int dpi = (int)MathF.Round(tray.TrayIconScale * 96);
        Assert.AreEqual(User32.GetSystemMetricsForDpi(Shell32.SM_CXSMICON, (uint)dpi), size.Width);
        Assert.IsGreaterThanOrEqualTo(16, size.Width);
    }

    [TestMethod]
    public void AnIconIsMadeAtTheSlotsSizeFromAnImageOfAnyShape()
    {
        AssertIcon(Picture(16, 16), 16, "a square image of the slot's size");
        AssertIcon(Picture(64, 32), 24, "a wider image is scaled down to fit");
        AssertIcon(Picture(8, 12), 32, "a smaller image is centred");

        static void AssertIcon(DecodedImage image, int size, string message)
        {
            nint icon = Win32TrayIcon.CreateIcon(image, size);
            Assert.AreNotEqual(0, icon, message);
            Shell32.DestroyIcon(icon);
        }
    }

    [TestMethod]
    public void ThePrimaryClickAndTheKeyboardActivateAndTheSecondaryClickAsksForTheMenu()
    {
        using var platform = new WindowsPlatform();
        var events = new Events();
        var icon = (Win32TrayIcon)((IPlatformTrayIcons)platform).CreateTrayIcon(events);
        try
        {
            nint window = icon.Window;
            Assert.AreNotEqual(0, window);
            Assert.AreNotEqual(0u, Win32TrayIcon.TaskbarCreatedMessage, "TaskbarCreated is registered");

            icon.HandleMessage(window, Win32TrayIcon.CallbackMessage, 0, Notification(Shell32.NIN_SELECT));
            Assert.AreEqual(1, events.Activations, "a click with the primary button");
            icon.HandleMessage(window, Win32TrayIcon.CallbackMessage, 0, Notification(Shell32.NIN_KEYSELECT));
            Assert.AreEqual(2, events.Activations, "Enter or Space");
            icon.HandleMessage(window, Win32TrayIcon.CallbackMessage, 0, Notification(User32.WM_MOUSEMOVE));
            Assert.AreEqual(2, events.Activations, "other notifications do nothing");

            nint point = (200 << 16) | 100;
            icon.HandleMessage(window, Win32TrayIcon.CallbackMessage, point, Notification(Shell32.WM_CONTEXTMENU));
            Assert.IsFalse(icon.IsMenuRequested, "without a menu, nothing opens");

            icon.SetMenu([MenuFlyoutItem("Open", () => { }), MenuFlyoutSeparator(), MenuFlyoutItem("Quit", () => { })]);
            icon.HandleMessage(window, Win32TrayIcon.CallbackMessage, point, Notification(Shell32.WM_CONTEXTMENU));
            Assert.IsTrue(icon.IsMenuRequested, "the secondary click, the menu key or Shift+F10 asks for the menu");
            Assert.AreEqual(2, events.Activations);
        }
        finally
        {
            icon.Dispose(); // Before the posted action runs: the menu is never tracked.
        }

        Assert.AreEqual(0, icon.Window, "disposing destroys the window");
    }

    [TestMethod]
    public void TheIconIsAddedChangedDeletedAndAddedAgainWhenTheTaskbarIsCreated()
    {
        InteractiveSession.Require();
        using var platform = new WindowsPlatform();
        var events = new Events();
        var icon = (Win32TrayIcon)((IPlatformTrayIcons)platform).CreateTrayIcon(events);
        try
        {
            icon.SetToolTip("Fuju test icon");
            Assert.IsFalse(icon.IsAdded, "not in the notification area before an image");

            int size = ((IPlatformTrayIcons)platform).TrayIconPixelSize.Width;
            icon.SetImage(Picture(size, size), new Size(16, 16));
            Assert.IsTrue(icon.IsAdded, "NIM_ADD succeeded");
            Assert.AreNotEqual(0, icon.IconHandle);
            Assert.AreEqual(1, platform.TrayIconCount);

            nint first = icon.IconHandle;
            icon.SetImage(Picture(size * 2, size), new Size(32, 16));
            Assert.IsTrue(icon.IsAdded);
            Assert.AreNotEqual(first, icon.IconHandle, "NIM_MODIFY with the new icon");
            icon.SetToolTip(new string('x', 200));
            Assert.IsTrue(icon.Notify(Shell32.NIM_MODIFY, Shell32.NIF_TIP | Shell32.NIF_SHOWTIP), "a long tooltip is cut to fit");

            // Explorer restarting: the notification area is new and empty, then TaskbarCreated arrives.
            Assert.IsTrue(icon.Notify(Shell32.NIM_DELETE, 0));
            Assert.IsFalse(icon.Notify(Shell32.NIM_MODIFY, Shell32.NIF_ICON), "the icon is gone");
            icon.HandleMessage(icon.Window, Win32TrayIcon.TaskbarCreatedMessage, 0, 0);
            Assert.IsTrue(icon.IsAdded);
            Assert.IsTrue(icon.Notify(Shell32.NIM_MODIFY, Shell32.NIF_ICON), "added again");
            Assert.AreEqual(1, platform.TrayIconCount);

            icon.SetImage(null, default);
            Assert.IsFalse(icon.IsAdded, "no image deletes the icon");
            Assert.IsFalse(icon.Notify(Shell32.NIM_MODIFY, Shell32.NIF_ICON));
            Assert.AreEqual(0, platform.TrayIconCount);
            Assert.AreEqual(0, icon.IconHandle);

            icon.SetImage(Picture(size, size), new Size(16, 16));
            Assert.IsTrue(icon.IsAdded);
        }
        finally
        {
            icon.Dispose();
        }

        Assert.IsFalse(icon.IsAdded, "disposing deletes the icon");
        Assert.AreEqual(0, platform.TrayIconCount);
    }
}
