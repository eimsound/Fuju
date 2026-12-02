using Fuju;
using static Fuju.UI;

namespace Windows;

public static class MaterialWindows
{
    public static Window Mica() =>
        // snippet: window-material
        new Window("Notes", () => new Editor())
        {
            Backdrop = new Backdrop
            {
                Windows = WindowsBackdrop.Mica,
                MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground),
            },
        };
        // endsnippet: window-material

    public static Window Clear() =>
        // snippet: transparent
        new Window("Overlay", new Size(300, 120), () => Text("Recording").Padding(12).Background(Color.Rgb(0, 0, 0)))
        {
            Backdrop = Backdrop.Transparent,
        };
        // endsnippet: transparent
}
