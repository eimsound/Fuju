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

    [TestMethod]
    public void AWindowOnSwayHasServerSideDecorations()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            Assert.IsNull(((WaylandWindow)window).Decorations);
            window.Close();
        }
    }

    [TestMethod]
    public void TheFrameIsHitTestedIntoTitleButtonsEdgesAndCorners()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            ClientDecorations frame = ((WaylandWindow)window).Decorations!;
            const int m = ClientDecorations.Margin;
            const int t = ClientDecorations.TitleHeight;
            const int w = 400 + 2 * m;
            const int h = 300 + t + 2 * m;
            Assert.AreEqual(ClientDecorations.Part.Title, frame.HitTest(new Point(m + 50, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Close, frame.HitTest(new Point(w - m - 10, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Maximize, frame.HitTest(new Point(w - m - ClientDecorations.ButtonWidth - 10, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Minimize, frame.HitTest(new Point(w - m - 2 * ClientDecorations.ButtonWidth - 10, m + 10)));
            Assert.AreEqual(ClientDecorations.Part.Top, frame.HitTest(new Point(w / 2, 2)));
            Assert.AreEqual(ClientDecorations.Part.Bottom, frame.HitTest(new Point(w / 2, h - 2)));
            Assert.AreEqual(ClientDecorations.Part.Left, frame.HitTest(new Point(2, h / 2)));
            Assert.AreEqual(ClientDecorations.Part.Right, frame.HitTest(new Point(w - 2, h / 2)));
            Assert.AreEqual(ClientDecorations.Part.TopLeft, frame.HitTest(new Point(2, 2)));
            Assert.AreEqual(ClientDecorations.Part.TopLeft, frame.HitTest(new Point(m + 4, 2)), "the corner reaches along the edge");
            Assert.AreEqual(ClientDecorations.Part.BottomRight, frame.HitTest(new Point(w - 2, h - 2)));
            Assert.AreEqual(ClientDecorations.Part.TopRight, frame.HitTest(new Point(w - 2, 2)));
            Assert.AreEqual(ClientDecorations.Part.BottomLeft, frame.HitTest(new Point(2, h - 2)));
            Assert.AreEqual(ClientDecorations.Part.None, frame.HitTest(new Point(w / 2, m + t + 100)), "the content is not the frame's");
            window.Close();
        }
    }
}
