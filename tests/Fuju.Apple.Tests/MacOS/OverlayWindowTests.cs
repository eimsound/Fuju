using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// The overlay controls on real windows, for what only the system shows: a menu and its submenu as panels that reach
/// past their owner's frame, the owner's key status unchanged, the keyboard routed into the menu, a tooltip's panel.
/// </summary>
[TestClass]
public sealed class OverlayWindowTests
{
    private static readonly nint SelFrame = ObjC.Sel("frame"u8);
    private static readonly nint SelIsKeyWindow = ObjC.Sel("isKeyWindow"u8);
    private static readonly nint SelParentWindow = ObjC.Sel("parentWindow"u8);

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
        }, TimeSpan.FromSeconds(30));
    }

    [TestMethod]
    public void AMenuAndItsSubmenuReachPastTheWindowWithoutTakingItsKeyStatus()
    {
        using ApplePlatform platform = new();
        string? failure = null;
        bool done = false;
        IDisposable? waitRoot = null, waitMenu = null, waitSub = null;
        try
        {
            Run(platform, () =>
            {
                WindowHost host = WindowHost.Open(platform, new Window("Menu", new Size(200, 120), () => Column(
                    Spacer().Height(80),
                    Button("Menu").MenuFlyout(MenuFlyoutItem("One", () => { }), MenuFlyoutSubItem("More", MenuFlyoutItem("Two", () => { }), MenuFlyoutItem("Three", () => { }))))));
                waitRoot = RunLoopTimer.When(() => host.Root?.Size.Width > 0, () =>
                {
                    var window = (MacWindow)host.Window;
                    bool keyBefore = Msg.Bool(window.NativeWindow, SelIsKeyWindow) != 0;
                    ((IWindowEvents)host).OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Tab, Key.Tab, KeyModifiers.None));
                    ((IWindowEvents)host).OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None));
                    waitMenu = RunLoopTimer.When(
                        () => host.OpenPopupHosts.Count == 1 && ((MacWindow)host.OpenPopupHosts[0].Window).PopupShown,
                        () =>
                        {
                            try
                            {
                                WindowHost menu = host.OpenPopupHosts[0];
                                var panel = (MacWindow)menu.Window;
                                CGRect owner = Msg.Rect(window.NativeWindow, SelFrame);
                                CGRect popup = Msg.Rect(panel.NativeWindow, SelFrame);
                                if (popup.Origin.Y >= owner.Origin.Y)
                                    failure = "the menu does not reach below the window's frame";
                                if (Msg.Id(panel.NativeWindow, SelParentWindow) != window.NativeWindow)
                                    failure = "the menu is not a child of its window";
                                if ((Msg.Bool(window.NativeWindow, SelIsKeyWindow) != 0) != keyBefore)
                                    failure = "the window's key status changed";

                                // The keyboard goes to the menu: down twice reaches More, the right arrow opens its submenu.
                                ((IWindowEvents)host).OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.ArrowDown, Key.FromNamed(NamedKey.ArrowDown), KeyModifiers.None));
                                ((IWindowEvents)host).OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.ArrowRight, Key.FromNamed(NamedKey.ArrowRight), KeyModifiers.None));
                            }
                            catch (Exception e)
                            {
                                failure = e.ToString();
                            }

                            if (host.OpenPopupHosts.Count == 0)
                            {
                                host.Close();
                                return;
                            }

                            WindowHost openedMenu = host.OpenPopupHosts[0];
                            waitSub = RunLoopTimer.When(
                                () => openedMenu.OpenPopupHosts.Count == 1 && ((MacWindow)openedMenu.OpenPopupHosts[0].Window).PopupShown,
                                () =>
                                {
                                    try
                                    {
                                        WindowHost menu = host.OpenPopupHosts[0];
                                        if (menu.OpenPopupHosts.Count != 1)
                                        {
                                            failure ??= "the submenu did not open";
                                        }
                                        else
                                        {
                                            var sub = (MacWindow)menu.OpenPopupHosts[0].Window;
                                            CGRect m = Msg.Rect(((MacWindow)menu.Window).NativeWindow, SelFrame);
                                            CGRect s = Msg.Rect(sub.NativeWindow, SelFrame);
                                            if (s.Origin.X <= m.Origin.X)
                                                failure ??= "the submenu is not at the menu's end side";
                                            if ((Msg.Bool(window.NativeWindow, SelIsKeyWindow) != 0) != keyBefore)
                                                failure ??= "the window's key status changed with the submenu";
                                        }

                                        done = true;
                                    }
                                    catch (Exception e)
                                    {
                                        failure ??= e.ToString();
                                    }

                                    host.Close();
                                });
                        });
                });
            });
        }
        finally
        {
            MainThread.Invoke(() =>
            {
                waitSub?.Dispose();
                waitMenu?.Dispose();
                waitRoot?.Dispose();
            }, TimeSpan.FromSeconds(10));
        }
        Assert.IsNull(failure, failure);
        Assert.IsTrue(done);
    }
}
