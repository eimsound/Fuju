using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("file-pickers", "File pickers", PageGroup.Desktop, Icon = nameof(FluentIcons.FolderOpen20Regular),
    Description = "The system's pickers to open one or several files, save a file and choose a folder, awaited from a handler. What they return is read and written through the item, on every system, with or without paths. Cancelling gives null or nothing.",
    Keywords = "file picker dialog open save folder choose browse filter type portal sheet document read write recent")]
public sealed partial class FilePickersPage : Component
{
    protected override Node Build() => Column(
            Example<OpenFiles>("file-pickers-open", "Open one or several files", "Images only, or any file; the first is read to show its size."),
            Example<SaveFile>("file-pickers-save", "Save", "The content goes with the call. The first save asks where; later ones write the same file."),
            Example<ExportToFolder>("file-pickers-folder", "Choose a folder", "List what it holds and create a file in it."),
            Example<FromMenu>("file-pickers-menu", "From a menu", "A menu item's action runs in the scope of the component that attached the menu, so the picker outlives the menu."),
            SystemNote("Linux", OperatingSystem.IsLinux(), "On Linux the pickers are the desktop portal's, which should be modal over the window."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class OpenFiles : Component
    {
        [State] public partial string Result { get; set; } = "Nothing chosen yet";

        protected override Node Build() => Column(
                Row(
                    Button("Open an image…", async () =>
                    {
                        FileItem? file = await FilePicker.PickFile(new() { Title = "Open an image", Types = [FileType.Images] });
                        Result = file is null ? "Cancelled" : file.Name + ": " + (await file.ReadAllBytesAsync()).Length + " bytes";
                    }).TestId("file-pickers-open-one"),
                    Button("Open several files…", async () =>
                    {
                        FileItem[] files = await FilePicker.PickFiles();
                        Result = files.Length == 0 ? "Cancelled" : string.Join("\n", files.Select(f => f.LocalPath ?? f.Name));
                    }).TestId("file-pickers-open-many"))
                .Gap(8),
                Text(() => Result).Wrap().Selectable().Color(FluentColors.TextFillColorSecondary).TestId("file-pickers-open-result"))
            .Gap(12);
    }

    [Example]
    public sealed partial class SaveFile : Component
    {
        [State] public partial string Notes { get; set; } = "Notes written in the Gallery.";
        [State] public partial string Result { get; set; } = "Not saved";
        private FileItem? _document;

        protected override Node Build() => Column(
                TextArea(() => Notes, v => Notes = v).Height(80).AccessibleName("Notes"),
                Row(
                    Button("Save", async () =>
                    {
                        if (_document is { CanWrite: true } document)
                        {
                            await document.WriteAllTextAsync(Notes);
                            Result = "Saved " + document.Name + " again";
                            return;
                        }

                        _document = await FilePicker.Save(new()
                        {
                            Title = "Save the notes",
                            SuggestedName = "Notes.txt",
                            Types = [FileType.Text, new FileType("Markdown", "md")],
                        }, Notes);
                        Result = _document is null ? "Cancelled" : "Saved " + (_document.LocalPath ?? _document.Name);
                    }).TestId("file-pickers-save-button"),
                    Button("Save as…", async () =>
                    {
                        FileItem? file = await FilePicker.Save(new() { SuggestedName = "Notes.txt", StartIn = _document }, Notes);
                        _document = file ?? _document;
                        Result = file is null ? "Cancelled" : "Saved " + (file.LocalPath ?? file.Name);
                    }))
                .Gap(8),
                Text(() => Result).Wrap().Color(FluentColors.TextFillColorSecondary).TestId("file-pickers-save-result"))
            .Gap(12);
    }

    [Example]
    public sealed partial class ExportToFolder : Component
    {
        [State] public partial string Result { get; set; } = "No folder chosen";

        protected override Node Build() => Column(
                Row(
                    Button("List a folder…", async () =>
                    {
                        FolderItem? folder = await FilePicker.PickFolder(new() { Title = "Choose a folder to list" });
                        if (folder is null)
                        {
                            Result = "Cancelled";
                            return;
                        }

                        var names = new List<string>();
                        await foreach (StorageItem item in folder.GetItemsAsync())
                        {
                            names.Add(item is FolderItem ? item.Name + "/" : item.Name);
                            if (names.Count == 20)
                                break;
                        }

                        Result = folder.Name + ": " + (names.Count == 0 ? "empty" : string.Join(", ", names));
                    }),
                    Button("Export into a folder…", async () =>
                    {
                        FolderItem? folder = await FilePicker.PickFolder(new() { Title = "Choose a folder for the export" });
                        if (folder is null)
                        {
                            Result = "Cancelled";
                            return;
                        }

                        FileItem file = await folder.CreateFileAsync("Gallery export.txt");
                        await file.WriteAllTextAsync("Exported from the Gallery.\n");
                        Result = "Wrote " + file.Name + " in " + folder.Name;
                    }))
                .Gap(8)
                .Enabled(FilePicker.CanPickFolder),
                Text(() => Result).Wrap().Color(FluentColors.TextFillColorSecondary))
            .Gap(12);
    }

    [Example]
    public sealed partial class FromMenu : Component
    {
        [State] public partial string Result { get; set; } = "Use the File menu";

        protected override Node Build() => Column(
                Button("File", () => { })
                    .MenuFlyout(
                        MenuFlyoutItem("Open…", () => _ = OpenAsync(), accelerator: "Ctrl+O"),
                        MenuFlyoutItem("Save as…", () => _ = SaveAsync()))
                    .TestId("file-pickers-menu-button"),
                Text(() => Result).Wrap().Color(FluentColors.TextFillColorSecondary).TestId("file-pickers-menu-result"))
            .Gap(12);

        private async Task OpenAsync()
        {
            FileItem? file = await FilePicker.PickFile();
            Result = file is null ? "Cancelled" : "Opened " + file.Name;
        }

        private async Task SaveAsync()
        {
            FileItem? file = await FilePicker.Save(new() { SuggestedName = "Untitled.txt" }, "");
            Result = file is null ? "Cancelled" : "Saved " + file.Name;
        }
    }
}
