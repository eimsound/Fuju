using Fuju.Linux.Wayland;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The platform's own window frame, on a compositor without xdg-decoration (headless weston, as GNOME's Mutter):
/// it is created, maps with the window, and lays out its parts.
/// </summary>
[TestClass]
public sealed class ClientDecorationTests
{
    [TestMethod]
    public void AWindowOnACompositorWithoutServerDecorationsGetsTheClientFrame()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            WaylandWindow wayland = (WaylandWindow)window;
            Assert.IsNotNull(wayland.Decorations, "weston offers no xdg-decoration, so the platform decorates");
            Assert.AreEqual(new Size(400, 300), window.Size, "the frame adds to the window, not to its content");
            Assert.AreEqual(ClientDecorations.TitleHeight, wayland.Decorations.TitleBarHeight);
            Assert.IsTrue(wayland.Owns(wayland.Decorations.Surface));
            Assert.IsFalse(wayland.IsContentSurface(wayland.Decorations.Surface));
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            window.Close();
            Assert.IsTrue(events.Closed);
        }
    }
}
