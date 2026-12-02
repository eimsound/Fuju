using Fuju;
using static Fuju.UI;

namespace ControlsOverlays;

// snippet: dialog
public sealed partial class FileRow : Component
{
    [State] public partial bool Deleted { get; set; }

    protected override Node Build() =>
        Button("Delete", async () =>
        {
            ContentDialogResult result = await Dialog.Show(new ContentDialog
            {
                Title = "Delete the file?",
                Content = () => Text("You cannot undo this."),
                PrimaryButtonText = "Delete",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
            });
            if (result == ContentDialogResult.Primary)
                Deleted = true;
        });
}
// endsnippet: dialog

public sealed partial class ClosingEditor : Component
{
    [State] public partial string Outcome { get; set; } = "";

    protected override Node Build() =>
        Button("Close", async () =>
        {
            // snippet: dialog-switch
            ContentDialogResult result = await Dialog.Show("Save changes?", "Your changes are lost if you don't save them.",
                primary: "Save", secondary: "Don't save", close: "Cancel", defaultButton: ContentDialogButton.Primary);
            Outcome = result switch
            {
                _ when result == ContentDialogResult.Primary => "saved",
                _ when result == ContentDialogResult.Secondary => "discarded",
                _ => "cancelled",
            };
            // endsnippet: dialog-switch
        });
}

// snippet: toast
public sealed class SaveButton : Component
{
    protected override Node Build() =>
        Button("Save", () => Toast.Show("Saved", InfoBarSeverity.Success));
}
// endsnippet: toast

// snippet: infobar
public sealed partial class Status : Component
{
    [State] public partial bool Offline { get; set; }

    protected override Node Build() =>
        Column(
            InfoBar(InfoBarSeverity.Warning, "Offline", "Changes are kept on this computer until you reconnect.",
                isOpen: () => Offline, closed: () => Offline = false),
            Text("The document"));
}
// endsnippet: infobar
