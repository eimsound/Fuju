# The contracts, and where each is documented

The XML documentation of each file below is the contract's specification; the architecture pages summarise it and
the API reference lists every member: [`docs/reference`](https://github.com/eimsound/Fuju/tree/main/docs/reference)
(`Fuju.Platform.md`, `Fuju.Graphics.md`, `Fuju.Typography.md`, `Fuju.Accessibility.md`). Fuju's own platforms
implement each contract: `src/Fuju.Apple`, `src/Fuju.Windows`, `src/Fuju.Linux`, `src/Fuju.Android`, `src/Fuju.iOS`
and `src/Fuju.Web` under [`src`](https://github.com/eimsound/Fuju/tree/main/src).

## Rules every part follows

The package is held to Fuju's own rules
([coding rules](https://github.com/eimsound/Fuju/blob/main/docs/architecture.md#coding-rules)): Native AOT and
trim-safe, no reflection; warnings are errors; XML documentation on public API; steady frames allocate nothing;
`FujuFrameworkAssembly=true` turns on the analyzers for framework assemblies
([diagnostics](https://github.com/eimsound/Fuju/blob/main/docs/diagnostics.md): FUJU02xx, FUJU03xx, FUJU0400). Every
`[LibraryImport]` names a library listed as a `DirectPInvoke` or `FujuNativeArchive` item in the package's `build/*.targets`, which the
analyzer reads as additional files (FUJU0202), or implemented by a `FujuWebScriptLibrary` item of the project.

## Platform and windows

`IPlatform` (`TextSystem`, `CreateWindow`, `Run`, `Quit`, `Post`, and members with defaults), `IPlatformWindow`
(`Size`, `Scale`, `PixelSize`, `Renderer` or `PaintSink`, `RequestFrame`, `Close`, and members with defaults),
`IWindowEvents` (what the platform calls: `OnFrame`, `OnResize`, `OnPointer`, `OnKey`, the text input and composition
callbacks, `OnFocusChanged`, `OnCloseRequested`, `OnClosed`, `OnRendererReset`, ...), `WindowOptions`:
[`IPlatform.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Platform/IPlatform.cs). Popups:
`IPlatformWindow.CreatePopup`, [`Popups.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Platform/Popups.cs).
Optional interfaces beside them in the same folder (`IPlatformSettingsStore`, `IPlatformUriLauncher`,
`IPlatformFilePicker`, `IPlatformDragDrop`, `IPlatformNotifications`, `IPlatformOpenRequests`, ...):
[`src/Fuju/Platform`](https://github.com/eimsound/Fuju/tree/main/src/Fuju/Platform). Which members have defaults and
which platforms leave them:
[platforms, "Optional members"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/platforms.md#optional-members).
The lifecycle a platform reports (a window's occlusion, the system's suspension, its memory warnings and its ending
the application with `ObserveTermination`, each from the system's own notice) and each system's mapping:
[system resources, "The application's lifecycle"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/system-resources.md#the-applications-lifecycle).
The permissions a platform answers by name where its system has a channel for them (`IPlatformPermissions`), its
source for the notification permission where the system's notification centre asks
(`IPlatformNotifications.NotificationPermission`), and what it declines to a component's source:
[system resources, "Permissions"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/system-resources.md#permissions).
A window system's objects for the application (`IPlatformWindow.Native`, a subclass of `NativeWindow`:
[`NativeWindow.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Platform/NativeWindow.cs)) and letting go of a
press the core gave to the system (`IPlatformWindow.ReleasePress`): a platform whose system has neither (a DOM one,
say) leaves both at their defaults, `null` and nothing; one that holds a capture or grab for a press releases it in
`ReleasePress`, and may report the press's release afterwards, which the core drops:
[platforms, "Giving a press to the system"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/platforms.md#windows-and-window-features).
What a platform without blocking start-up, threads or system windows must not assume:
[platforms, "Constraints the contracts must not deepen"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/platforms.md#constraints-the-contracts-must-not-deepen).

Starting an application: `App.Run(app, platform)` (blocks in `IPlatform.Run`) and `App.Start(app, platform)` with
`AppSession.OpenMainWindow` and `Dispose` (for a host that owns the loop): `src/Fuju/Hosting/App.cs`,
`src/Fuju/Hosting/App.Lifetime.cs`. One application runs at a time: `App.Start` throws while another session is open.
A second platform beside the running application's: `App.OpenMainWindow(IPlatform)` opens the main window's
description on it (`src/Fuju/Hosting/App.Lifetime.cs`), and the main window's `AppWindow.Post` reaches the UI thread
from any thread (`src/Fuju/Hosting/AppWindow.Services.cs`); `App.TextSystem` and `App.ImageDecoder` are the
application's platform's own, and `App.Ending` is raised before the windows still open close when the application ends
(`src/Fuju/Hosting/App.Lifetime.cs`, the order in `Session.Stop` in `src/Fuju/Hosting/App.cs`); guarded by
`OtherPlatformWindowTests` (`tests/Fuju.Tests/Hosting`). An application without windows of its own (a server):
`IPlatform.HasWindows` false on the application's platform, started with `App.Run` (or `App.Start` and
`AppSession.OpenMainWindow`); guarded by `WindowlessAppTests`.

## Registration

`[assembly: PlatformEntry(platform, platformType, PlatformEntryKind)]`, `PlatformEntryKind.Main` (a public
parameterless constructor; the generated `Main` calls `App.Run`) and `.Async` (`public static Task<int> RunAsync(App
app)`): [`PlatformEntry.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Platform/PlatformEntry.cs). The
platform name is one of `macos`, `windows`, `linux`, `android`, `ios`, `browser`. How the generator reads it, FUJU0017
and FUJU0018:
[platforms, "Platform packages built outside this repository"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/platforms.md#platform-packages-built-outside-this-repository),
[FUJU0017](https://github.com/eimsound/Fuju/blob/main/docs/diagnostics.md#fuju0017),
[FUJU0018](https://github.com/eimsound/Fuju/blob/main/docs/diagnostics.md#fuju0018). Guarded by
`EntryPointGeneratorTests` (`tests/Fuju.Generators.Tests`).

## Drawing

- **Sink.** `IPaintSink` (frames, `BeginNode`/`EndNode`/`RetainNode`, `contentChanged`, the drawing commands,
  `PlaceTextField`), `PaintFrame`, `PaintGlyphRun` (glyphs with the `Text` they stand for), `PaintPath` (its `Source`, when it has one, is what to cache a converted path by), `PaintBrush`,
  `PaintLayer` (its `BlendMode` and `Operator`: how the layer is combined with what is behind it, which a sink maps to its own API; an operator replaces the backdrop inside the layer's bounds), `PaintTransform` (its `Matrix` any 2D affine map, a turn or a skew included, in the node's coordinates),
  `Bitmap.Pixels` and `Bitmap.Version`:
  [`IPaintSink.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Graphics/IPaintSink.cs). Summary:
  [graphics, "Painting into a sink"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/graphics.md#painting-into-a-sink).
  A clip to a path (`PushClip(in PaintPath)`) may have several layers, each with a fill rule of its own: build the native
  path of each, `for (int i = 0; i < path.LayerCount; i++) path.GetLayer(i)`, and clip to their union (a GPU or system
  API that clips to one path only: a mask drawn with every layer opaque). `Commands` of such a path are all the outlines
  together, which one fill rule fills with holes where layers overlap. A path to draw always has one layer.
  The core's side is guarded by `PaintSinkTests` (`tests/Fuju.Tests/Graphics`); `RecordingPaintSink` (Fuju.Testing)
  checks the `contentChanged` promise in any test.
- **Renderer.** `IRenderer`: [`IRenderer.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Graphics/IRenderer.cs),
  [graphics, "Renderers"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/graphics.md#renderers), the
  porting note [`shaders/metal/PORTING.md`](https://github.com/eimsound/Fuju/blob/main/shaders/metal/PORTING.md).
- **Trimming.** `FujuSceneRendering`:
  [delivery, "The core's build files"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/delivery.md#the-cores-build-files).

## Text

`ITextSystem` (font matching, shaping, glyph rasterisation):
[`ITextSystem.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Typography/ITextSystem.cs),
[text, "The text system contract"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/text.md#the-text-system-contract).
`TestTextSystem` (Fuju.Testing) is a stand-in for tests only.

Native text fields: `IPlatformNativeTextFields`, `IPlatformNativeTextField`, `INativeTextFieldClient`,
`NativeTextFieldState`: [`NativeTextFields.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Platform/NativeTextFields.cs);
what the core keeps and what it hands over:
[text, "Text editing"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/text.md#text-editing). Guarded by
`NativeTextFieldTests` (`tests/Fuju.Tests/Editing`), with `TestNativeTextField` and `TestOptions.NativeTextFields`.

## Accessibility

`IPlatformWindow.ConnectAccessibility`, `AccessibilityTree` (`RequestActivation`, `AssistiveTechnologyAttached`, `Deactivate`, `ReadRoot`, `Acknowledge`,
`FocusedElementId`, `Perform`, `CoordinateScale`), `IPlatformAccessibility.TreeChanged`:
[`Accessibility.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Platform/Accessibility.cs); the elements,
`AccessibleElement` (with its `Node`), roles and states:
[`src/Fuju/Accessibility`](https://github.com/eimsound/Fuju/tree/main/src/Fuju/Accessibility). Summary and how Fuju's
platforms connect:
[platforms, "Accessibility adapters"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/platforms.md#accessibility-adapters).

## Files

File pickers and kept access: `IPlatformFilePicker` (`PickAsync`, and `SaveAsync`, whose default asks and then
writes), `FilePickerRequest`, `IPlatformStorageAccess`:
[`FilePicker.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Platform/FilePicker.cs). The items a picker
returns subclass `FileItem` and `FolderItem` through their protected constructors (`OpenReadAsync`, `OpenWriteAsync`,
`CanWrite`, `GetItemsAsync`, `CreateFileAsync`, `Remember`):
[`StorageItems.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Desktop/StorageItems.cs). A `SaveAsync`
override writes the chosen file through its `OpenWriteAsync` as the default does (the member's remarks); a platform's
`Remember` tokens carry a prefix of its own, `file:` being the core's. The core's side is guarded by
`FilePickerTests` and `StorageItemTests` (`tests/Fuju.Tests/Desktop`).

## Selection by an application

`FujuPlatformPackage`, `FujuPlatformPackageVersion`, `FujuPlatformPackagePlatform` in `Fuju.Sdk`:
[delivery, "Fuju.Sdk and platform selection"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/delivery.md#fujusdk-and-platform-selection),
the comment at the top of [`Sdk.targets`](https://github.com/eimsound/Fuju/blob/main/src/Fuju.Sdk/Sdk/Sdk.targets),
[FUJU1001](https://github.com/eimsound/Fuju/blob/main/docs/diagnostics.md#fuju1001). Guarded by
`PackagingTests.TheSdkAcceptsAThirdPartyPlatformPackageAndRequiresItsVersion` (`tests/Fuju.Packaging.Tests`).

## Testing

`Fuju.Testing` (a package reference of the package's test project): `TestTextSystem`, `RecordingPaintSink`,
`TestOptions.PaintsIntoSink`, `TestOptions.NativeTextFields`, `UITest`:
[testing guide](https://github.com/eimsound/Fuju/blob/main/docs/guide/testing.md).
