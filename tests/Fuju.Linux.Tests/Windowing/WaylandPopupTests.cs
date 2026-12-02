using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Wayland popups (<c>xdg_popup</c>) on headless sway and weston: placement through the positioner, flips, shrinking,
/// re-placement, transparency, dismissal, closing with the owner, and text input moved into the owner's coordinates.
/// sway places windows at the output's origin without a frame (see <see cref="Sway"/>), so a popup's placement is also
/// its position in grim's screenshot.
/// </summary>
[TestClass]
public sealed class WaylandPopupTests
{
    private static readonly Color Red = new(1, 0, 0, 1);

    /// <summary>A popup's events: a transparent clear and the content as an opaque red quad inside the margin.</summary>
    internal static RecordingEvents PopupEvents(float margin)
    {
        RecordingEvents events = new() { Clear = new Color(0, 0, 0, 0) };
        events.Paint = (scene, scale) =>
        {
            Size size = events.Window!.Size;
            scene.Add(new Quad
            {
                Bounds = new Rect(margin * scale, margin * scale, (size.Width - 2 * margin) * scale, (size.Height - 2 * margin) * scale),
                Background = Red,
            });
        };
        return events;
    }

    internal static void AssertPlacement(PopupPlacement expected, PopupPlacement actual, string message = "") =>
        Assert.AreEqual(Describe(expected), Describe(actual), message);

    internal static string Describe(PopupPlacement p) =>
        p.Bounds.X + "," + p.Bounds.Y + " " + p.Bounds.Width + "x" + p.Bounds.Height + " " + p.Side;

    internal static IPlatformPopup Open(LinuxPlatform platform, IPlatformWindow owner, PopupRequest request, RecordingEvents events)
    {
        IPlatformPopup popup = owner.CreatePopup(request, events) ?? throw new AssertFailedException("no popup");
        events.Window = popup;
        popup.RequestFrame();
        Assert.IsTrue(platform.Pump(() => events.Frames > 0, 5000), "the popup drew no frame");
        Assert.IsTrue(platform.Pump(() => !((LinuxWindow)popup).IsThrottled, 5000), "the compositor never showed the popup");
        return popup;
    }

    [TestMethod]
    public void APopupOpensBelowItsAnchorWithATransparentMargin()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            RecordingEvents popupEvents = PopupEvents(8);
            PopupRequest request = new(new Rect(40, 50, 100, 20), new Size(120, 80)) { Gap = 4, Margin = 8 };
            IPlatformPopup popup = window.CreatePopup(request, popupEvents)!;
            popupEvents.Window = popup;
            AssertPlacement(new PopupPlacement(new Rect(40, 74, 120, 80), PopupSide.Below), popup.Placement, "provisional: where the request puts it");
            Assert.IsFalse(((WaylandWindow)popup).PopupConfigured);
            Assert.AreEqual(new Size(136, 96), popup.Size, "the surface is the content grown by the margin");
            Assert.IsFalse(popup.IsFocused);
            Assert.IsTrue(((Fuju.Wgpu.WgpuRenderer)popup.Renderer).IsTransparent);

            popup.RequestFrame();
            Assert.IsTrue(platform.Pump(() => popupEvents.Frames > 0, 5000), "the popup drew no frame");
            Assert.IsTrue(((WaylandWindow)popup).PopupConfigured, "frames wait for the first configure");
            Assert.IsTrue(platform.Pump(() => !((LinuxWindow)popup).IsThrottled, 5000));
            AssertPlacement(new PopupPlacement(new Rect(40, 74, 120, 80), PopupSide.Below), popup.Placement);
            Assert.AreEqual(0, popupEvents.CloseRequests);

            var shot = sway.Screenshot();
            Assert.AreEqual((255, 0, 0), WaylandWindowTests.PixelAt(shot, 100, 110), "the popup's content");
            Assert.AreEqual((255, 0, 0), WaylandWindowTests.PixelAt(shot, 40, 74), "its first pixel");
            Assert.AreEqual((51, 102, 204), WaylandWindowTests.PixelAt(shot, 36, 70), "the owner shows through the transparent margin");
            Assert.AreEqual((51, 102, 204), WaylandWindowTests.PixelAt(shot, 100, 157), "below the content, in the margin");

            popup.Close();
            Assert.IsTrue(popupEvents.Closed);
            Assert.AreEqual(0, ((LinuxWindow)window).OpenPopupCount);
            Assert.AreEqual(1, platform.Windows.Count);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            shot = sway.Screenshot();
            Assert.AreEqual((51, 102, 204), WaylandWindowTests.PixelAt(shot, 100, 110), "the popup is gone");
            window.Close();
        }
    }

    [TestMethod]
    public void APopupFlipsNearTheOutputsEdgeAndFollowsPlace()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            sway.Message("[app_id=\".*\"] move position 0 400");
            platform.Pump(() => false, 60);

            // The anchor's bottom is at 400 + 270 = 670 on the output: 200 pixels do not fit below, they do above.
            RecordingEvents popupEvents = PopupEvents(8);
            IPlatformPopup popup = Open(platform, window, new PopupRequest(new Rect(40, 250, 100, 20), new Size(120, 200)) { Gap = 4, Margin = 8 }, popupEvents);
            AssertPlacement(new PopupPlacement(new Rect(40, 46, 120, 200), PopupSide.Above), popup.Placement);
            Assert.AreEqual(1, popupEvents.PlacementChanges, "the compositor's flip is reported");

            // Smaller, it fits below again; the compositor's answer comes later.
            popup.Place(new PopupRequest(new Rect(40, 250, 100, 20), new Size(150, 50)) { Gap = 4, Margin = 8 });
            Assert.AreEqual(new Size(166, 66), popup.Size, "the new size applies at once");
            Assert.AreEqual((new Size(166, 66), 1f), popupEvents.Resizes[^1]);
            uint version = ((WaylandWindow)popup).PopupVersion;
            if (version < 3)
            {
                // xdg_popup.reposition is since version 3: the popup keeps its place; only its size followed.
                AssertPlacement(new PopupPlacement(new Rect(40, 46, 150, 50), PopupSide.Above), popup.Placement, "where it was, version " + version);
                window.Close();
                Assert.Inconclusive("The compositor's xdg_wm_base is version " + version + ", without reposition.");
            }
            int configures = ((WaylandWindow)popup).PopupConfigures;
            Assert.IsTrue(platform.Pump(() => ((WaylandWindow)popup).PopupConfigures > configures, 5000), "the compositor did not answer the reposition (version " + version + ")");
            AssertPlacement(new PopupPlacement(new Rect(40, 274, 150, 50), PopupSide.Below), popup.Placement);

            // Taller than the output: it shrinks (and slides) into it.
            popup.Place(new PopupRequest(new Rect(40, 250, 100, 20), new Size(150, 2000)) { Gap = 4, Margin = 8 });
            Assert.IsTrue(platform.Pump(() => popupEvents.PlacementChanges == 2, 5000), "the shrunk placement was not reported");
            Rect bounds = popup.Placement.Bounds;
            Assert.IsTrue(bounds.Height <= 768, "shrunk to the output: " + bounds.Height);
            Assert.IsTrue(bounds.Y >= -400, "inside the output");
            Assert.AreEqual(bounds.Height + 16, popup.Size.Height, "the surface follows the configured size");
            window.Close();
            Assert.IsTrue(popupEvents.Closed, "the popup closes with its owner");
        }
    }

    [TestMethod]
    public void PopupsCloseBeforeTheirOwnersChildrenFirst()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            List<string> order = [];
            events.ClosedCallback = () => order.Add("window");
            RecordingEvents first = PopupEvents(0);
            first.ClosedCallback = () => order.Add("popup");
            IPlatformPopup popup = Open(platform, window, new PopupRequest(new Rect(10, 10, 50, 20), new Size(150, 100)), first);
            RecordingEvents second = PopupEvents(0);
            second.ClosedCallback = () => order.Add("nested");
            IPlatformPopup nested = Open(platform, popup, new PopupRequest(new Rect(150, 0, 0, 30), new Size(80, 60), PopupSide.Right), second);
            AssertPlacement(new PopupPlacement(new Rect(150, 0, 80, 60), PopupSide.Right), nested.Placement, "relative to its owner, a popup");

            var shot = sway.Screenshot();
            Assert.AreEqual((255, 0, 0), WaylandWindowTests.PixelAt(shot, 10 + 150 + 40, 30 + 30), "the nested popup is beside its owner");
            window.Close();
            CollectionAssert.AreEqual(new[] { "nested", "popup", "window" }, order);
            Assert.AreEqual(0, platform.Windows.Count);
        }
    }

    [TestMethod]
    public void APopupsTextInputIsAppliedByItsOwnerInTheOwnersCoordinates()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            LinuxWindow owner = (LinuxWindow)window;
            TextInputState own = new(true, new Rect(5, 5, 1, 16), default);
            window.SetTextInput(own);
            IPlatformPopup popup = Open(platform, window, new PopupRequest(new Rect(40, 50, 100, 20), new Size(120, 80)) { Gap = 4, Margin = 8 }, PopupEvents(8));
            popup.SetTextInput(new TextInputState(true, new Rect(18, 13, 1, 16), default));
            // The surface's origin is the content's (40, 74) less the margin.
            Assert.AreEqual(new Rect(50, 79, 1, 16), owner.TextInput.CaretBounds);

            window.SetTextInput(new TextInputState(true, new Rect(7, 7, 1, 16), default));
            Assert.AreEqual(new Rect(50, 79, 1, 16), owner.TextInput.CaretBounds, "the popup's state applies while it takes text");
            popup.SetTextInput(TextInputState.Inactive);
            Assert.AreEqual(new Rect(7, 7, 1, 16), owner.TextInput.CaretBounds, "then the owner's own again");

            popup.SetTextInput(new TextInputState(true, new Rect(0, 0, 1, 16), default));
            popup.Close();
            Assert.AreEqual(new Rect(7, 7, 1, 16), owner.TextInput.CaretBounds, "and when the popup closes");
            window.Close();
        }
    }

    [TestMethod]
    public void TheOwnerBeingResizedDismissesItsPopups()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            RecordingEvents popupEvents = PopupEvents(0);
            Open(platform, window, new PopupRequest(new Rect(40, 50, 100, 20), new Size(120, 80)), popupEvents);
            sway.Message("[app_id=\".*\"] resize set width 520 px height 330 px");
            Assert.IsTrue(platform.Pump(() => popupEvents.CloseRequests > 0, 5000), "no close request");
            Assert.IsFalse(popupEvents.Closed, "the core closes it");
            window.Close();
        }
    }

    [TestMethod]
    public void OnWestonAPopupIsPlacedBelowItsAnchorUnderThePlatformsTitleBar()
    {
        using Weston weston = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(weston);
        using (platform)
        {
            Assert.IsNotNull(((WaylandWindow)window).Decorations, "weston has client-side decorations");
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            RecordingEvents popupEvents = PopupEvents(8);
            IPlatformPopup popup = Open(platform, window, new PopupRequest(new Rect(40, 50, 100, 20), new Size(120, 80)) { Gap = 4, Margin = 8 }, popupEvents);
            // The positioner works in window-geometry coordinates, which start at the title bar: the content's are kept.
            AssertPlacement(new PopupPlacement(new Rect(40, 74, 120, 80), PopupSide.Below), popup.Placement);
            Assert.AreEqual(0, popupEvents.PlacementChanges);

            RecordingEvents nestedEvents = PopupEvents(0);
            IPlatformPopup nested = Open(platform, popup, new PopupRequest(new Rect(136, 8, 0, 20), new Size(60, 40), PopupSide.Right), nestedEvents);
            AssertPlacement(new PopupPlacement(new Rect(136, 8, 60, 40), PopupSide.Right), nested.Placement);

            // Maximising the owner dismisses its popup (and the core closes that popup's own with it).
            window.SetState(WindowState.Maximized);
            Assert.IsTrue(platform.Pump(() => popupEvents.CloseRequests > 0, 5000), "no close request; state " + window.State);
            Assert.AreEqual(WindowState.Maximized, window.State);
            window.Close();
            Assert.IsTrue(nestedEvents.Closed && popupEvents.Closed);
        }
    }
}
