using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("file-dialogs", "File dialogs", PageGroup.Desktop, Icon = nameof(FluentIcons.FolderOpen20Regular),
    Description = "The system's dialogs to open one or several files, save a file and choose folders, awaited from a handler: filters, a suggested name, a starting folder, and confirmation before replacing a file. Cancelling gives null or nothing.",
    Keywords = "file dialog open save folder picker choose browse filter portal sheet")]
public sealed partial class FileDialogsPage : Component
{
    protected override Node Build() => Column(
            Example<OpenFiles>("file-dialogs-open", "Open one or several files", "Images only, or any file."),
            Example<SaveFile>("file-dialogs-save", "Save", "Nothing is written: the application writes the file. The dialog asks before replacing one (macOS always asks)."),
            Example<Folders>("file-dialogs-folders", "Choose folders"),
            Example<FromMenu>("file-dialogs-menu", "From a menu", "A menu item's action runs in the scope of the component that attached the menu, so the dialog outlives the menu."),
            SystemNote("Linux", OperatingSystem.IsLinux(), "On Linux the dialogs are the desktop portal's, which should be modal over the window."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>The names of files, one per line, or what was cancelled.</summary>
    public static string Describe(FileItem[] files) => files.Length == 0 ? "Cancelled" : string.Join("\n", files.Select(f => f.Path ?? f.Name));

    [Example]
    public sealed partial class OpenFiles : Component
    {
        [State] public partial string Result { get; set; } = "Nothing chosen yet";

        protected override Node Build() => Column(
                Row(
                    Button("Open an image…", async () =>
                    {
                        FileItem? file = await FileDialog.Open(new FileDialogOptions
                        {
                            Title = "Open an image",
                            Filters = [new FileFilter("Images", "png", "jpg", "jpeg", "gif", "webp", "svg")],
                        });
                        Result = file is null ? "Cancelled" : file.Path ?? file.Name;
                    }).TestId("file-dialogs-open-one"),
                    Button("Open several files…", async () => Result = Describe(await FileDialog.OpenMany())).TestId("file-dialogs-open-many"))
                .Gap(8),
                Text(() => Result).Wrap().Selectable().Color(FluentColors.TextFillColorSecondary).TestId("file-dialogs-open-result"))
            .Gap(12);
    }

    [Example]
    public sealed partial class SaveFile : Component
    {
        [State] public partial string Result { get; set; } = "Not saved";

        protected override Node Build() => Column(
                Button("Save as…", async () =>
                {
                    FileItem? file = await FileDialog.Save(new FileDialogOptions
                    {
                        Title = "Save the notes",
                        DefaultName = "Notes.txt",
                        Filters = [new FileFilter("Text", "txt"), new FileFilter("Markdown", "md")],
                        Folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                        ConfirmOverwrite = true,
                    });
                    Result = file is null ? "Cancelled" : "Would write " + (file.Path ?? file.Name);
                }).TestId("file-dialogs-save-button"),
                Text(() => Result).Wrap().Color(FluentColors.TextFillColorSecondary).TestId("file-dialogs-save-result"))
            .Gap(12);
    }

    [Example]
    public sealed partial class Folders : Component
    {
        [State] public partial string Result { get; set; } = "No folder chosen";

        protected override Node Build() => Column(
                Row(
                    Button("Choose a folder…", async () =>
                    {
                        FileItem? folder = await FileDialog.ChooseFolder(new FileDialogOptions { Title = "Choose a folder for the export" });
                        Result = folder is null ? "Cancelled" : folder.Path ?? folder.Name;
                    }),
                    Button("Choose several folders…", async () => Result = Describe(await FileDialog.ChooseFolders())))
                .Gap(8),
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
                    .TestId("file-dialogs-menu-button"),
                Text(() => Result).Wrap().Color(FluentColors.TextFillColorSecondary).TestId("file-dialogs-menu-result"))
            .Gap(12);

        private async Task OpenAsync()
        {
            FileItem? file = await FileDialog.Open();
            Result = file is null ? "Cancelled" : "Opened " + file.Name;
        }

        private async Task SaveAsync()
        {
            FileItem? file = await FileDialog.Save(new FileDialogOptions { DefaultName = "Untitled.txt" });
            Result = file is null ? "Cancelled" : "Would save " + file.Name;
        }
    }
}
