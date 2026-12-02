
namespace Gallery;

/// <summary>The backdrops the gallery's main window can open with, by the names the settings keep.</summary>
public static class Backdrops
{
    /// <summary>The names, in the order the settings page offers them.</summary>
    public static readonly string[] Names = ["Default", "Solid", "Mica Alt", "Acrylic", "Glass"];

    /// <summary>
    /// The window backdrop for a name. "Default" is the gallery's choice per system: Mica on Windows, the window-background
    /// vibrancy material on macOS, the compositor's blur on Linux.
    /// </summary>
    public static Backdrop ForWindow(string name) => name switch
    {
        "Solid" => Backdrop.Solid,
        "Mica Alt" => new Backdrop { Windows = WindowsBackdrop.MicaAlt, MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.UnderWindowBackground), Linux = LinuxBackdrop.Blur },
        "Acrylic" => new Backdrop { Windows = WindowsBackdrop.Acrylic, MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.HUDWindow), Linux = LinuxBackdrop.Blur },
        "Glass" => new Backdrop { Windows = WindowsBackdrop.Acrylic, MacOS = MacBackdrop.Glass(), Linux = LinuxBackdrop.Blur },
        _ => new Backdrop { Windows = WindowsBackdrop.Mica, MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground), Linux = LinuxBackdrop.Blur },
    };
}
