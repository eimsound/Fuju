using System.Diagnostics;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Headless Mutter (GNOME's compositor): a virtual monitor on a surfaceless renderer without a GPU, inside a D-Bus
/// session of its own. Mutter 51 implements <c>ext-background-effect-v1</c> and always reports the blur capability,
/// so it is the compositor with a blur that runs headless (KWin's software renderer leaves its blur off, and
/// the others need a GPU). It has no screen copy protocol, so pixels are not read back.
/// </summary>
internal sealed class Mutter : DisplayServer
{
    private readonly string _socket;

    public Mutter()
    {
        if (!File.Exists("/usr/bin/mutter"))
            Assert.Inconclusive("mutter is not installed in this image.");
        _socket = System.IO.Path.Combine(RuntimeDirectory, "wayland-mutter");
        Process mutter = Start("dbus-run-session", "-- mutter --headless --virtual-monitor 1024x768 --wayland --no-x11 --wayland-display=wayland-mutter");
        WaitUntil(() => File.Exists(_socket), mutter, "mutter");
    }

    public override string ConnectionName => _socket;

    public override (string Name, string Value)[] ClientEnvironment() => [("WAYLAND_DISPLAY", _socket)];
}
