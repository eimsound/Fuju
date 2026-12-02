using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("info-bar", "Info bar", PageGroup.Status, Icon = nameof(FluentIcons.Info20Regular),
    Description = "WinUI's InfoBar: a message about the application's state, in four severities, with an optional action and close button. The application's state decides whether it is shown.",
    Keywords = "infobar info bar message banner alert warning error success notification")]
public sealed partial class InfoBarPage : Component
{
    protected override Node Build() => Column(
            Example<Severities>("info-bar-severities", "The four severities"),
            Example<Closable>("info-bar-closable", "Closable, with an action",
                "The close button asks the application to close it; the application's state hides it."),
            Example<LongMessage>("info-bar-long", "A long message",
                "Title and message share a row while they fit, else the message goes below."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Severities : Component
    {
        protected override Node Build() => Column(
            InfoBar(InfoBarSeverity.Informational, "Update available", "Version 2.1 is ready to install."),
            InfoBar(InfoBarSeverity.Success, "Saved", "Your changes are safe."),
            InfoBar(InfoBarSeverity.Warning, "Offline", "Changes will be sent when you reconnect."),
            InfoBar(InfoBarSeverity.Error, "Sync failed", "The server could not be reached."))
            .Gap(8)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Closable : Component
    {
        [State] public partial bool IsOpen { get; set; } = true;

        [State] public partial int Retries { get; set; }

        protected override Node Build() => Column(
            // InfoBar's own isOpen: would build a new bar each time it opens around the same action node, which can
            // have only one parent; a Show around it creates the action with the bar.
            Show(() => IsOpen, () => InfoBar(InfoBarSeverity.Warning, "Low disk space", "Free some space to keep syncing.",
                closed: () => IsOpen = false,
                action: Button("Retry", () => Retries++))),
            Row(
                Button("Show it again", () => IsOpen = true).Enabled(() => !IsOpen).TestId("info-bar-reopen"),
                Text(() => Retries == 0 ? "" : $"Retried {Retries} times").TestId("info-bar-retries"))
                .Gap(12)
                .AlignItems(Align.Center))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class LongMessage : Component
    {
        protected override Node Build() =>
            InfoBar(InfoBarSeverity.Informational, "Scheduled maintenance",
                "The service will be unavailable on Saturday from two to four in the morning while the database is moved to a new server. Work saved before then is kept.");
    }
}
