# The camera, the location and other things of the system's

A component that holds something of the system's (a camera, a microphone, the location, a sensor, a media session)
needs three things from Fuju: to know when the user can no longer see it, so that it lets the thing go; to ask the
user for access and hear the answer; and to tell each system, at build time, what the application must declare for
it. This page shows each. [The architecture](../architecture/system-resources.md) describes how each system's own
model maps onto them.

## The permission

A component creates one `SystemPermission` per kind and keeps it for the application's run. Its name is the same on
every system, and a test platform knows it by that name; the other properties name it on the systems that have a
channel of their own for permissions.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/SystemResources/Scanner.cs#permission -->
```csharp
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
```
<!-- endsnippet -->

- **Android** asks for the `AndroidPermissions` together, and the permission is granted when the user gives any of
  them (an approximate location, say).
- **The web** reads `WebPermission` through the Permissions API; the browser asks when the component first uses its
  API, during a click or a key press.
- **Windows** reads `WindowsCapability` from its privacy settings and asks nothing: the user turns access on and off
  in Settings.
- **macOS, iOS and Linux** have no channel that works by name: each framework asks for its own (AVFoundation,
  CoreLocation, the desktop portals). The component passes a `PermissionSource` with that code: `Query` reads the
  status, `RequestAsync` asks, and `SettingsUri` names the settings page where a platform has none.

`Status` is tracked: `NotDetermined`, `Granted`, `Denied` or `Restricted` (a policy the user cannot change). It
follows the system: Fuju reads it again after each request, when the system announces a change, and whenever the
application becomes active, which is when a change the user made in the system's settings shows.

## Asking, and following the window

Ask when the user does what needs the permission, so that the question explains itself. `RequestAsync` completes on
the UI thread with the answer; a second request while one is open returns the open one. Where the user has refused
for good, `OpenSettingsAsync` shows the system's settings, where they can change their mind.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/SystemResources/Scanner.cs#scanner -->
```csharp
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
```
<!-- endsnippet -->

`AppWindow.IsOnScreen` is false while the window cannot be seen: minimised, hidden, on another desktop, covered
where the system says so, or while the system suspends the application. It is tracked, so the effect above stops the
camera as the window leaves the screen and starts it again when it comes back. `AppLifecycle.State` says the same for
the whole application (`Active`, `Inactive`, `Background`, `Suspended`), and `AppLifecycle.MemoryWarning` is raised
when the system runs short of memory: give back caches and buffers that can be made again.

In a test, the test platform answers for every permission by its name and never reaches the system:
`ui.Platform.AnswerPermissionRequests("camera", PermissionStatus.Granted)` answers every request from then on;
without it a request waits, and `ui.Platform.AnswerPermissionRequest("camera", answer)` answers it, which the next
`ui.RunUntilIdle()` delivers. `SetPermission` changes the status as the system's settings would, and
`ui.WindowOccluded = true` takes the window off the screen. A question a test leaves unanswered is given up when the
next test reads the permission.

## What the application declares

Some systems let an application ask only for what it declares. A component says what it needs once, with attributes
on its assembly, and Fuju's build reads them from every assembly the application references, by package or by
project reference, and writes them where each system reads them:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/SystemResources/Declarations.cs#declarations -->
```csharp
[assembly: AppleUsageDescription("NSCameraUsageDescription")]   // Info.plist on macOS and iOS
[assembly: MacEntitlement("com.apple.security.device.camera")]  // the hardened runtime's entitlement
[assembly: AppleFramework("AVFoundation")]                     // bound and linked under Native AOT
[assembly: FlatpakPermission("--device=all")]                  // the Flatpak manifest's finish-args
```
<!-- endsnippet -->

The attributes are in `Fuju.Platform`. On Android the workload's own `[assembly: UsesPermission]` and
`[assembly: UsesFeature]` in the component's Android assembly are merged into the application's manifest.

A usage description is a sentence only the application can write: the system shows it in its question. The
application gives it in its project file:

```xml
<ItemGroup>
  <FujuUsageDescription Include="NSCameraUsageDescription" Text="Scans the receipts you photograph." />
</ItemGroup>
```

Without it, macOS and iOS end the process when the component asks, so a macOS bundle (`FujuPackage`) or an iOS build
that references the component and gives no text stops with an error naming the key and the component. A key the
application already writes in its own Info.plist (`FujuInfoPlist`, or the iOS project's `Info.plist`) is left to it.
A macOS run that is not packaged has no Info.plist of its own: the system asks on behalf of the terminal or the IDE
that started it.
