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
