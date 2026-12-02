using Fuju;
using Fuju.Theming;
using static Fuju.UI;

namespace Windows;

// snippet: current
public sealed partial class Toolbar : Component
{
    protected override Node Build()
    {
        AppWindow window = AppWindow.Current; // In Build: the window this component is mounted in.
        return Row(
            Button("Mirror", () => window.Direction = window.Direction == LayoutDirection.RightToLeft
                ? LayoutDirection.LeftToRight : LayoutDirection.RightToLeft),
            Button("Saved", () => AppWindow.Current.Announce("Saved")), // In a handler: the window of the click.
            Text(() => window.Theme.Variant == ThemeVariant.Dark ? "Dark" : "Light").TestId("theme"),
            Button("Close", () => window.Close())
        ).Gap(8);
    }
}
// endsnippet: current

// snippet: can-close-async
public sealed partial class Draft : Component
{
    [State] public partial bool HasChanges { get; set; } = true;

    public Window Describe() => new("Draft", () => this)
    {
        CanCloseAsync = async () => !HasChanges || await Dialog.Show(new ContentDialog
        {
            Title = "Discard your changes?",
            PrimaryButtonText = "Discard",
            CloseButtonText = "Cancel",
        }) == ContentDialogResult.Primary,
    };

    protected override Node Build() => Button("Save", () => HasChanges = false);
}
// endsnippet: can-close-async

// snippet: quit
public sealed class DraftApp : App
{
    public static readonly Setting<string> LastFile = AppSettings.String("lastFile");

    protected override Window MainWindow() => new Draft().Describe();

    protected override void OnStarted()
    {
        // The platform is ready and the main window is open; this runs in the main window's scope.
        AppWindow.Current.Title = LastFile.Value.Length > 0 ? LastFile.Value : "Untitled";
    }
}

public sealed partial class QuitButton : Component
{
    protected override Node Build() => Button("Quit", () => App.Current.Quit()); // Asks every window first.
}
// endsnippet: quit

// snippet: title-bar-insets
public sealed partial class CaptionBar : Component
{
    protected override Node Build()
    {
        AppWindow window = AppWindow.Current;
        return Row(
            Text("Browser").Grow().WindowDrag().TestId("caption"),
            Show(() => !window.SystemDrawsWindowButtons, () => Row(
                Text("—").Padding(8).WindowButton(FrameHit.MinimizeButton),
                Text("□").Padding(8).WindowButton(FrameHit.MaximizeButton),
                Text("✕").Padding(8).WindowButton(FrameHit.CloseButton)))
        ).Height(32)
         // Room for what the system draws itself: macOS's traffic lights, at the start (the end when mirrored).
         .Padding(() => new Insets(window.TitleBarInsets.Start, 0, window.TitleBarInsets.End, 0));
    }
}
// endsnippet: title-bar-insets

// snippet: close-popup
public sealed partial class Sharing : Component
{
    [State] public partial string Shared { get; set; } = "";

    protected override Node Build() =>
        Column(
            Button("Share").Flyout(() => Column(
                Text("Share with the team?"),
                Button("Share", () =>
                {
                    Shared = "Shared";
                    PopupNode.Current?.Close(); // The flyout this button is in.
                }))),
            Text(() => Shared).TestId("shared"));
}
// endsnippet: close-popup
