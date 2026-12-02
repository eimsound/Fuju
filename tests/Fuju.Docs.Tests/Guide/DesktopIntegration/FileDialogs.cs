using Fuju;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: open
public sealed partial class Opener : Component
{
    [State] public partial string Opened { get; set; } = "Nothing open";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("opened"),
            Button("Open…", async () =>
            {
                FileItem? file = await FileDialog.Open(new() { Filters = [new("Text", "txt", "md")] });
                if (file is not null)
                    Opened = file.Name;
            })
        ).Gap(8);
}
// endsnippet: open

public sealed partial class Saver : Component
{
    [State] public partial string? Target { get; set; }

    protected override Node Build() =>
        Column(
            // snippet: save
            Button("Save as…", async () =>
            {
                FileItem? file = await FileDialog.Save(new() { DefaultName = "notes.txt", Filters = [new("Text", "txt")] });
                if (file?.Path is { } path)
                    Target = path; // The application writes the file; the dialog wrote nothing.
            }),
            // endsnippet: save
            // snippet: folder
            Button("Choose folder…", async () =>
            {
                FileItem? folder = await FileDialog.ChooseFolder(new() { Title = "Export to" });
                Target = folder?.Path;
            })
            // endsnippet: folder
        );
}

// snippet: menu
public sealed partial class FileMenu : Component
{
    [State] public partial string Opened { get; set; } = "Nothing open";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("opened"),
            Button("File").MenuFlyout(
                MenuFlyoutItem("Open…", () => _ = OpenAsync()))
        );

    private async Task OpenAsync()
    {
        FileItem? file = await FileDialog.Open();
        if (file is not null)
            Opened = file.Name;
    }
}
// endsnippet: menu

// snippet: popup-pitfall
public sealed partial class RecentFiles : Component
{
    [State] public partial bool Open { get; set; }
    [State] public partial string Opened { get; set; } = "Nothing open";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("opened"),
            Button("Recent", () => Open = true),
            ShowPopup(() => Open, () =>
                Button("Browse…", async () =>
                {
                    FileItem? file = await FileDialog.Open();
                    Opened = file?.Name ?? "Cancelled"; // Never runs once the popup has gone.
                }),
                new PopupOptions { Dismissed = () => Open = false })
        );
}
// endsnippet: popup-pitfall

public sealed partial class SyncOpener : Component
{
    public Task<FileItem?>? Pending { get; private set; }

    protected override Node Build() =>
        // snippet: sync-handler
        Button("Open…", () =>
        {
            Pending = FileDialog.Open(); // A synchronous handler runs in the button's scope too.
        });
        // endsnippet: sync-handler
}
