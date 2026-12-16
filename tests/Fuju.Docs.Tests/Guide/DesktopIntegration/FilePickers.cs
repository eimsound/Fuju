using Fuju;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: open
public sealed partial class Opener : Component
{
    [State] public partial string Opened { get; set; } = "Nothing open";
    [State] public partial string Content { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("opened"),
            Text(() => Content).TestId("content"),
            Button("Open…", async () =>
            {
                FileItem? file = await FilePicker.PickFile(new() { Types = [new("Text", "txt", "md")] });
                if (file is null)
                    return;
                Opened = file.Name;
                Content = await file.ReadAllTextAsync();
            })
        ).Gap(8);
}
// endsnippet: open

// snippet: save
public sealed partial class Editor : Component
{
    [State] public partial string Body { get; set; } = "";
    public FileItem? Document { get; private set; }

    protected override Node Build() =>
        Column(
            TextArea(() => Body, v => Body = v),
            Button("Save", async () =>
            {
                if (Document is { CanWrite: true } document)
                    await document.WriteAllTextAsync(Body); // Saved before: write it again, without a picker.
                else
                    Document = await FilePicker.Save(new() { SuggestedName = "notes.txt", Types = [FileType.Text] }, Body);
            })
        );
}
// endsnippet: save

public sealed partial class Exporter : Component
{
    [State] public partial string? Exported { get; set; }

    protected override Node Build() =>
        // snippet: folder
        Button("Export to folder…", async () =>
        {
            FolderItem? folder = await FilePicker.PickFolder(new() { Title = "Export to" });
            if (folder is null)
                return;
            FileItem report = await folder.CreateFileAsync("report.csv");
            await report.WriteAllTextAsync("month,total\n");
            Exported = folder.Name;
        });
        // endsnippet: folder
}

// snippet: recent
public sealed partial class RecentDocument : Component
{
    private static readonly Setting<string> Last = AppSettings.String("lastDocument");

    [State] public partial string Opened { get; set; } = "Nothing open";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("recent"),
            Button("Open…", async () =>
            {
                if (await FilePicker.PickFile() is { } file)
                {
                    Last.Value = file.Remember() ?? "";
                    Opened = file.Name;
                }
            }),
            Button("Reopen last", async () =>
            {
                if (Last.Value.Length > 0 && await StorageItem.RestoreAsync(Last.Value) is FileItem file)
                    Opened = file.Name;
            })
        );
}
// endsnippet: recent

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
        FileItem? file = await FilePicker.PickFile();
        if (file is not null)
            Opened = file.Name;
    }
}
// endsnippet: menu

// snippet: popup-picker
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
                    FileItem? file = await FilePicker.PickFile();
                    Opened = file?.Name ?? "Cancelled"; // The popup may have closed while we waited.
                }),
                new PopupOptions { Dismissed = () => Open = false })
        );
}
// endsnippet: popup-picker

public sealed partial class SyncOpener : Component
{
    public Task<FileItem?>? Pending { get; private set; }

    protected override Node Build() =>
        // snippet: sync-handler
        Button("Open…", () =>
        {
            Pending = FilePicker.PickFile(); // A synchronous handler runs in the button's scope too.
        });
        // endsnippet: sync-handler
}
