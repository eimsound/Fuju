using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("dialog", "Content dialog", PageGroup.Overlays, Icon = nameof(FluentIcons.Window20Regular),
    Description = "A modal dialog over the window: WinUI's ContentDialog, with up to three buttons, a default button, conditions that enable them, and a result to await. Escape closes it; the rest of the window is inert while it shows.",
    Keywords = "dialog modal content dialog alert confirm message box await result")]
public sealed partial class DialogPage : Component
{
    protected override Node Build() => Column(
            Example<Shorthand>("dialog-shorthand", "A title, a text and buttons", "Dialog.Show with strings: the shortest form."),
            Example<Full>("dialog-full", "Your own content, a default button and a condition", "The primary button is enabled only once the box is ticked; Enter presses the default button."),
            Example<KeepOpen>("dialog-keep-open", "Keeping it open", "A button's handler can stop the dialog from closing: here until a name is typed."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Shorthand : Component
    {
        [State] public partial string Answer { get; set; } = "No answer yet";

        protected override Node Build() => Row(
                Button("Delete file…", async () =>
                {
                    ContentDialogResult result = await Dialog.Show("Delete file?", "The file will be moved to the bin.", primary: "Delete", close: "Cancel",
                        defaultButton: ContentDialogButton.Close);
                    Answer = result == ContentDialogResult.Primary ? "Deleted" : "Kept";
                }).TestId("dialog-shorthand-open"),
                Text(() => Answer).TestId("dialog-shorthand-answer"))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Full : Component
    {
        [State] public partial bool Agreed { get; set; }
        [State] public partial string Answer { get; set; } = "No answer yet";

        protected override Node Build() => Row(
                Button("Install update…", async () =>
                {
                    Agreed = false;
                    ContentDialogResult result = await Dialog.Show(new ContentDialog
                    {
                        Title = "Install the update?",
                        Content = () => Column(
                                Text("Fuju Gallery 1.1 is ready. The gallery restarts after installing it.").Wrap(),
                                CheckBox("I have saved my work", () => Agreed, v => Agreed = v))
                            .Gap(12),
                        PrimaryButtonText = "Install",
                        SecondaryButtonText = "Remind me later",
                        CloseButtonText = "Cancel",
                        DefaultButton = ContentDialogButton.Primary,
                        IsPrimaryButtonEnabled = () => Agreed,
                    });
                    Answer = result == ContentDialogResult.Primary ? "Installing"
                        : result == ContentDialogResult.Secondary ? "Reminding you later"
                        : "Cancelled";
                }).TestId("dialog-full-open"),
                Text(() => Answer).Color(FluentColors.TextFillColorSecondary).TestId("dialog-full-answer"))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class KeepOpen : Component
    {
        [State] public partial string Name { get; set; } = "";
        [State] public partial bool Missing { get; set; }
        [State] public partial string Answer { get; set; } = "No answer yet";

        protected override Node Build() => Row(
                Button("New folder…", async () =>
                {
                    Name = "";
                    Missing = false;
                    ContentDialogResult result = await Dialog.Show(new ContentDialog
                    {
                        Title = "New folder",
                        Content = () => Column(
                                TextField(() => Name, v => Name = v).Placeholder("Folder name").AccessibleName("Folder name").TestId("dialog-keep-open-name"),
                                Text(() => Missing ? "Type a name first." : "").Wrap())
                            .Gap(8)
                            .AlignItems(Align.Stretch),
                        PrimaryButtonText = "Create",
                        CloseButtonText = "Cancel",
                        DefaultButton = ContentDialogButton.Primary,
                        PrimaryButtonClick = e =>
                        {
                            Missing = string.IsNullOrWhiteSpace(Name);
                            e.Cancel = Missing;
                        },
                    });
                    Answer = result == ContentDialogResult.Primary ? "Created " + Name : "Cancelled";
                }).TestId("dialog-keep-open-open"),
                Text(() => Answer).TestId("dialog-keep-open-answer"))
            .Gap(12)
            .AlignItems(Align.Center);
    }
}
