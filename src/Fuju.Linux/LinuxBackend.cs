namespace Fuju.Linux;

/// <summary>The window system a <see cref="LinuxPlatform"/> talks to.</summary>
public enum LinuxBackend
{
    /// <summary>Wayland, through libwayland-client.</summary>
    Wayland,

    /// <summary>X11, through libxcb (Xlib opens the connection).</summary>
    X11,
}
