using Fuju;
using static Fuju.UI;

namespace SystemResources;

// snippet: permission
public static class Camera
{
    // One per kind, kept for the application's run. A component on macOS, iOS or Linux also passes its
    // PermissionSource: its code for AVFoundation's authorisation or the camera portal.
    public static readonly SystemPermission Permission = new("camera")
    {
        AndroidPermissions = ["android.permission.CAMERA"],
        WebPermission = "camera",
        WindowsCapability = "webcam",
    };
}
// endsnippet: permission

// snippet: scanner
public sealed partial class Scanner : Component
{
    [State] public partial bool Running { get; set; }

    protected override Node Build()
    {
        SystemPermission camera = Camera.Permission;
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
