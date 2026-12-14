using Fuju;
using static Fuju.UI;

namespace SystemResources;

// snippet: permission
public static class Contacts
{
    // A kind Fuju does not know: one per kind, kept for the application's run. Android answers by the names; a
    // component passes a PermissionSource with its own code for the systems whose framework asks (Source = ...).
    public static readonly SystemPermission Permission = new("contacts")
    {
        AndroidPermissions = ["android.permission.READ_CONTACTS"],
        WindowsCapability = "contacts",
    };
}
// endsnippet: permission

// snippet: scanner
public sealed partial class Scanner : Component
{
    [State] public partial bool Running { get; set; }

    protected override Node Build()
    {
        SystemPermission camera = SystemPermission.Camera;
        AppWindow window = AppWindow.Current;
        // The camera runs only while the user allows it and the window can be seen: start or stop the device here.
        Effect.Start(() => Running = camera.IsGranted && window.IsOnScreen);
        return Column(
            Text(() => Running ? "Scanning" : "Stopped").TestId("state"),
            Show(() => camera.Status == PermissionStatus.NotDetermined,
                () => Button("Use the camera", async () => await camera.RequestAsync())),
            Show(() => camera.Status == PermissionStatus.Denied && camera.CanOpenSettings,
                () => Button("Open settings", async () => await camera.OpenSettingsAsync()))
        ).Gap(8);
    }
}
// endsnippet: scanner

// snippet: saving
public sealed partial class Draft : Component
{
    [State] public partial string Text { get; set; } = "";

    public int Saves { get; private set; }

    protected override Node Build()
    {
        // Saved whenever the application leaves the screen: every system says so, and none promises another word
        // before it ends the application.
        Effect.Start(() =>
        {
            if (AppLifecycle.State <= AppState.Background)
                Save();
        });
        return TextField(() => Text, value => Text = value);
    }

    private void Save() => Saves++; // Write Text to a file or a setting here.
}
// endsnippet: saving
