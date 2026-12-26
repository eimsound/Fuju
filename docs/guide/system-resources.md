# The camera, the location and other things of the system's

A component that holds something of the system's (a camera, a microphone, the location, a sensor, a media session)
needs a few things from Fuju: to ask the user for access and hear the answer; to know when the user can no longer
see it, so that it lets the thing go; to know when the application ends; and to tell each system, at build time,
what the application must declare for it. This page shows each.
[The architecture](../architecture/system-resources.md) describes how each system's own model maps onto them.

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
  CoreLocation, the desktop portals). The component passes a `PermissionSource` with that code (`Source`): `Query`
  reads the status, `RequestAsync` asks, `SettingsUri` names the settings page where a platform has none, and
  `NotifyChanged` says that the system's answer changed.

The permission is the component's because the code that asks is: the framework that asks for the camera is the one
that opens it. `SystemPermission.Notifications` is the one Fuju makes itself, for `SystemNotification`: the
notification centre answers it on macOS, iOS and Windows, Android asks from Android 13, and a browser's
`notifications` permission is read by its name.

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

## When the application ends

`App.Ending` is raised when the application ends: its last window closed, it called `App.Quit`, or the system ended
it and said so (the session ending on macOS, Windows and Linux; a termination signal; `applicationWillTerminate` on
iOS; the page unloaded in a browser). The handlers run inside the system's notice, so what they do synchronously is
done before the process goes.

No system promises that notice. A forced quit gives none anywhere, iOS and Android end an application they have
suspended without a word, and a browser discards a hidden tab the same way. What every system does report is the
application leaving the screen, so save there, and treat `Ending` as the orderly end and not as the only chance:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/SystemResources/Scanner.cs#saving -->
```csharp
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
```
<!-- endsnippet -->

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
A macOS bundle also gets the hardened runtime's entitlement for each use the application describes (the camera, the
microphone, the location, the contacts, the calendars, the photos, Apple events), so the application declares only
the text. A macOS run that is not packaged has no Info.plist of its own: the system asks on behalf of the terminal or
the IDE that started it.

A component that ships native code declares a [`FujuNativeArchive`](../architecture/delivery.md#native-archives-in-a-component-package)
in its package's `buildTransitive` targets. The item names the module used by `[LibraryImport]` and the root of
its per-target libraries. Fuju handles linking for both development builds and published applications.

A component that implements its native imports in JavaScript for the web names the library in its project, and it
reaches the application whether the component is referenced by package or by project:

```xml
<ItemGroup>
  <FujuWebScriptLibrary Include="js/fuju_camera.lib.js" />  <!-- implements [LibraryImport("fuju_camera")] -->
</ItemGroup>
```
