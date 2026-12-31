using Fuju.Imaging;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("clipboard", "Clipboard", PageGroup.Desktop, Icon = nameof(FluentIcons.Clipboard20Regular),
    Description = "Copy and paste through the system clipboard: text, HTML beside it, PNG images and files. Copying an image writes PNG beside the formats the system's applications read; an image copied elsewhere is pasted as PNG bytes.",
    Keywords = "clipboard copy paste cut image png screenshot files")]
public sealed partial class ClipboardPage : Component
{
    protected override Node Build() => Column(
            Example<CopySelection>("clipboard-selection", "Copy a selection", "Drag across the text or select all. Copy reports the clipboard's answer. If the browser refuses, try again with the same selection."),
            Example<ClipboardImage>("clipboard-image", "Images", "Copy the picture, then paste it back, or paste an image copied from another application such as an image editor, a browser or a screenshot tool."),
            Example<ClipboardFiles>("clipboard-files", "Files", "Copy files in the file manager, then click the box and paste them with the keyboard. Copying puts them back for the file manager to paste."),
            Note("In a browser, files can be pasted with the keyboard but not copied, and copying and pasting images needs a secure context (HTTPS or localhost) and a click or key press; the system may ask permission to read the clipboard."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class CopySelection : Component
    {
        [State] public partial string Status { get; set; } = "";

        protected override Node Build()
        {
            Node notes = Column(
                    Text("Build 42 — 编译完成 ✅").Wrap(),
                    Text("Ready for review.").Wrap())
                .Gap(4)
                .SelectionArea();
            return Column(
                    notes,
                    Row(
                        Button("Select all", () => SelectionArea.Of(notes)!.SelectAll()).TestId("clipboard-select-all"),
                        Button("Copy selection", async () =>
                        {
                            SelectionCopyResult result = await SelectionArea.Of(notes)!.CopyAsync();
                            Status = result == SelectionCopyResult.Copied ? "Copied"
                                : result == SelectionCopyResult.NoSelection ? "Select some text first"
                                : result == SelectionCopyResult.NoClipboard ? "This window has no clipboard"
                                : "Copy failed. Try again.";
                        }).TestId("clipboard-selection-copy"))
                    .Gap(8),
                    Text(() => Status).Wrap().LiveRegion().TestId("clipboard-selection-status"))
                .AlignItems(Align.Stretch)
                .Gap(8);
        }
    }

    [Example]
    public sealed partial class ClipboardImage : Component
    {
        private static readonly byte[] Picture = LoadPicture();

        [State] public partial ImageSource? Pasted { get; set; }
        [State] public partial string Status { get; set; } = "Copy the picture, or paste one copied elsewhere.";

        protected override Node Build() => Column(
                Row(
                    Column(
                        Image(ImageSource.FromBytes(Picture)).Width(200).Height(120).CornerRadius(8).Background(FluentColors.SubtleFillColorSecondary),
                        Text("A PNG embedded in the gallery").TextStyle(FluentTextStyles.Caption).Color(FluentColors.TextFillColorSecondary))
                        .Gap(4),
                    Column(
                        Button("Copy image", async () =>
                        {
                            AppWindow window = AppWindow.Current;
                            if (window.Clipboard is not { } clipboard)
                            {
                                Status = "This window has no clipboard";
                                return;
                            }

                            bool copied = await clipboard.SetImageAsync(Picture);
                            Status = copied ? $"Copied {Picture.Length} bytes of PNG" : "Could not copy the image";
                        }).TestId("clipboard-image-copy"),
                        Button("Paste image", async () =>
                        {
                            AppWindow window = AppWindow.Current;
                            if (window.Clipboard is not { } clipboard)
                            {
                                Status = "This window has no clipboard";
                                return;
                            }

                            if (await clipboard.GetImageAsync() is { } png)
                            {
                                Pasted = ImageSource.FromBytes(png);
                                Status = $"Pasted {png.Length} bytes of PNG";
                            }
                            else
                            {
                                Pasted = null;
                                Status = "No image is on the clipboard";
                            }
                        }).TestId("clipboard-image-paste"),
                        Text(() => Status).Wrap().Color(FluentColors.TextFillColorSecondary).TestId("clipboard-image-status"))
                        .Gap(8)
                        .AlignItems(Align.Start))
                .Gap(16)
                .AlignItems(Align.Start),
                Show(() => Pasted is not null, () => Column(
                        Text("Pasted image").TextStyle(FluentTextStyles.BodyStrong),
                        Image(() => Pasted!).Width(200).Height(120).CornerRadius(8).TestId("clipboard-image-pasted"))
                    .Gap(4)
                    .AlignItems(Align.Start))
                    .TestId("clipboard-image-pasted-area"))
            .Gap(12)
            .AlignItems(Align.Stretch);

        private static byte[] LoadPicture()
        {
            using Stream stream = typeof(ClipboardImage).Assembly.GetManifestResourceStream("Gallery.Images.landscape.png")
                ?? throw new InvalidOperationException("The gallery's landscape image is not embedded.");
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
    }

    [Example]
    public sealed partial class ClipboardFiles : Component
    {
        private static readonly KeyChord Paste = new('v', KeyModifiers.Primary);

        [State] public partial StorageItem[] Files { get; set; } = [];
        [State] public partial string Status { get; set; } = "Click here and paste files.";

        protected override Node Build() => Column(
                Column(
                    Text(() => Status).Wrap().LiveRegion().TestId("clipboard-files-status"),
                    Text(() => string.Join("\n", Files.Select(file => file.Name))).Wrap())
                .Gap(4)
                .Padding(12)
                .CornerRadius(8)
                .Background(FluentColors.SubtleFillColorSecondary)
                .Focusable()
                .TestId("clipboard-files-target")
                .OnKeyDown(e =>
                {
                    if (e.Window.Clipboard is { } clipboard && e.Matches(Paste))
                    {
                        _ = PasteAsync(clipboard);
                        e.Handled = true;
                    }
                }),
                Row(
                    Button("Copy", () => CopyAsync(cut: false)).TestId("clipboard-files-copy"),
                    Button("Cut", () => CopyAsync(cut: true)).TestId("clipboard-files-cut"))
                .Gap(8))
            .Gap(8)
            .AlignItems(Align.Stretch);

        private async Task PasteAsync(IClipboard clipboard)
        {
            // The mark first: a browser answers only one read of a paste.
            bool cut = clipboard.SupportsCutFiles && await clipboard.HasCutFilesAsync();
            Files = await clipboard.GetFilesAsync() ?? [];
            Status = Files is [] ? "No files are on the clipboard." : cut ? "Pasted, to be moved:" : "Pasted:";
        }

        private async Task CopyAsync(bool cut)
        {
            if (Files is [])
                Status = "Paste files first.";
            else if (AppWindow.Current.Clipboard is { } clipboard && await clipboard.SetFilesAsync(Files, cut))
                Status = cut && clipboard.SupportsCutFiles ? "Cut:" : "Copied:";
            else
                Status = "The files could not be copied.";
        }
    }
}
