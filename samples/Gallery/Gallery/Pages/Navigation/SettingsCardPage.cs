using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("settings-card", "Settings card", PageGroup.Navigation, Icon = nameof(FluentIcons.Options20Regular),
    Description = "The Windows Community Toolkit's SettingsCard and SettingsExpander: a row of a settings page with the control it is about at its end, and a card that expands to more rows.",
    Keywords = "settings card expander preferences row toggle")]
public sealed partial class SettingsCardPage : Component
{
    protected override Node Build() => Column(
            Example<Network>("settings-cards", "Cards, and an expander over a list",
                "A description and an icon take any content; the expander's rows follow the application's list."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Network : Component
    {
        private StateList<string> Servers { get; } = ["one.example.com", "two.example.com"];

        [State] public partial bool Wifi { get; set; } = true;

        protected override Node Build() => Column(
            SettingsCard("Wi-Fi", Slot(() => Wifi ? "Connected" : "Off"),
                icon: Slot(() => Wifi ? FluentIcons.Wifi120Regular : FluentIcons.WifiOff20Regular),
                content: ToggleSwitch(() => Wifi, v => Wifi = v).AccessibleName("Wi-Fi")),
            SettingsExpander("DNS servers", () => Servers, server => server,
                server => SettingsCard(server, content: Button("Remove", () => Servers.Remove(server)).AccessibleName("Remove " + server)),
                description: Slot(() => $"{Servers.Count} servers"),
                headerContent: Button("Add", () => Servers.Add($"server{Servers.Count + 1}.example.com"))))
            .Gap(4)
            .AlignItems(Align.Stretch)
            .TestId("settings-card-network");
    }
}
