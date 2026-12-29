using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("toast", "Toast", PageGroup.Status, Icon = nameof(FluentIcons.AlertOn20Regular),
    Description = "Transient messages at the window's bottom end corner that go away by themselves (Fluent 2's Toast): four at a time, the rest waiting; each stays while the pointer is over it.",
    Keywords = "toast notification snackbar message transient popup status")]
public sealed partial class ToastPage : Component
{
    protected override Node Build() => Column(
            Example<Severities>("toast-severities", "Each severity",
                "Information is announced politely to a screen reader; the others interrupt."),
            Example<Durations>("toast-durations", "Durations and a close button"),
            Example<BodyAndFooter>("toast-footer", "A body and actions",
                "More text under the message and buttons under that; a button takes the toast away through the handle Show returns."),
            Example<AfterWork>("toast-async", "From an asynchronous handler",
                "The toast appears when the work ends, in the window whose code is running."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Severities : Component
    {
        protected override Node Build() => Wrap(
            Button("Information", () => Toast.Show("A new version is available.")),
            Button("Success", () => Toast.Show("Saved.", InfoBarSeverity.Success)),
            Button("Warning", () => Toast.Show("You are offline.", InfoBarSeverity.Warning)),
            Button("Error", () => Toast.Show("The file could not be saved.", InfoBarSeverity.Error)))
            .Gap(8, 8);
    }

    [Example]
    public sealed partial class Durations : Component
    {
        protected override Node Build() => Wrap(
            Button("Two seconds", () => Toast.Show("Gone in two seconds.", durationMilliseconds: 2000)),
            Button("The default, seven seconds", () => Toast.Show("Here for seven seconds.")),
            Button("With a close button", () => Toast.Show("Close me when you are done.", closable: true)),
            Button("Six at once", () =>
            {
                for (int i = 1; i <= 6; i++)
                    Toast.Show("Toast number " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "; four are shown, the rest wait.", durationMilliseconds: 3000);
            }))
            .Gap(8, 8);
    }

    [Example]
    public sealed partial class BodyAndFooter : Component
    {
        [State] public partial string Answer { get; set; } = "Nothing undone";

        protected override Node Build() => Row(
                Button("Delete file", () =>
                {
                    ToastHandle? shown = null;
                    shown = Toast.Show("File deleted", body: "report.pdf was moved to the bin.", closable: true,
                        footer: Slot(() => Button("Undo", () =>
                        {
                            Answer = "Restored";
                            shown!.Dismiss();
                        }).TestId("toast-footer-undo")));
                }).TestId("toast-footer-show"),
                Text(() => Answer).TestId("toast-footer-answer"))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class AfterWork : Component
    {
        protected override Node Build() =>
            Button("Export", async ct =>
            {
                await Delay(1000, ct); // The export.
                Toast.Show("Exported 42 rows.", InfoBarSeverity.Success);
            });
    }
}
