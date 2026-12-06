using Fuju;
using Fuju.Imaging;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: tray-icon
public sealed class SyncApp : App
{
    public static readonly Signal<int> Syncs = new(0);

    protected override Window MainWindow() => new("Sync", () => Text(() => $"Synced {Syncs.Value} times").TestId("syncs"));

    // Runs in the main window's scope: so do the icon's actions.
    protected override void OnStarted() => _ = new TrayIcon
    {
        Icon = ImageSource.File("tray.png"), // tray@2x.png is read on a display of scale 2.
        IsTemplate = true,                   // macOS: drawn in the menu bar's colour, light or dark.
        ToolTip = "Sync",
        Menu =
        [
            MenuFlyoutItem("Sync now", () => Syncs.Value++),
            MenuFlyoutSeparator(),
            MenuFlyoutItem("Quit", () => App.Current.Quit()),
        ],
        Activated = () => Syncs.Value++, // A click on Windows and most Linux panels; on macOS the click opens the menu.
        KeepsApplicationRunning = true,   // Closing the window leaves the application in the tray.
    };
}
// endsnippet: tray-icon

// snippet: tray-component
public sealed partial class UploadStatus : Component
{
    private TrayIcon? _tray;

    [State] public partial int Uploads { get; set; }

    protected override Node Build()
    {
        // Show the icon while this component is mounted; a tray icon outlives the scope that created it.
        _tray ??= new TrayIcon { Icon = ImageSource.File("upload.png"), ToolTip = "No uploads" };
        return Button("Upload", () =>
        {
            Uploads++;
            _tray.Title = Uploads.ToString(); // Beside the image: macOS, and GNOME with its AppIndicator extension.
            _tray.ToolTip = Uploads == 1 ? "1 upload" : $"{Uploads} uploads"; // Changes in place.
        });
    }

    protected override void OnUnmount()
    {
        _tray?.Dispose();
        base.OnUnmount();
    }
}
// endsnippet: tray-component

// snippet: close-to-tray
public sealed class InboxApp : App
{
    private readonly AppWindow _window = new();

    protected override Window MainWindow() => new("Inbox", () => Text("No new messages").TestId("inbox"))
    {
        Control = _window,
        // The close button puts the window away while there is a tray to bring it back from; Quit still closes it.
        HidesOnClose = TrayIcon.IsSupported,
    };

    protected override void OnStarted() => _ = new TrayIcon
    {
        Icon = ImageSource.File("tray.png"),
        ToolTip = "Inbox",
        Activated = _window.Activate, // A click on Windows and most Linux panels: shown, restored and in front.
        Menu =
        [
            MenuFlyoutItem("Show", _window.Activate), // On macOS the click opens the menu.
            MenuFlyoutSeparator(),
            MenuFlyoutItem("Quit", () => App.Current.Quit()),
        ],
    };
}
// endsnippet: close-to-tray

// snippet: menu-bar-app
public sealed class HistoryApp : App
{
    protected override Window MainWindow() => new("History", () => Text("Recent copies").TestId("history"));

    protected override void OnStarted() => _ = new TrayIcon
    {
        Icon = ImageSource.File("tray.png"),
        IsTemplate = true,
        Activated = ShowMainWindow, // Opens the window again, or brings it to the front.
        Menu = [MenuFlyoutItem("Show history", ShowMainWindow), MenuFlyoutSeparator(), MenuFlyoutItem("Quit", () => App.Current.Quit())],
        KeepsApplicationRunning = true, // Windows and Linux: run on in the tray once the window closes; macOS does anyway.
    };

    // macOS: with no window left, only the icon in the menu bar; the Dock icon comes back with the window.
    protected override void OnLastWindowClosed() => ShowsInDock = false;

    protected override void OnWindowReopened() => ShowsInDock = true;
}
// endsnippet: menu-bar-app
