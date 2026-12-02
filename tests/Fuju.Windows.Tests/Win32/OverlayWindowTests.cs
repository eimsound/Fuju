using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using static Fuju.UI;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The overlay controls on real windows, for what only the system shows: a menu and its submenu as owned windows that
/// reach past their owner's rectangle, the foreground window unchanged, the keyboard routed into the menu.
/// </summary>
[TestClass]
public sealed unsafe partial class OverlayWindowTests
{
    [LibraryImport("user32")]
    private static partial nint GetWindow(nint window, uint command);

    private const uint GW_OWNER = 4;

    [TestMethod]
    public void AMenuAndItsSubmenuReachPastTheWindowWithoutTakingTheForeground()
    {
        InteractiveSession.Require();
        string? failure = null;
        bool done = false;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Timer? first = null, second = null, third = null;
            Loop.Run(platform, () =>
            {
                nint foreground = GetForegroundWindow();
                WindowHost host = WindowHost.Open(platform, new Window("Menu", new Size(200, 120), () => Column(
                    Spacer().Height(80),
                    Button("Menu").MenuFlyout(MenuFlyoutItem("One", () => { }), MenuFlyoutSubItem("More", MenuFlyoutItem("Two", () => { }), MenuFlyoutItem("Three", () => { }))))));
                var events = (IWindowEvents)host;
                first = Loop.After(platform, 300, () =>
                {
                    events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Tab, Key.Tab, KeyModifiers.None));
                    events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None));
                    second = Loop.After(platform, 400, () =>
                    {
                        try
                        {
                            var window = (Win32Window)host.Window;
                            var menu = (Win32Window)host.OpenPopupHosts[0].Window;
                            RECT owner, popup;
                            GetWindowRect(window.NativeWindow, &owner);
                            GetWindowRect(menu.NativeWindow, &popup);
                            if (popup.Bottom <= owner.Bottom)
                                failure = "the menu does not reach below the window";
                            if (GetWindow(menu.NativeWindow, GW_OWNER) != window.NativeWindow)
                                failure = "the menu is not owned by its window";
                            if (GetForegroundWindow() != foreground)
                                failure = "the foreground window changed";
                            events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.ArrowDown, Key.FromNamed(NamedKey.ArrowDown), KeyModifiers.None));
                            events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.ArrowRight, Key.FromNamed(NamedKey.ArrowRight), KeyModifiers.None));
                        }
                        catch (Exception e)
                        {
                            failure = e.ToString();
                        }

                        third = Loop.After(platform, 400, () =>
                        {
                            try
                            {
                                WindowHost menuHost = host.OpenPopupHosts[0];
                                if (menuHost.OpenPopupHosts.Count != 1)
                                {
                                    failure ??= "the submenu did not open";
                                }
                                else
                                {
                                    RECT m, s;
                                    GetWindowRect(((Win32Window)menuHost.Window).NativeWindow, &m);
                                    GetWindowRect(((Win32Window)menuHost.OpenPopupHosts[0].Window).NativeWindow, &s);
                                    if (s.Left <= m.Left)
                                        failure ??= "the submenu is not at the menu's end side";
                                }

                                if (GetForegroundWindow() != foreground)
                                    failure ??= "the foreground window changed with the submenu";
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
            first?.Dispose();
            second?.Dispose();
            third?.Dispose();
        });
        Assert.IsNull(failure, failure);
        Assert.IsTrue(done);
    }
}
