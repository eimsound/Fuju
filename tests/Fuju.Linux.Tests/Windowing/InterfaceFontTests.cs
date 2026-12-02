using Fuju.Linux.Platform;
using Fuju.Linux.Typography;
using Fuju.Platform;
using Fuju.Tests.TestFonts;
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
    public void PangoAndQtFontDescriptionsGiveTheFamilyAndSize()
    {
        Assert.AreEqual(("Cantarell", 11f), DesktopAppearance.ParsePango("Cantarell 11"));
        Assert.AreEqual(("Noto Sans", 12f), DesktopAppearance.ParsePango("Noto Sans Bold Italic 12"));
        Assert.AreEqual(("DejaVu Sans", 10.5f), DesktopAppearance.ParsePango("DejaVu Sans Condensed 10.5"));
        Assert.AreEqual(("Adwaita Sans", 11f), DesktopAppearance.ParsePango("Adwaita Sans 11 @wght=400"));
        Assert.AreEqual(("Cantarell", 0f), DesktopAppearance.ParsePango("Cantarell, Noto Sans"));
        Assert.AreEqual(("Cantarell", 7.5f), DesktopAppearance.ParsePango("Cantarell 10px"));
        Assert.AreEqual(((string?)null, 0f), DesktopAppearance.ParsePango(""));
        Assert.AreEqual(("Noto Sans", 10f), DesktopAppearance.ParseQt("Noto Sans,10,-1,5,400,0,0,0,0,0,0,0,0,0,0,1"));
        Assert.AreEqual(("Inter", 0f), DesktopAppearance.ParseQt("Inter,-1,14,5,50,0,0,0,0,0"));
    }

    [TestMethod]
    public void TheDesktopsFontAndScaleReachTheTextSystemAndAreFollowed()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "fuju-fc-" + Environment.ProcessId + "-" + Guid.NewGuid().ToString("N"));
        string fontsDir = Path.Combine(tempDir, "fonts");
        string cacheDir = Path.Combine(tempDir, "cache");
        Directory.CreateDirectory(fontsDir);
        Directory.CreateDirectory(cacheDir);
        File.WriteAllBytes(Path.Combine(fontsDir, "default.ttf"), TestFontBuilder.Face("FujuTestDefault"));
        File.WriteAllBytes(Path.Combine(fontsDir, "a.ttf"), TestFontBuilder.Face("FujuTestA"));
        File.WriteAllBytes(Path.Combine(fontsDir, "b.ttf"), TestFontBuilder.Face("FujuTestB", weight: 700));
        string fcConfig = Path.Combine(tempDir, "fonts.conf");
        File.WriteAllText(fcConfig, $"""
            <?xml version="1.0"?>
            <!DOCTYPE fontconfig SYSTEM "urn:fontconfig:fonts.dtd">
            <fontconfig>
              <dir>{fontsDir}</dir>
              <cachedir>{cacheDir}</cachedir>
              <alias>
                <family>sans-serif</family>
                <prefer><family>FujuTestDefault</family></prefer>
              </alias>
            </fontconfig>
            """);

        string? previousFontconfig = Environment.GetEnvironmentVariable("FONTCONFIG_FILE");
        Environment.SetEnvironmentVariable("FONTCONFIG_FILE", fcConfig);
        try
        {
            using Sway sway = new();
            using PrivateBus bus = new();
            using AppearanceTests.FakePortal portal = new(bus.Address, new()
            {
                [("org.gnome.desktop.interface", "font-name")] = "FujuTestA 11",
                [("org.gnome.desktop.interface", "text-scaling-factor")] = 1.25,
            });
            using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address };
            LinuxTextSystem text = (LinuxTextSystem)platform.TextSystem;
            FontId before = text.ResolveFont(default);
            Assert.AreEqual("FujuTestDefault", text.FamilyOf(before));
            var buffer = new GlyphBuffer();
            text.ShapeRun("A", new ShapingRun(0, 1, before, 14, 0), buffer);
            ushort glyphA = buffer.Glyphs[0].Glyph;

            SystemAppearance appearance = platform.Appearance;
            Assert.AreEqual("FujuTestA", appearance.InterfaceFontFamily);
            Assert.AreEqual(1.25f, appearance.TextScale, "GNOME's factor, at its default size");
            FontId desktop = text.ResolveFont(default);
            Assert.AreEqual("FujuTestA", text.FamilyOf(desktop), "a description without a family is the desktop's font");
            Assert.AreEqual("FujuTestA", text.FamilyOf(text.ResolveFont(new FontDescriptor("Segoe UI Variable"))), "and so is a family fontconfig does not have");
            Assert.AreNotEqual(before, desktop, "a new id: the old one keeps its face");
            Assert.AreNotEqual(0, text.RasterizeGlyph(before, glyphA, 14, 1, 0).Width, "the old id still draws");

            int changes = 0;
            platform.ObserveAppearance(() => changes++);
            portal.Change("org.gnome.desktop.interface", "font-name", "FujuTestB Bold 13.75");
            Assert.IsTrue(platform.Pump(() => changes > 0, 5000), "the change was not reported");
            appearance = platform.Appearance;
            Assert.AreEqual("FujuTestB", appearance.InterfaceFontFamily);
            Assert.AreEqual(1.25f * 1.25f, appearance.TextScale, 1e-4f, "a larger font size scales as well");
            Assert.AreEqual("FujuTestB", text.FamilyOf(text.ResolveFont(default)));

            // A family fontconfig lacks falls back to sans-serif; the scale stays.
            portal.Change("org.gnome.desktop.interface", "font-name", "No Such Family 11");
            portal.Change("org.gnome.desktop.interface", "text-scaling-factor", 1.0);
            Assert.IsTrue(platform.Pump(() => changes > 2, 5000));
            Assert.AreEqual(0f, platform.Appearance.TextScale, "the defaults: as designed");
            Assert.AreEqual(text.FamilyOf(before), text.FamilyOf(text.ResolveFont(default)));
        }
        finally
        {
            Environment.SetEnvironmentVariable("FONTCONFIG_FILE", previousFontconfig);
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    [TestMethod]
    public void KdesGeneralFontWinsAndItsSizeIsTheScale()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using AppearanceTests.FakePortal portal = new(bus.Address, new()
        {
            [("org.kde.kdeglobals.General", "font")] = "DejaVu Sans,12,-1,5,400,0,0,0,0,0,0,0,0,0,0,1",
            [("org.gnome.desktop.interface", "font-name")] = "Cantarell 11",
            [("org.gnome.desktop.interface", "text-scaling-factor")] = 2.0,
            [("org.kde.kdeglobals.KDE", "StartDragDist")] = "15", // KConfig's strings, as xdg-desktop-portal-kde may serve them
            [("org.kde.kdeglobals.KDE", "AnimationDurationFactor")] = "0",
        });
        using LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address };
        SystemAppearance appearance = platform.Appearance;
        Assert.AreEqual("DejaVu Sans", appearance.InterfaceFontFamily);
        Assert.AreEqual(1.2f, appearance.TextScale, 1e-4f, "12 points against Plasma's 10; GNOME's settings do not apply");
        Assert.IsTrue(appearance.ReducesMotion, "animations off, as a string");
        IPlatformWindow window = platform.CreateWindow(new WindowOptions("KDE", new Size(100, 100)), new RecordingEvents());
        Assert.AreEqual(15f, ((IPlatformDragDrop)window).DragThreshold, "StartDragDist, as a string");
        window.Close();
    }

    [TestMethod]
    public void OnWaylandTheDragThresholdIsTheDesktops()
    {
        using Sway sway = new();
        using PrivateBus bus = new();
        using (LinuxPlatform plain = new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address })
        {
            IPlatformWindow window = plain.CreateWindow(new WindowOptions("Plain", new Size(100, 100)), new RecordingEvents());
            Assert.AreEqual(8f, ((IPlatformDragDrop)window).DragThreshold, "without a portal: GTK's default");
            window.Close();
        }

        using AppearanceTests.FakePortal portal = new(bus.Address, new()
        {
            [("org.gnome.desktop.peripherals.mouse", "drag-threshold")] = 12,
        });
        using (LinuxPlatform platform = new(null, LinuxBackend.Wayland, sway.ConnectionName) { SessionBusAddress = bus.Address })
        {
            IPlatformWindow window = platform.CreateWindow(new WindowOptions("GNOME", new Size(100, 100)), new RecordingEvents());
            Assert.AreEqual(12f, ((IPlatformDragDrop)window).DragThreshold, "GNOME's mouse drag-threshold");
            window.Close();
        }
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
