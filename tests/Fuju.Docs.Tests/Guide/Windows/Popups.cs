using Fuju;
using static Fuju.UI;

namespace Windows;

// snippet: popup
public sealed partial class ColourPicker : Component
{
    [State] public partial bool Open { get; set; }

    protected override Node Build()
    {
        var choose = Button("Colour", () => Open = true);
        return Row(
            choose,
            ShowPopup(() => Open, () => Text("Red, green, blue").Padding(12).Background(FlyoutStyles.Background),
                new PopupOptions { Anchor = choose, Gap = 4, Dismissed = () => Open = false })
        );
    }
}
// endsnippet: popup

// snippet: popup-material
public sealed partial class Palette : Component
{
    [State] public partial bool Open { get; set; }

    protected override Node Build() =>
        Row(
            Button("Palette", () => Open = true),
            ShowPopup(() => Open, () => Text("Swatches").Padding(12).Background(FlyoutStyles.Background).CornerRadius(8),
                new PopupOptions
                {
                    Margin = 28, // Room for the shadow.
                    Dismissed = () => Open = false,
                    Backdrop = new Backdrop
                    {
                        Windows = WindowsBackdrop.Acrylic,
                        MacOS = MacBackdrop.Glass(MacGlassStyle.Regular),
                        Linux = LinuxBackdrop.Blur,
                        IOS = IOSBackdrop.Glass(IOSGlassStyle.Regular),
                    },
                })
        );
}
// endsnippet: popup-material
