using Fuju.Linux.Platform;
using Fuju.Linux.X11;
using Fuju.Linux.X11.Interop;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// System materials on Linux: the rounded region compositors are given, detection on compositors without a blur
/// (headless sway, Xvfb: the core then paints the solid fallback colour), and KWin's X11 property, driven by a stand-in
/// for KWin's announcement on the root window. No headless compositor here blurs, so the blur itself is not
/// seen.
/// </summary>
[TestClass]
public sealed unsafe class MaterialTests
{
    private static RegionRect[] Region(Rect bounds, CornerRadii radii)
    {
        float radius = Math.Max(Math.Max(radii.TopLeft, radii.TopRight), Math.Max(radii.BottomLeft, radii.BottomRight));
        var rects = new RegionRect[MaterialRegion.Capacity(radius)];
        int count = MaterialRegion.Build(bounds, radii, rects);
        return rects[..count];
    }

    private static bool InsideRoundedRect(Rect b, float r, float x, float y)
    {
        if (x < b.X || y < b.Y || x > b.X + b.Width || y > b.Y + b.Height)
            return false;
        float cx = Math.Clamp(x, b.X + r, b.X + b.Width - r), cy = Math.Clamp(y, b.Y + r, b.Y + b.Height - r);
        float dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= r * r + 1e-3f;
    }

    [TestMethod]
    public void ARoundedRectangleBecomesRowsThatStayInsideItsCorners()
    {
        Rect b = new(29, 29, 120, 80);
        RegionRect[] rects = Region(b, new CornerRadii(7));
        Assert.IsLessThanOrEqualTo(2 * 7 + 1, rects.Length, "at most seven rows per corner and the band between");
        Assert.IsGreaterThan(3, rects.Length);
        long area = 0;
        foreach (RegionRect r in rects)
        {
            area += (long)r.Width * r.Height;
            foreach ((float x, float y) in new[] { ((float)r.X, (float)r.Y), (r.X + r.Width, r.Y), (r.X, r.Y + r.Height), (r.X + r.Width, (float)r.Y + r.Height) })
                Assert.IsTrue(InsideRoundedRect(b, 7, x, y), "corner " + x + "," + y + " of " + r + " is outside the rounded rectangle");
        }

        float full = b.Width * b.Height, rounded = full - (4 - MathF.PI) * 49;
        Assert.IsGreaterThan(rounded - 2 * 120, (float)area, "close to the rounded area");
        Assert.IsLessThanOrEqualTo(rounded, (float)area);
        Assert.AreEqual(new RegionRect(29, 36, 120, 66), rects.MaxBy(r => r.Height), "one rectangle between the corners");
    }

    [TestMethod]
    public void SquareCornersAreOneRectangleAndFractionalEdgesShrinkInwards()
    {
        CollectionAssert.AreEqual(new[] { new RegionRect(11, 6, 99, 50) }, Region(new Rect(10.5f, 5.2f, 100, 50.9f), default));
        Assert.IsEmpty(Region(new Rect(0, 0, 0, 10), new CornerRadii(4)));
    }

    [TestMethod]
    public void UnequalCornersAreEachFollowedAndOversizedRadiiClamped()
    {
        Rect b = new(0, 0, 40, 20);
        RegionRect[] rects = Region(b, new CornerRadii(8, 0, 0, 0));
        Assert.AreEqual(new RegionRect(8, 0, 32, 1), rects[0], "the top row starts after the top-left radius and reaches the square top-right corner");
        Assert.AreEqual(40, rects[^1].X + rects[^1].Width);
        Assert.AreEqual(0, rects[^1].X, "the square bottom-left corner");
        RegionRect[] pill = Region(new Rect(0, 0, 40, 10), new CornerRadii(30));
        Assert.IsTrue(pill.All(r => r.X >= 0 && r.X + r.Width <= 40 && r.Y >= 0 && r.Y + r.Height <= 10), "radii larger than the box are scaled down as the painter does");
        Assert.IsNotEmpty(pill);
    }

    [TestMethod]
    public void OnACompositorWithoutBlurThereIsNoMaterial()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(sway);
        using (platform)
        {
            Assert.AreEqual(MaterialSupport.None, window.GetMaterialSupport(FlyoutStyles.MenuBackdrop));
            window.SetMaterial(new MaterialRequest(FlyoutStyles.MenuBackdrop, new Rect(10, 10, 100, 50), new CornerRadii(7)));
            Assert.IsNull(((Fuju.Linux.Wayland.WaylandDisplay)platform.Connection).GetBackgroundEffects(), "sway offers no ext_background_effect_manager_v1");
        }
    }

    [TestMethod]
    public void MutterOffersTheBlurAndTheBindingReceivesItsCapability()
    {
        using Mutter mutter = new();
        LinuxPlatform platform = new(null, LinuxBackend.Wayland, mutter.ConnectionName);
        using (platform)
        {
            RecordingEvents events = new();
            IPlatformWindow window = platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 150)) { ShowInactive = true }, events);
            events.Window = window;
            Fuju.Linux.Wayland.WaylandDisplay.BackgroundEffects? effects = ((Fuju.Linux.Wayland.WaylandDisplay)platform.Connection).GetBackgroundEffects();
            Assert.IsNotNull(effects, "Mutter 51 advertises ext_background_effect_manager_v1:\n" + mutter.Log);
            Assert.IsTrue(platform.Pump(() => effects.CanBlur, 5000), "and reports the blur capability once it is bound (no round trip: it arrives with the next dispatch)");

            // A window's surface without alpha (all of them until transparent surfaces land) asks for no material.
            Assert.AreEqual(MaterialSupport.None, window.GetMaterialSupport(FlyoutStyles.FlyoutBackdrop));
            window.Close();
        }
    }

    [TestMethod]
    public void KWinsAnnouncementOnTheRootTurnsTheX11BlurOnAndTheRegionIsItsProperty()
    {
        using Xvfb x = new();
        LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName);
        using (platform)
        {
            RecordingEvents events = new();
            var window = (X11Window)platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 150)) { ShowInactive = true }, events);
            events.Window = window;
            var display = (X11Display)platform.Connection;
            Assert.AreEqual(MaterialSupport.None, window.GetMaterialSupport(FlyoutStyles.MenuBackdrop), "no compositor: the fallback colour");
            X11Display.KdeBlur blur = display.GetKdeBlur();
            Assert.IsFalse(blur.CanBlur);
            Assert.AreNotEqual(0u, blur.Atom);

            int changes = 0;
            blur.Watch(() => changes++);
            byte announce = 0;
            display.SetProperty(display.Root, blur.Atom, blur.Atom, 8, 1, &announce); // What KWin writes while its blur effect is loaded.
            display.Flush();
            Assert.IsTrue(platform.Pump(() => changes > 0, 5000), "the root's PropertyNotify reaches the watchers");
            Assert.IsTrue(blur.CanBlur);

            blur.SetRegion(window.Id, new Rect(28, 28, 100, 60), new CornerRadii(7));
            display.Flush();
            byte[]? value = display.ReadProperty(window.Id, blur.Atom, Xcb.AtomCardinal, out uint type);
            Assert.IsNotNull(value);
            Assert.AreEqual(Xcb.AtomCardinal, type);
            uint[] numbers = new uint[value.Length / 4];
            Buffer.BlockCopy(value, 0, numbers, 0, value.Length);
            RegionRect[] expected = Region(new Rect(28, 28, 100, 60), new CornerRadii(7));
            Assert.HasCount(expected.Length * 4, numbers);
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], new RegionRect((int)numbers[4 * i], (int)numbers[4 * i + 1], (int)numbers[4 * i + 2], (int)numbers[4 * i + 3]));

            blur.SetRegion(window.Id, default, default);
            display.Flush();
            Assert.IsNull(display.ReadProperty(window.Id, blur.Atom, Xcb.AtomAny, out _), "an empty region deletes the property, which would otherwise blur the whole window");

            Xcb.DeleteProperty(display.Connection, display.Root, blur.Atom); // KWin unloads its blur effect.
            display.Flush();
            Assert.IsTrue(platform.Pump(() => changes > 1, 5000));
            Assert.IsFalse(blur.CanBlur);
            window.Close();
        }
    }
}
