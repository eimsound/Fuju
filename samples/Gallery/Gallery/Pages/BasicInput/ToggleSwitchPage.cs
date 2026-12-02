using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("toggle-switch", "Toggle switch", PageGroup.BasicInput, Icon = nameof(FluentIcons.ToggleRight20Regular), Order = 3,
    Description = "An on and off setting that takes effect at once: with a header, with its own on and off labels, disabled. Drag the knob, or click.",
    Keywords = "toggle switch on off setting")]
public sealed partial class ToggleSwitchPage : Component
{
    protected override Node Build() => Column(
            Example<Basic>("toggle-switch-basic", "A toggle switch", "Click it, press Space, or drag the knob past halfway."),
            Example<Labels>("toggle-switch-labels", "A header and labels of its own"),
            Example<Disabled>("toggle-switch-disabled", "Disabled, off and on"))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Basic : Component
    {
        [State] public partial bool WiFi { get; set; }

        protected override Node Build() => Column(
            ToggleSwitch(() => WiFi, v => WiFi = v).AccessibleName("Wi-Fi").TestId("toggle-wifi"),
            Text(() => WiFi ? "Wi-Fi is on" : "Wi-Fi is off").TestId("toggle-wifi-state"))
            .Gap(4);
    }

    [Example]
    public sealed partial class Labels : Component
    {
        [State] public partial bool Dark { get; set; }

        protected override Node Build() =>
            Column(
                ToggleSwitch("Dark preview", () => Dark, v => Dark = v, onContent: "Dark", offContent: "Light"),
                Text("This box follows the switch").Padding(12).Background(FluentColors.LayerFillColorDefault)
                    .Theme(() => Dark ? ThemeVariant.Dark : ThemeVariant.Light))
            .Gap(8);
    }

    [Example]
    public sealed partial class Disabled : Component
    {
        protected override Node Build() => Row(
            ToggleSwitch("Off and disabled", () => false, _ => { }).Enabled(false),
            ToggleSwitch("On and disabled", () => true, _ => { }).Enabled(false))
            .Gap(24);
    }
}
