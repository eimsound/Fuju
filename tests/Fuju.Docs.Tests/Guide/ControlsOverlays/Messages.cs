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

// snippet: dialog-wait
public sealed partial class SignIn : Component
{
    [State] public partial string Password { get; set; } = "";

    [State] public partial string Error { get; set; } = "";

    protected override Node Build() =>
        Button("Sign in", () => Dialog.Show(new ContentDialog
        {
            Title = "Sign in",
            Content = () => Column(PasswordBox(() => Password, v => Password = v), Text(() => Error)),
            PrimaryButtonText = "Sign in",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            PrimaryButtonClick = async e =>
            {
                using ContentDialogDeferral deferral = e.GetDeferral();
                e.Cancel = true; // Stays open unless the check succeeds.
                if (await Check(Password))
                    e.Cancel = false;
                else
                    Error = "Wrong password.";
            },
        }));

    private static async Task<bool> Check(string password)
    {
        await Task.Yield();
        return password == "secret";
    }
}
// endsnippet: dialog-wait

public sealed partial class Connection : Component
{
    [State] public partial bool Connected { get; set; }

    protected override Node Build() =>
        Button("Connect", () =>
        {
            // snippet: dialog-close
            ContentDialogOperation waiting = Dialog.Show(new ContentDialog { Title = "Connecting…" });
            Connect(() =>
            {
                waiting.Close();
                Connected = true;
            });
            // endsnippet: dialog-close
        });

    private static void Connect(Action done) => done();
}

public sealed class Uploader : Component
{
    protected override Node Build() =>
        Button("Upload", () =>
        {
            // snippet: toast-handle
            ToastHandle toast = Toast.Show("Uploading report.pdf", durationMilliseconds: 60_000, closable: true);
            // Later, when the upload has failed:
            toast.Severity = InfoBarSeverity.Error;
            // Or once there is nothing to say any more:
            toast.Dismiss();
            // endsnippet: toast-handle
        });
}

public sealed class Deleter : Component
{
    protected override Node Build() =>
        Button("Remove file", () =>
        {
            // snippet: toast-footer
            ToastHandle? removed = null;
            removed = Toast.Show("File deleted", body: "report.pdf", footer: Slot(() => Button("Undo", () => removed!.Dismiss())));
            // endsnippet: toast-footer
        });
}

// snippet: teaching-tip
public sealed partial class ShareButton : Component
{
    [State] public partial bool Accepted { get; set; }

    protected override Node Build()
    {
        StackLayout share = Button("Share");
        share.TeachingTip("Share a link", "Anyone with the link can read the page.", actionButtonContent: "Copy link");
        TeachingTipNode tip = TeachingTipNode.Of(share)!;
        tip.Content = Slot(() => CheckBox("I understand", () => Accepted, v => Accepted = v));
        tip.IsActionButtonEnabled = () => Accepted;
        return share.Clickable(tip.Open);
    }
}
// endsnippet: teaching-tip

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
