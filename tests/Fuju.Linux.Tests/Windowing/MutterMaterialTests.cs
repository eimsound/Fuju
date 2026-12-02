using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The compositor's blur behind a material, against headless Mutter (which advertises <c>ext-background-effect-v1</c>
/// with the blur capability): a window with <see cref="LinuxBackdrop.Blur"/> reports <see cref="MaterialSupport.Blur"/>
/// once Mutter's capabilities arrive, and setting and removing the region is accepted without a protocol error. The blur
/// itself cannot be seen here: headless Mutter renders no output that a screenshot could read.
/// </summary>
[TestClass]
public sealed class MutterMaterialTests
{
    /// <summary>Headless Mutter on a session bus of its own.</summary>
    private sealed class Mutter : DisplayServer
    {
        private readonly string _socket;

        public Mutter()
        {
            _socket = System.IO.Path.Combine(RuntimeDirectory, "wayland-m");
            var process = Start("dbus-run-session", "-- mutter --headless --wayland --no-x11 --virtual-monitor 1024x768 --wayland-display=wayland-m");
            WaitUntil(() => File.Exists(_socket), process, "mutter");
        }

        public override string ConnectionName => _socket;

        public override (string Name, string Value)[] ClientEnvironment() => [("WAYLAND_DISPLAY", _socket)];
    }

    [TestMethod]
    public void ABlurredWindowIsSupportedAndItsRegionAccepted()
    {
        if (!File.Exists("/usr/bin/mutter"))
            Assert.Inconclusive("mutter is not installed here.");
        using var mutter = new Mutter();
        var blur = new Backdrop { Linux = LinuxBackdrop.Blur };
        LinuxPlatform platform = new(new BoxTextSystemForMutter(), LinuxBackend.Wayland, mutter.ConnectionName);
        using (platform)
        {
            var events = new RecordingEvents();
            IPlatformWindow window = platform.CreateWindow(new WindowOptions("Blur", new Size(200, 150)) { Backdrop = blur }, events);
            events.Window = window;
            window.RequestFrame();
            Assert.IsTrue(platform.Pump(() => events.Frames > 0, 10_000), "no frame on mutter: " + mutter.Log);

            // The first question binds the manager; the answer comes with Mutter's capabilities event.
            window.GetMaterialSupport(blur);
            Assert.IsTrue(platform.Pump(() => window.GetMaterialSupport(blur) == MaterialSupport.Blur, 5000),
                "mutter's blur capability was not reported: " + mutter.Log);
            Assert.AreEqual(MaterialSupport.None, window.GetMaterialSupport(Backdrop.Solid));

            window.SetMaterial(new MaterialRequest(blur, new Rect(10, 10, 120, 80), new CornerRadii(8, 8, 8, 8)));
            window.RequestFrame();
            platform.Pump(static () => false, 80);
            window.SetMaterial(new MaterialRequest(blur, new Rect(10, 10, 120, 80), new CornerRadii(8, 8, 8, 8)) { Opacity = 0 });
            window.RequestFrame();
            platform.Pump(static () => false, 80);
            Assert.IsFalse(window.Renderer is null, "the connection survived the requests (a protocol error would end it)");
            window.Close();
            Assert.IsTrue(events.Closed);
        }
    }

    /// <summary>No text is drawn; the window only clears.</summary>
    private sealed class BoxTextSystemForMutter : Fuju.Typography.ITextSystem
    {
        public Fuju.Typography.FontId ResolveFont(in Fuju.Typography.FontDescriptor descriptor) => default;

        public Fuju.Typography.FontMetrics GetFontMetrics(Fuju.Typography.FontId font, float size) => new(size, size / 4, 0, 1, 1, size / 3, 1);

        public void ShapeRun(ReadOnlySpan<char> text, in Fuju.Typography.ShapingRun run, Fuju.Typography.GlyphBuffer output) => output.EndRun(0);

        public Fuju.Typography.GlyphBitmap RasterizeGlyph(Fuju.Typography.FontId font, ushort glyph, float size, float scale, float subpixelX) => new(0, 0, 0, 0, []);
    }
}
