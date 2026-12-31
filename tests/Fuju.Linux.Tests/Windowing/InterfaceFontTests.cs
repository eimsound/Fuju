using Fuju.Linux.Platform;
using Fuju.Linux.Typography;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The desktop's interface font and text scale (<see cref="SystemAppearance.InterfaceFontFamily"/>,
/// <see cref="SystemAppearance.TextScale"/>): parsing GNOME's and KDE's settings, and following them through the
/// portal into the platform's text system.
/// </summary>
[TestClass]
public sealed class InterfaceFontTests
{
    [TestMethod]
    public void TheDesktopsFontAndScaleReachTheTextSystemAndAreFollowed()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using AppearanceTests.FakePortal portal = new(bus.Address, new()
        {
            [("org.gnome.desktop.interface", "font-name")] = "DejaVu Sans 11",
            [("org.gnome.desktop.interface", "text-scaling-factor")] = 1.25,
        });
        using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address };
        LinuxTextSystem text = (LinuxTextSystem)platform.TextSystem;
        FontId before = text.ResolveFont(default);
        var buffer = new GlyphBuffer();
        text.ShapeRun("A", new ShapingRun(0, 1, before, 14, 0), buffer);
        ushort glyphA = buffer.Glyphs[0].Glyph;

        SystemAppearance appearance = platform.Appearance;
        Assert.AreEqual("DejaVu Sans", appearance.InterfaceFontFamily);
        Assert.AreEqual(1.25f, appearance.TextScale, "GNOME's factor, at its default size");
        FontId desktop = text.ResolveFont(default);
        Assert.AreEqual("DejaVu Sans", text.FamilyOf(desktop), "a description without a family is the desktop's font");
        Assert.AreEqual("DejaVu Sans", text.FamilyOf(text.ResolveFont(new FontDescriptor("Segoe UI Variable"))), "and so is a family fontconfig does not have");
        Assert.AreNotEqual(before, desktop, "a new id: the old one keeps its face");
        Assert.AreNotEqual(0, text.RasterizeGlyph(before, glyphA, 14, 1, 0, 0, 0).Width, "the old id still draws");

        int changes = 0;
        platform.ObserveAppearance(() => changes++);
        portal.Change("org.gnome.desktop.interface", "font-name", "Liberation Sans Bold 13.75");
        Assert.IsTrue(platform.Pump(() => changes > 0, 5000), "the change was not reported");
        appearance = platform.Appearance;
        Assert.AreEqual("Liberation Sans", appearance.InterfaceFontFamily);
        Assert.AreEqual(1.25f * 1.25f, appearance.TextScale, 1e-4f, "a larger font size scales as well");
        Assert.AreEqual("Liberation Sans", text.FamilyOf(text.ResolveFont(default)));

        // A family fontconfig lacks falls back to sans-serif; the scale stays.
        portal.Change("org.gnome.desktop.interface", "font-name", "No Such Family 11");
        portal.Change("org.gnome.desktop.interface", "text-scaling-factor", 1.0);
        Assert.IsTrue(platform.Pump(() => changes > 2, 5000));
        Assert.AreEqual(0f, platform.Appearance.TextScale, "the defaults: as designed");
        Assert.AreEqual(text.FamilyOf(before), text.FamilyOf(text.ResolveFont(default)));
    }

    [TestMethod]
    public void OnX11GnomesFactorIsLeftToXftDpi()
    {
        using Xvfb x = new();
        using PrivateBus bus = new();
        using AppearanceTests.FakePortal portal = new(bus.Address, new()
        {
            [("org.gnome.desktop.interface", "text-scaling-factor")] = 1.5,
            [("org.gnome.desktop.interface", "font-name")] = "Cantarell 11",
        });
        using LinuxPlatform platform = new(null, LinuxBackend.X11, x.ConnectionName) { SessionBusAddress = bus.Address };
        Assert.AreEqual(0f, platform.Appearance.TextScale, "GNOME folds the factor into Xft/DPI, the X11 window scale: applied once");
    }
}
