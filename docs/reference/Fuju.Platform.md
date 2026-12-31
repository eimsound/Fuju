# `Fuju.Platform`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`AccessibilityTree`](#accessibilitytree) | A window's semantic tree as a platform sees it: what the core gives `IPlatformWindow.ConnectAccessibility`. The core implements it; the platform connects it to the system's accessibility interface and forwards what assistive technologies ask. |
| [`AppKitNativeWindow`](#appkitnativewindow) | An AppKit window. |
| [`AppleFrameworkAttribute`](#appleframeworkattribute) | Says that the component's native imports call into the Apple system framework `name` (`CoreMedia`, `AVFoundation`): a Native AOT executable for macOS or iOS binds them directly (`DirectPInvoke` of `/System/Library/Frameworks/<name>.framework/<name>`) and links the framework (`-framework <name>`). |
| [`AppleUsageDescriptionAttribute`](#appleusagedescriptionattribute) | Says that the component uses something Apple's systems ask the user about, and that the application's Info.plist must therefore say why under `key` (`NSCameraUsageDescription`, `NSMicrophoneUsageDescription`, `NSLocationWhenInUseUsageDescription`): without it, macOS and iOS end the process when the component asks. The application gives the sentence, which the system shows in its question, with a `FujuUsageDescription` item; a macOS bundle or an iOS application that references the component and gives none stops its build with an error naming the key and the component. |
| [`ClipboardContent`](#clipboardcontent) | What is put on the clipboard as text: plain text, which every clipboard takes, and other text formats by MIME type. Images are copied with `IClipboard.SetImageAsync`, files with `IClipboard.SetFilesAsync`. |
| [`CompositionClause`](#compositionclause) | One clause of an input method's composition, as the input method marks it: the parts it converts separately (the words of a Japanese phrase), one of which is the target the candidate window applies to. Text boxes underline each clause thinly and the target thickly, with a gap between clauses, as the system's own text views do. |
| [`DataFormat`](#dataformat) | A kind of data that a drag can carry: text, a URL, files, or a format the application defines. |
| [`DataFormatKind`](#dataformatkind) | Which kind of data a `Platform.DataFormat` names. |
| [`DragEffects`](#drageffects) | What dropping does with the dragged data, as the source allows it and the target chooses it. |
| [`DragImage`](#dragimage) | The picture that follows the pointer during a drag: a rendered node. |
| [`EditMenuItem`](#editmenuitem) | An item of a system edit menu: a standard command, or an item of the application's own (see `IEditMenuSource.EditItems`). |
| [`FilePickerKind`](#filepickerkind) | Which file picker to show. |
| [`FilePickerRequest`](#filepickerrequest) | What the core asks a platform's file picker to show: the application's options, copied when it asked. |
| [`FlatpakPermissionAttribute`](#flatpakpermissionattribute) | Says that the component needs a permission of Flatpak's sandbox on Linux: `finishArgument` as `flatpak-builder` takes it in a manifest's `finish-args` (`--device=all` for cameras, `--system-talk-name=org.freedesktop.login1`). Added to the Flatpak manifest Fuju's packaging writes. |
| [`FrameRateCategory`](#frameratecategory) | What a window's content needs from the display (`IPlatformWindow.SetFrameRateHint`), from least to most: the choice of a rate the system makes on a display that adapts its refresh rate (ProMotion on iOS, Android's adaptive refresh rate), which picks the lowest rate that fits what moves. |
| [`IClipboard`](#iclipboard) | The system clipboard, as a platform provides it through `IPlatform.Clipboard`. |
| [`IDropEvents`](#idropevents) | A window's drop targets as the platform sees them: the core implements it and passes it to `IPlatformDropTarget.EnableDrop`. All calls arrive on the UI thread. |
| [`IEditMenuSource`](#ieditmenusource) | What a system edit menu shows and where its commands go (see `Platform.IPlatformEditMenu`). |
| [`INativeTextFieldClient`](#inativetextfieldclient) | Callbacks raised by an `Platform.IPlatformNativeTextField` to synchronize user changes back to Fuju. |
| [`INotificationEvents`](#inotificationevents) | What a notification reports to the core. Called on the UI thread. |
| [`IPlatform`](#iplatform) | The operating system as the core sees it. |
| [`IPlatformAccessibility`](#iplatformaccessibility) | The platform's side of a window's accessibility, created by `IPlatformWindow.ConnectAccessibility`. |
| [`IPlatformContextMenu`](#iplatformcontextmenu) | The system's context menu, shown over one window (`Modifiers.NativeContextMenu`). A platform window implements it alongside `Platform.IPlatformWindow` where the system has one; the core finds it by a type test and shows its own drawn menu when the window does not implement it or declines. |
| [`IPlatformDragData`](#iplatformdragdata) | The data of a drag that is over a window, as the platform gives it to the core. One object per drag over a window: it lives from `IDropEvents.DragEnter` until the core disposes it, after the drag has left or the drop handler has finished. |
| [`IPlatformDragDrop`](#iplatformdragdrop) | The system's drag and drop for one window. A platform window implements it alongside `Platform.IPlatformWindow`; the core finds it by a type test and uses nothing of it unless the application has a drop target or a drag source in that window. |
| [`IPlatformDragSource`](#iplatformdragsource) | A drag this process started, as the platform sees it: the core implements it and passes it to `IPlatformDragDrop.BeginDrag`. All calls arrive on the UI thread. |
| [`IPlatformDropTarget`](#iplatformdroptarget) | A window that can receive drops, including a surface that cannot start a system drag, such as a web page. The core registers it only when the first drop target mounts. |
| [`IPlatformEditMenu`](#iplatformeditmenu) | Implemented by a platform window whose system shows the edit menu over text itself (iOS's `UIEditMenuInteraction`). A text's edit bar, the commands a finger gets on a selection, is then that menu instead of a drawn one: it looks and behaves as the system's own text views' does, and its Paste reads the clipboard without the system's permission prompt, which a drawn Paste cannot. The core finds it by a type test; a platform without it keeps the drawn bar. |
| [`IPlatformFilePicker`](#iplatformfilepicker) | The system's file pickers, shown on behalf of one window. A platform window implements it alongside `Platform.IPlatformWindow`; `Fuju.FilePicker` finds it by a type test. |
| [`IPlatformLocale`](#iplatformlocale) | Language and regional preferences of a platform or one of its windows. A window's own choice takes precedence, so each remote page can report its own settings. Report changes through `IWindowEvents.OnLocaleChanged`. |
| [`IPlatformMenuBar`](#iplatformmenubar) | The system's menu bar, set for the whole application (`Fuju.SystemMenuBar`). A platform implements it alongside `Platform.IPlatform` where the system has one; the core finds it by a type test, so an application that never sets a menu bar keeps none of it. |
| [`IPlatformNativeTextField`](#iplatformnativetextfield) | One of the platform's own text fields, placed into the paint stream via `IPaintSink.PlaceTextField`. |
| [`IPlatformNativeTextFields`](#iplatformnativetextfields) | Optional on a window (`Platform.IPlatformWindow`) that paints into a sink: provides platform-native text fields that take over editing inside `Fuju.TextEditorNode`. |
| [`IPlatformNotification`](#iplatformnotification) | A notification shown by `Platform.IPlatformNotifications`. |
| [`IPlatformNotifications`](#iplatformnotifications) | Notifications shown by the system (`Fuju.SystemNotification`). A platform implements it alongside `Platform.IPlatform` where the system has a notification service; the core finds it by a type test, so an application that never shows a notification keeps none of it. |
| [`IPlatformOpenRequests`](#iplatformopenrequests) | The system's requests to open files with the application: those it was started with (a double-click in the file manager, "Open with") and those it is given while it runs (a file dropped on its Dock icon, a document opened in it on iOS or Android). A platform implements it alongside `Platform.IPlatform`; the core finds it by a type test. |
| [`IPlatformPermissions`](#iplatformpermissions) | The system's own channel for the user's permissions, where it has one that works by name for any permission (`Fuju.SystemPermission`): Android's runtime permissions, the web's Permissions API, Windows' privacy settings, the system's settings page. A platform implements it alongside `Platform.IPlatform`; the core finds it by a type test, so an application that never asks for a permission keeps none of it. |
| [`IPlatformPopup`](#iplatformpopup) | A popup: a surface of its own, owned by another window, that never takes keyboard focus from it. Created with `IPlatformWindow.CreatePopup`. |
| [`IPlatformScrollBarWatch`](#iplatformscrollbarwatch) | Optional for an `Platform.IPlatform` whose "always show scroll bars" setting (`SystemAppearance.ScrollBars`) takes code of its own to read or watch: Windows' registry watcher, macOS's scroller style and its notification. |
| [`IPlatformSettingsStore`](#iplatformsettingsstore) | Where the system keeps an application's settings (`Fuju.AppSettings`): string values by key, per user and per application, kept across runs. A platform implements it alongside `Platform.IPlatform`; the core finds it by a type test the first time a setting is read, so an application without settings keeps none of it. |
| [`IPlatformStorageAccess`](#iplatformstorageaccess) | Keeps access to files and folders across runs where the system ties access to a grant rather than a path (a security-scoped bookmark, a persisted URI permission, a stored handle). A platform implements it alongside `Platform.IPlatform`; `StorageItem.RestoreAsync` asks it for every token it does not understand itself. |
| [`IPlatformTrayIcon`](#iplatformtrayicon) | One icon in the system's tray, created by `IPlatformTrayIcons.CreateTrayIcon`. |
| [`IPlatformTrayIcons`](#iplatformtrayicons) | Icons in the system's tray (`Fuju.TrayIcon`). A platform implements it alongside `Platform.IPlatform` where the system has a tray; the core finds it by a type test, so an application that never creates a tray icon keeps none of it. |
| [`IPlatformUriLauncher`](#iplatformurilauncher) | Opening a URI in the program the system has for it (`Fuju.UriLauncher`): a web address in the default browser, a `mailto:` address in the mail program. A platform implements it alongside `Platform.IPlatform` where the system can do that; the core finds it by a type test, so an application that never opens a URI keeps none of it. |
| [`IPlatformWindow`](#iplatformwindow) | A native window and the surface inside it. |
| [`ITrayIconEvents`](#itrayiconevents) | What a tray icon reports to the core. Called on the UI thread. |
| [`IWindowEvents`](#iwindowevents) | The callbacks through which a platform drives a window. The core implements this; platforms call it. |
| [`IWindowFeatureTarget`](#iwindowfeaturetarget) | The window features a platform window applies when `WindowOptions.ApplyFeatures` asks: one member per feature, called only for the features the options set. A platform implements it on its window class and keeps each feature's code reachable only from its member, so that an application that never sets a feature does not carry it. The defaults do nothing: a platform without a feature ignores it. |
| [`KeyCode`](#keycode) | A physical key: where the key is on the keyboard, whatever the layout prints on it. Modelled on the `code` values of the W3C UI Events specification; each member's name is the value that specification uses. |
| [`KeyEvent`](#keyevent) | A key press or release delivered to a window. |
| [`KeyEventKind`](#keyeventkind) | The kind of a key event. |
| [`MacEntitlementAttribute`](#macentitlementattribute) | Says that the component needs the macOS entitlement `key`, a Boolean set to true, in the application's signature: `com.apple.security.device.camera`, `com.apple.security.device.audio-input` and `com.apple.security.personal-information.location` for what the hardened runtime, with which a packaged application is signed, refuses without them. Merged into the application's own entitlements (`FujuCodesignEntitlements`), where its value wins. |
| [`MaterialRequest`](#materialrequest) | What the core asks a popup's surface to show behind its content: a backdrop, behind a rounded rectangle, at an opacity. It describes the shape in the surface's own logical pixels, never as a platform mechanism. |
| [`MaterialSupport`](#materialsupport) | How much of a material a platform draws; what the core paints over it depends on it. |
| [`NativeTextFieldState`](#nativetextfieldstate) | Snapshot of styling and configuration properties for an `Platform.IPlatformNativeTextField`. |
| [`NativeWindow`](#nativewindow) | The window system's objects behind an open window (`AppWindow.Native`), for calling the system's own interfaces where Fuju has no call of its own. Each platform gives the subclass for its system: test for it with a pattern (`window.Native is WaylandNativeWindow wayland`). Its members read the current values: read them where they are used, on the UI thread, and keep none for later. |
| [`NotificationRequest`](#notificationrequest) | What a platform is asked to show (`IPlatformNotifications.ShowNotification`). |
| [`OpenRequestQueue`](#openrequestqueue) | Holds a platform's open requests (`Platform.IPlatformOpenRequests`) until the core observes them, and delivers them in order. UI thread only. |
| [`PinchEvent`](#pinchevent) | A trackpad's pinch or rotation, as the system recognises it (macOS' magnify and rotate gestures, a pinch or rotation on an iPad's trackpad, Wayland's pointer gestures, Safari's gesture events). A touch screen's fingers are not reported this way: they arrive as pointer events, and the core recognises their pinch itself. A system that recognises the pinch and the rotation as two gestures reports them as one: it starts with the first and ends with the last. |
| [`PlatformEntryAttribute`](#platformentryattribute) | Declares, on a platform's assembly, the platform an application's `[Main]` entry point starts when the application is built for `PlatformEntryAttribute.Platform` and references the assembly. |
| [`PlatformEntryKind`](#platformentrykind) | How a platform's host starts an application: the shape of the entry point `[Main]` generates for it. |
| [`PointerButton`](#pointerbutton) | A pointer button. |
| [`PointerEvent`](#pointerevent) | A pointer event delivered to a window. |
| [`PointerEventKind`](#pointereventkind) | The kind of a pointer event. |
| [`PointerType`](#pointertype) | The kind of device behind a pointer. |
| [`PopupAdjustments`](#popupadjustments) | What a platform may do to keep a popup on screen, in this order: flip, slide, then shrink. |
| [`PopupAlignment`](#popupalignment) | How a popup lines up with its anchor along the anchor's side: for `PopupSide.Below` and `PopupSide.Above`, horizontally; for `PopupSide.Left` and `PopupSide.Right`, vertically. Physical, like `Platform.PopupSide`. |
| [`PopupPlacement`](#popupplacement) | Where a popup's content went: its bounds and the side of the anchor it ended up on. |
| [`PopupPositioner`](#popuppositioner) | The placement rule every platform with screen coordinates applies (Windows, macOS, X11, the fake platform, an in-page popup on the web), so that a popup lands in the same place on each. Wayland gives the same request to the compositor's `xdg_positioner` instead, whose anchor, gravity and constraint adjustments express it. |
| [`PopupRequest`](#popuprequest) | What the core asks for when it opens or moves a popup: a rectangle of the owner to anchor to, a side, an alignment, a size, and what the platform may change to keep the popup on screen. It describes the popup by its relation to the owner, never by screen coordinates, so that a platform without global coordinates (Wayland's `xdg_positioner`) or without separate windows (the web) can honour it. |
| [`PopupSide`](#popupside) | The side of its anchor a popup opens on. Physical: the core has already resolved start and end. |
| [`ScrollEvent`](#scrollevent) | A wheel or trackpad scroll delivered to a window. |
| [`ScrollPhase`](#scrollphase) | Where a scroll event falls in a gesture, for devices that report gestures. |
| [`ScrollProfile`](#scrollprofile) | Parameters that shape the smooth glide of discrete mouse-wheel notches on a platform: base and minimum durations (shorter on fast repeated flicks via inverse-delta scaling), launch slope of the monotonic cubic Hermite easing (0 to 3, where 3 is cubic ease-out), and the minimum slope kept when continuing in the same direction. |
| [`SystemAppearance`](#systemappearance) | The user's appearance settings as the system reports them: light or dark, high contrast and its colours, the accent colour and its palette, whether to reduce motion and transparency, how scroll bars show, and the hover, menu and caret blink times. Read through `IPlatform.Appearance`; the default theme follows it. |
| [`TextCommand`](#textcommand) | A text editing command: what an editing key does in a text box. The core's key tables (Windows', which Linux shares, and macOS's) map key presses to these; on macOS the system decides instead, through its key bindings (the user's `DefaultKeyBinding.dict` included), and the platform reports the commands it sends (`doCommandBySelector:`) through `IWindowEvents.OnTextCommand`. |
| [`TextInputContent`](#textinputcontent) | The text of the element that takes text, as an input method sees it: its length, the selection, the composition and a version that changes with every edit. The characters themselves are read when the input method asks, through `IWindowEvents.ReadText`; changes the input method makes come back through `IWindowEvents.OnTextReplace` and `IWindowEvents.OnTextSelect`. |
| [`TextInputPurpose`](#textinputpurpose) | What kind of text the focused element takes, for on-screen keyboards and input methods to adapt to. |
| [`TextInputState`](#textinputstate) | What the core tells a window about text input: whether the focused element takes text and, if so, where its caret is, so that the platform can enable its input method, show an on-screen keyboard and place an input method's candidate window next to the caret, and what of its text the input method may see (`TextInputState.Content`). |
| [`TouchOverscroll`](#touchoverscroll) | What a scrolling container shows when a finger drags or flings its content past an edge. |
| [`WaylandNativeWindow`](#waylandnativewindow) | A Wayland window: an `xdg_toplevel` on a `wl_surface`. |
| [`Win32NativeWindow`](#win32nativewindow) | A Win32 window. |
| [`WindowFeature`](#windowfeature) | A window feature that `Platform.WindowOptions` asks a platform for; see `WindowOptions.ApplyFeatures`. |
| [`WindowOptions`](#windowoptions) | What an application asks for when it opens a window. |
| [`X11NativeWindow`](#x11nativewindow) | A window of an X server. |
| [`iOSEntitlementAttribute`](#iosentitlementattribute) | Says that the component needs the iOS entitlement `key`, a Boolean set to true, in the application's signature (`com.apple.developer.healthkit`), which its provisioning profile must also allow. Added to the iOS build's `CustomEntitlements`, unless the application sets the entitlement itself. |

## AccessibilityTree

`abstract class AccessibilityTree`

A window's semantic tree as a platform sees it: what the core gives `IPlatformWindow.ConnectAccessibility`. The core implements it; the platform connects it to the system's accessibility interface and forwards what assistive technologies ask.

**Constructors**

None that is public or protected.

**Properties**

- `abstract bool HasAssistiveTechnology { get; }`: Whether an assistive technology reads the window, as far as the platform can tell: what `AppWindow.HasAssistiveTechnology` gives the application. Unlike `AccessibilityTree.IsActive` it stays `false` when the platform activates the tree by itself (in a browser) or a test reads it.
- `abstract bool IsActive { get; }`: Whether an assistive technology has activated the tree and the core keeps it current.
- `abstract float CoordinateScale { get; set; }`: What the platform's coordinates are per logical pixel; see the remarks. Setting it sends the change.
- `abstract nint AccessKitUserData { get; }`: The user data to pass with the callbacks below: a handle to this tree, valid until the window closes.
- `abstract ulong FocusedElementId { get; }`: The identifier (`AccessibleElement.Id`) of the element that currently has keyboard focus, or `0` if there is none. UI thread.
- `bool DescribesFocusAction { get; set; }`: Whether an element that takes the keyboard focus carries AccessKit's focus action: `true`, the default. A platform whose adapter never performs that action and takes it as making an element a leaf whose content is not exposed (AccessKit's iOS adapter, which would hide a focusable scroll viewer's or list's content from VoiceOver) sets it to `false` when it connects, before the tree is first sent.
- `static delegate* unmanaged<nint, nint, void> AccessKitActionHandler { get; }`: AccessKit's action handler, callable from any thread: posts the request to the UI thread.
- `static delegate* unmanaged<nint, nint> AccessKitActivationHandler { get; }`: AccessKit's activation handler for adapters that call it on the UI thread (macOS, Windows): activates the tree and returns the full tree update, or null if the window is gone.
- `static delegate* unmanaged<nint, nint> AccessKitActivationHandlerFromAnyThread { get; }`: AccessKit's activation handler for adapters that call it on another thread (Linux): returns null, so that AccessKit waits, and posts the activation; the full tree then comes through `IPlatformAccessibility.TreeChanged`.
- `static delegate* unmanaged<nint, nint> AccessKitUpdateFactory { get; }`: The tree-update factory to pass to an adapter's `update_if_active` from `IPlatformAccessibility.TreeChanged`: returns the changes since the last update (the full tree after an activation through `AccessibilityTree.AccessKitActivationHandlerFromAnyThread`). UI thread.
- `static delegate* unmanaged<nint, void> AccessKitDeactivationHandler { get; }`: AccessKit's deactivation handler, callable from any thread.

**Methods**

- `abstract AccessibleElement? ReadRoot()`: Reads a snapshot of the window's semantic tree, activating it if it is not active yet. Returns `null` if the window has no root node yet or the tree has been disposed. UI thread.
- `abstract bool Perform(ulong id, in SemanticActionRequest request)`: Carries out an assistive technology's request for the element `id`; on the UI thread.
- `abstract int Acknowledge()`: For a platform that reads the tree without AccessKit (through `WindowHost.ReadAccessibility`): marks the changes reported by `IPlatformAccessibility.TreeChanged` as delivered, and returns how many elements changed. A platform that neither takes AccessKit's updates nor calls this loses nothing: the core drops the changes nobody took after each report.
- `abstract void Activate()`: Builds the tree now, on the UI thread, if it is not active yet.
- `abstract void AssistiveTechnologyAttached()`: An assistive technology asked for the window; any thread. AccessKit's activation handlers below call it. A platform without AccessKit calls it only if it knows that one is there; `AccessibilityTree.Deactivate` says that it has gone.
- `abstract void Deactivate()`: The assistive technologies have gone (AT-SPI says so; macOS and Windows never do): drops the tree. Any thread.
- `abstract void RequestActivation()`: Asks for the tree to be built on the UI thread, from any thread; the platform then gets a full tree through `IPlatformAccessibility.TreeChanged`.


## AppKitNativeWindow

`abstract class AppKitNativeWindow : NativeWindow`

An AppKit window.

**Constructors**

- `protected AppKitNativeWindow()`

**Properties**

- `abstract nint Window { get; }`: The `NSWindow`; 0 once it has closed.


## AppleFrameworkAttribute

`sealed class AppleFrameworkAttribute : Attribute`

Says that the component's native imports call into the Apple system framework `name` (`CoreMedia`, `AVFoundation`): a Native AOT executable for macOS or iOS binds them directly (`DirectPInvoke` of `/System/Library/Frameworks/<name>.framework/<name>`) and links the framework (`-framework <name>`).

**Constructors**

- `AppleFrameworkAttribute(string name)`: Says that the component's native imports call into the Apple system framework `name` (`CoreMedia`, `AVFoundation`): a Native AOT executable for macOS or iOS binds them directly (`DirectPInvoke` of `/System/Library/Frameworks/<name>.framework/<name>`) and links the framework (`-framework <name>`).

**Properties**

- `string Name { get; }`: The framework's name.


## AppleUsageDescriptionAttribute

`sealed class AppleUsageDescriptionAttribute : Attribute`

Says that the component uses something Apple's systems ask the user about, and that the application's Info.plist must therefore say why under `key` (`NSCameraUsageDescription`, `NSMicrophoneUsageDescription`, `NSLocationWhenInUseUsageDescription`): without it, macOS and iOS end the process when the component asks. The application gives the sentence, which the system shows in its question, with a `FujuUsageDescription` item; a macOS bundle or an iOS application that references the component and gives none stops its build with an error naming the key and the component.

**Constructors**

- `AppleUsageDescriptionAttribute(string key)`: Says that the component uses something Apple's systems ask the user about, and that the application's Info.plist must therefore say why under `key` (`NSCameraUsageDescription`, `NSMicrophoneUsageDescription`, `NSLocationWhenInUseUsageDescription`): without it, macOS and iOS end the process when the component asks. The application gives the sentence, which the system shows in its question, with a `FujuUsageDescription` item; a macOS bundle or an iOS application that references the component and gives none stops its build with an error naming the key and the component.

**Properties**

- `string Key { get; }`: The Info.plist key.


## ClipboardContent

`sealed class ClipboardContent`

What is put on the clipboard as text: plain text, which every clipboard takes, and other text formats by MIME type. Images are copied with `IClipboard.SetImageAsync`, files with `IClipboard.SetFilesAsync`.

**Constructors**

- `ClipboardContent(string text)`: Creates content of plain text.

**Properties**

- `int FormatCount { get; }`: The number of formats besides the plain text.
- `string Text { get; }`: The plain text.

**Methods**

- `string GetData(int index)`: The data of a format, in the order they were first set.
- `string GetMimeType(int index)`: The MIME type of a format, in the order they were first set.
- `string? Get(string mimeType)`: The data of a format, or `null` if the content does not have it.
- `void Set(string mimeType, string data)`: Sets a format besides the plain text, replacing what it held.


## CompositionClause

`readonly struct CompositionClause`

One clause of an input method's composition, as the input method marks it: the parts it converts separately (the words of a Japanese phrase), one of which is the target the candidate window applies to. Text boxes underline each clause thinly and the target thickly, with a gap between clauses, as the system's own text views do.

**Constructors**

- `CompositionClause(int start, int length, bool isTarget)`: Creates a clause.

**Properties**

- `bool IsTarget { get; }`: Whether it is the input method's target clause.
- `int Length { get; }`: The clause's length.
- `int Start { get; }`: Where the clause starts in the composition, in UTF-16 code units.


## DataFormat

`readonly struct DataFormat : IEquatable<DataFormat>`

A kind of data that a drag can carry: text, a URL, files, or a format the application defines.

**Properties**

- `DataFormatKind Kind { get; }`: The kind of data.
- `static DataFormat Files { get; }`: Files and folders.
- `static DataFormat Text { get; }`: Plain text.
- `static DataFormat Url { get; }`: A URL.
- `string? Name { get; }`: The name of a custom format; `null` for the others.

**Methods**

- `bool Equals(DataFormat other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static DataFormat Custom(string name)`: A format the application defines.

**Operators**

- `static bool operator !=(DataFormat left, DataFormat right)`: Whether two formats differ.
- `static bool operator ==(DataFormat left, DataFormat right)`: Whether two formats are the same.


## DataFormatKind

`enum DataFormatKind : byte`

Which kind of data a `Platform.DataFormat` names.

**Fields**

- `Custom = 3`: A format the application defines, named by `DataFormat.Name`.
- `Files = 2`: Files and folders, read as `Fuju.StorageItem`s (`Fuju.FileItem` and `Fuju.FolderItem`).
- `Text = 0`: Plain text, read as a `System.String`.
- `Url = 1`: A URL, read as a `System.String`.


## DragEffects

`[Flags] enum DragEffects : byte`

What dropping does with the dragged data, as the source allows it and the target chooses it.

**Fields**

- `Copy = 1`: The target makes a copy.
- `Link = 4`: The target makes a link, shortcut or alias to the original.
- `Move = 2`: The target takes the data and the source removes the original.
- `None = 0`: Nothing: the target refuses the drop, or the drag was cancelled.


## DragImage

`readonly struct DragImage`

The picture that follows the pointer during a drag: a rendered node.

**Constructors**

- `DragImage(byte[] Pixels, PixelSize Size, float Scale, Point Hotspot)`: Creates a drag image.

**Properties**

- `PixelSize Size { get; }`: The size in device pixels.
- `Point Hotspot { get; }`: Where the pointer is on the image, in logical pixels from its top-left corner.
- `bool IsEmpty { get; }`: Whether there is a picture.
- `byte[] Pixels { get; }`: The pixels: rows top to bottom, RGBA with premultiplied alpha. Empty when there is no image.
- `float Scale { get; }`: Device pixels per logical pixel.


## EditMenuItem

`readonly struct EditMenuItem : IEquatable<EditMenuItem>`

An item of a system edit menu: a standard command, or an item of the application's own (see `IEditMenuSource.EditItems`).

**Constructors**

- `EditMenuItem(TextCommand Command, string Title)`: Creates an item.

**Properties**

- `TextCommand Command { get; }`: The standard command, or `TextCommand.None` for an item of the application's own.
- `string Title { get; }`: The title, in the window's language.

**Methods**

- `bool Equals(EditMenuItem other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(EditMenuItem left, EditMenuItem right)`: Whether two items differ.
- `static bool operator ==(EditMenuItem left, EditMenuItem right)`: Whether two items are the same.


## FilePickerKind

`enum FilePickerKind : byte`

Which file picker to show.

**Fields**

- `Folder = 2`: Choose an existing folder.
- `Open = 0`: Choose one or several existing files to open.
- `Save = 1`: Choose where to save a file, possibly over an existing one.


## FilePickerRequest

`sealed class FilePickerRequest`

What the core asks a platform's file picker to show: the application's options, copied when it asked.

**Constructors**

None that is public or protected.

**Properties**

- `FilePickerKind Kind { get; }`: Open, save or folder.
- `FileType[] Types { get; }`: The kinds of file offered, the first one selected; empty for every file, and always for folders.
- `StorageItem? StartIn { get; }`: Where the picker starts: a folder, or a file whose folder it starts in; `null` for the system's choice (usually the last folder used).
- `bool AllowsMultiple { get; }`: Whether several files may be chosen; only ever true for `FilePickerKind.Open`.
- `string? StartFolderPath { get; }`: The folder `FilePickerRequest.StartIn` names in the local file system: the folder itself, or a file's folder; `null` when it has no local path.
- `string? SuggestedName { get; }`: The name a save picker suggests; `null` for the other pickers.
- `string? Title { get; }`: The title or message; `null` for the system's own.

**Methods**

- `static FilePickerRequest Create(FilePickerKind kind, bool allowsMultiple = false, string? title = null, FileType[]? types = null, StorageItem? startIn = null, string? suggestedName = null)`: Creates a request; for platforms' tests.


## FlatpakPermissionAttribute

`sealed class FlatpakPermissionAttribute : Attribute`

Says that the component needs a permission of Flatpak's sandbox on Linux: `finishArgument` as `flatpak-builder` takes it in a manifest's `finish-args` (`--device=all` for cameras, `--system-talk-name=org.freedesktop.login1`). Added to the Flatpak manifest Fuju's packaging writes.

**Constructors**

- `FlatpakPermissionAttribute(string finishArgument)`: Says that the component needs a permission of Flatpak's sandbox on Linux: `finishArgument` as `flatpak-builder` takes it in a manifest's `finish-args` (`--device=all` for cameras, `--system-talk-name=org.freedesktop.login1`). Added to the Flatpak manifest Fuju's packaging writes.

**Properties**

- `string FinishArgument { get; }`: The finish argument.


## FrameRateCategory

`enum FrameRateCategory : byte`

What a window's content needs from the display (`IPlatformWindow.SetFrameRateHint`), from least to most: the choice of a rate the system makes on a display that adapts its refresh rate (ProMotion on iOS, Android's adaptive refresh rate), which picks the lowest rate that fits what moves.

**Fields**

- `Content = 1`: Only content of a fixed rate moves (a video): it needs that many frames a second, and no more.
- `High = 3`: Fast motion: what the user's finger or pointer moves, a scroll, a fling. As many frames as the display gives.
- `None = 0`: Nothing moves: the display may slow down as far as it goes.
- `Normal = 2`: Ordinary animations (a fade, a control's transition): about 60 frames a second.


## IClipboard

`interface IClipboard`

The system clipboard, as a platform provides it through `IPlatform.Clipboard`.

**Properties**

- `bool SupportsCustomFormats { get; }`: Whether `IClipboard.SetContentAsync` and `IClipboard.GetFormatAsync` can carry an application-defined MIME type independently of plain text and HTML. The default is false. A caller can then avoid a second clipboard read on systems that cannot return the format or would ask the user for it.
- `bool SupportsCutFiles { get; }`: Whether the system's clipboard says that files were cut rather than copied, as Windows and Linux do. The default is false: macOS, iOS, Android and browsers have no such mark, so files are always copied there.
- `bool SupportsFiles { get; }`: Whether `IClipboard.GetFilesAsync` pastes files and folders. The default is false: on a platform that does not implement it, reading files returns `null` and copying them returns false. In a browser files can be pasted but not copied, which `IClipboard.SetFilesAsync` answers with false.
- `bool SupportsImages { get; }`: Whether `IClipboard.SetImageAsync` and `IClipboard.GetImageAsync` copy and paste images. The default is false: on a platform that does not implement them, setting an image returns false and reading one returns `null`.
- `bool? HasFiles { get; }`: Whether the clipboard offers files or folders for pasting, or `null` if finding out would need a read, a permission prompt or a wait for another application: on X11 while another application owns the selection, and in a browser. This checks the offered formats only, on Android the clip's description.
- `bool? HasImage { get; }`: Whether the clipboard offers an image for pasting, or `null` if finding out would need a read, a permission prompt or a wait for another application. This checks available formats where possible on Windows, macOS, iOS, Android and Wayland; X11 answers `null` while another application owns the selection, and a browser answers `null` because it knows its clipboard's types only by reading them.
- `bool? HasText { get; }`: Whether the clipboard offers text for pasting, or `null` if finding out would need a read, a permission prompt or a wait for another application. An edit menu hides Paste only on a definite negative. This checks available formats where possible. A text format can still yield an empty string.

**Methods**

- `ValueTask<StorageItem[]?> GetFilesAsync(CancellationToken cancellationToken = default)`: Reads the files and folders on the clipboard, as a file manager puts them there: the same items a drop of them gives.
- `ValueTask<bool> HasCutFilesAsync(CancellationToken cancellationToken = default)`: Whether the files on the clipboard were cut: whoever pastes them moves them instead of copying them. The default is false, as on systems without the mark (`IClipboard.SupportsCutFiles`).
- `ValueTask<bool> HasFormatAsync(string mimeType, CancellationToken cancellationToken = default)`: Whether the clipboard holds a format (`IClipboard.GetFormatAsync`), without reading it where the system allows: to enable a "Paste with formatting" command, or to choose what to read. The default answers for `text/plain` by reading the text.
- `ValueTask<bool> SetContentAsync(ClipboardContent content)`: Replaces the clipboard's contents with plain text and the content's other formats (HTML, Markdown), each under the name the system's applications look for. The default writes only the plain text, through `IClipboard.SetTextAsync`, as does a content without other formats.
- `ValueTask<bool> SetFilesAsync(IReadOnlyList<StorageItem> files, bool cut = false)`: Replaces the clipboard's contents with files and folders, for a file manager or another application to paste.
- `ValueTask<bool> SetImageAsync(ReadOnlyMemory<byte> png)`: Replaces the clipboard's contents with a PNG image.
- `ValueTask<bool> SetTextAsync(string text)`: Replaces the clipboard's contents with plain text.
- `ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)`: Reads the clipboard's image as PNG-encoded bytes: a PNG that another application copied as it is, or another image format (a DIB on Windows, TIFF or JPEG on macOS, for example) converted to PNG. The result can be shown with `ImageSource.FromBytes`.
- `ValueTask<string?> GetFormatAsync(string mimeType, CancellationToken cancellationToken = default)`: Reads the clipboard in a format by MIME type: `text/html` to paste another application's rich text with its formatting, `text/markdown`, or another format an application wrote under its MIME type. The default reads `text/plain` through `IClipboard.GetTextAsync` and nothing else, as on a platform that reads no other format.
- `ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)`: Reads the clipboard as plain text.


## IDropEvents

`interface IDropEvents`

A window's drop targets as the platform sees them: the core implements it and passes it to `IPlatformDropTarget.EnableDrop`. All calls arrive on the UI thread.

**Methods**

- `DragEffects DragEnter(IPlatformDragData data, Point position, DragEffects allowed, KeyModifiers modifiers)`: A drag entered the window.
- `DragEffects DragOver(Point position, DragEffects allowed, KeyModifiers modifiers)`: The drag moved within the window, or the modifier keys changed.
- `DragEffects Drop(Point position, DragEffects allowed, KeyModifiers modifiers)`: The drag was dropped on the window.
- `void DragLeave()`: The drag left the window, or was cancelled over it.


## IEditMenuSource

`interface IEditMenuSource`

What a system edit menu shows and where its commands go (see `Platform.IPlatformEditMenu`).

**Properties**

- `ReadOnlySpan<EditMenuItem> EditItems { get; }`: Everything the menu shows, in order: the commands of `IEditMenuSource.EditCommands` and, among them, items of the application's own, which the system shows by their titles and runs through `IEditMenuSource.PerformItem`. Empty from a source that has only the commands.
- `ReadOnlySpan<TextCommand> EditCommands { get; }`: The commands that apply now, in order: `TextCommand.Cut`, `TextCommand.Copy`, `TextCommand.Paste` and `TextCommand.SelectAll`, which the system shows as its own items.

**Methods**

- `string TitleOf(TextCommand command)`: The command's title, for a system that does not name it itself.
- `void OnDismissed()`: The menu went by itself: the user tapped elsewhere.
- `void Perform(TextCommand command)`: Runs a command the user picked. The menu has closed.
- `void PerformItem(int index)`: Runs an item of the application's own the user picked, by its place in `IEditMenuSource.EditItems`. The menu has closed.


## INativeTextFieldClient

`interface INativeTextFieldClient`

Callbacks raised by an `Platform.IPlatformNativeTextField` to synchronize user changes back to Fuju.

**Methods**

- `bool OnCompositionChanged(bool composing)`: Reports that the platform's input method started (`true`) or ended composing text in the field.
- `bool OnFocusChanged(bool focused)`: Reports that the platform control gained or lost keyboard focus due to user action within its window.
- `bool OnSelectionChanged(int anchor, int caret)`: Reports that the user moved the caret or selection, in UTF-16 code units.
- `bool OnTextReplaced(int start, int length, ReadOnlySpan<char> text)`: Reports that the user replaced `length` UTF-16 code units starting at `start` with `text`.
- `void OnPaste()`: Reports a paste the user made in a field whose state asks for it (`NativeTextFieldState.ReportsPaste`), in place of the control's own paste, which the platform holds back. The application's paste handlers hear of it; if none takes it, the core reads `IPlatform.Clipboard` and gives the field the resulting text. The clipboard answers with what was pasted, where the platform has that only with the paste (a browser's event).


## INotificationEvents

`interface INotificationEvents`

What a notification reports to the core. Called on the UI thread.

**Methods**

- `void OnActivated()`: The user activated the notification (clicked it, by the system's convention).
- `void OnButtonInvoked(int index)`: The user pressed a button of the notification, which has gone from the screen with it. Reported at most once for a notification, and not together with `INotificationEvents.OnActivated`.
- `void OnNotShown(string reason)`: The system refused the notification and does not show it: on macOS the user has not allowed notifications or the system does not allow them for the process, on Windows they are turned off for the application, on Linux the notification service answered with an error, on iOS the user has not allowed notifications, on Android the user did not give the permission or turned the application's notifications off. Reported at most once, during `IPlatformNotifications.ShowNotification` (which then returns `null`) or later.


## IPlatform

`interface IPlatform`

The operating system as the core sees it.

**Properties**

- `IClipboard? Clipboard { get; }`: The system clipboard, or `null` where the platform has none. The default is `null`.
- `IImageDecoder? ImageDecoder { get; }`: The platform's decoder of raster images, which must read at least PNG and JPEG (see `Imaging.IImageDecoder`), or `null`, the default, where the platform has none; loading a raster image then fails. Only the image loader reads it, the first time an application loads one, and `App.ImageDecoder` for a platform package, so an application that shows no image keeps none of the decoder's code.
- `ITextSystem TextSystem { get; }`: The platform's text system.
- `KeyModifiers PrimaryModifier { get; }`: The modifier this system's own shortcuts use, which `KeyModifiers.Primary` stands for in shortcut chords: `KeyModifiers.Meta` (`Command`) on Apple systems, `KeyModifiers.Control` elsewhere. The default is `KeyModifiers.Control`.
- `ScrollProfile WheelScrollProfile { get; }`: The platform's smooth-scrolling profile for discrete mouse-wheel notches; continuous trackpad deltas apply directly with the system's own momentum. The default is `ScrollProfile.Default`.
- `SystemAppearance Appearance { get; }`: The user's appearance settings now: light or dark, high contrast, accent colour, reduced motion. The default, for platforms that report nothing, is a light appearance with no accent colour.
- `TouchOverscroll TouchOverscroll { get; }`: What a scrolling container shows when a finger drags or flings its content past an edge: nothing, the default, or the bounce of iOS (`TouchOverscroll.Bounce`) or the stretch of Android (`TouchOverscroll.Stretch`). Only content that overflows its container along the drag is pulled past its edge.
- `bool FlingsScrollGestures { get; }`: Whether a scrolling container carries on, slowing down, a trackpad's scroll gesture whose fingers lift at speed (`ScrollPhase.Ended`): for a system that reports where the gesture ends and leaves the momentum to the application, as Wayland and X11 do and an iPad's trackpad. False, the default, where the system sends the momentum itself as further events (`ScrollEvent.IsMomentum`; macOS, Windows) or reports no phases.
- `bool HasDock { get; }`: Whether the system has a Dock in which an application may be shown or not (macOS); see `IPlatform.SetShowsInDock`. The default is `false`.
- `bool HasWindowButtons { get; }`: Whether windows have buttons (close, minimise, maximise): `true`, the default, on desktop systems; `false` on Android and iOS, where the system sizes, places and closes windows. Without them, `AppWindow.SystemDrawsWindowButtons` is `true`, so that a custom title bar draws none.
- `bool HasWindows { get; }`: Whether the application has windows of its own on this platform: `true`, the default, on every system with a screen; `false` on a platform with none, such as a server whose only windows are those other platforms show (`App.OpenMainWindow`). Without them the core never calls `IPlatform.CreateWindow`: when the platform is ready (the callback of `IPlatform.Run`, or `AppSession.OpenMainWindow`) it starts the application without a main window, calling `App.OnStarted` outside every window, and the application runs until it quits (`App.Quit`, then `IPlatform.Quit`) or the loop ends; windows on other platforms coming and going never end it. Work the application's state has outside every window runs through `IPlatform.Post`, one post at a time. `IPlatform.RunsWithoutWindows` is not read then.
- `bool OpensContextMenuOnRelease { get; }`: Whether a context menu opens when the secondary button is released, as on Windows (`WM_CONTEXTMENU` follows `WM_RBUTTONUP`, and WinUI raises `ContextRequested` on a right tap), rather than when it is pressed, as on macOS, GNOME and KDE. The default is `false`: on press. On Apple systems a press of the primary button with `Control` held is also a request (`IPlatform.PrimaryModifier` is `Meta` there).
- `bool RunsWithoutWindows { get; }`: Whether the system's convention is that an application runs on after its last window has closed, until the user quits it: `true` on macOS, where the application stays in the Dock and a click on its icon brings a window back. The core then keeps the application running without windows (unless the application ends with its last window, `App.QuitsWithLastWindow`) and routes the reopen request (`IPlatform.ObserveReopenRequests`) to it from the start. The platform never ends its event loop because its last window closed: the core calls `IPlatform.Quit` when the application ends. The default is `false`: the application ends with its last window.
- `bool SupportsMultipleWindows { get; }`: Whether the application may open a window besides those it has, at the time it is asked: `true`, the default, on desktop systems, on an iPad, and on Android where the system shows applications side by side; `false` on an iPhone and on an Android phone showing one application, where the window fills the screen. On Android it changes as the user enters or leaves split screen. Without it, a window declared with `UI.ShowWindow` does not open and `WindowHost.OpenWindow` throws; see `WindowHost.CanOpenWindows`.

**Methods**

- `IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)`: Opens a window and starts delivering its events.
- `TimeSpan RecommendedTimeout(TimeSpan original, TimeoutContent content)`: How long a message that goes away by itself should stay, given how long the application would show it: the user's accessibility timeout where the system has one and it is longer (Android's `AccessibilityManager.getRecommendedTimeoutMillis`, Windows' "Dismiss notifications after"), `original` elsewhere, the default.
- `void ObserveAppearance(Action? changed)`: Sets the callback the platform calls, on the UI thread, whenever `IPlatform.Appearance` may have changed; `null` stops it. The core sets one callback per platform and reads `IPlatform.Appearance` when it is called, so a platform may call it for changes that turn out to be none. The default does nothing: the appearance then never changes while the application runs.
- `void ObserveMemoryPressure(Action<bool>? warned)`: Sets the callback the platform calls, on the UI thread, when the system warns that memory is short: `false` when it asks applications to give back what they can rebuild, `true` when it is about to end applications to free memory. `null` stops it. The core sets one once it keeps something it can give back (decoded images) or code subscribes to `AppLifecycle.MemoryWarning`. The default does nothing: the system gives no such warning (the web).
- `void ObserveQuitRequests(Action? requested)`: Sets the callback the platform calls, on the UI thread, when the user or the system asks the whole application to quit (Cmd+Q, the Dock's or the menu's Quit on macOS; a log-off, restart or shutdown on Windows), or `null` to go back to the platform's own handling. While one is set the platform does not end the event loop or the session itself: it refuses the request for now (on Windows, with a shutdown-block reason while the application is asked) and calls the callback; the core asks its windows and calls `IPlatform.Quit` if they agree. A request that cannot wait for an answer (a forced shutdown) is the platform's to handle as it must. The core sets one only while a window that asks before closing is open, so an application without one never reaches this. The default does nothing: requests are handled as without a callback.
- `void ObserveReopenRequests(Func<bool>? requested)`: Sets the callback the platform calls, on the UI thread, when the user asks for the application itself while none of its windows shows: on macOS, a click on its Dock icon (`applicationShouldHandleReopen:hasVisibleWindows:` with no visible window, or none open). The callback shows a window and returns `true`, or returns `false` to leave the request to the platform's own handling. `null` stops it. The core sets one from the start where `IPlatform.RunsWithoutWindows` is `true`, and elsewhere once a window has been hidden. The default does nothing: the system has no such request.
- `void ObserveSuspension(Action<bool>? changed)`: Sets the callback the platform calls, on the UI thread, when the system is about to stop running the application's code (`true`) and when it runs it again (`false`): the computer going to sleep and waking on a desktop, the browser freezing a page and resuming it. `null` stops it. The core sets one once code reads `AppLifecycle.State`, and has done what the change asks of the application before the callback returns, so the platform calls it from the system's own notice, which may be the last chance to run. The default does nothing: the system gives no such notice (iOS and Android suspend an application in the background without one).
- `void ObserveTermination(Action? terminating)`: Sets the callback the platform calls, on the UI thread, when the system ends the application without asking it: the user's session ends (a log-out, restart or shutdown the application did not refuse), the system or another process tells the process to terminate (`SIGTERM`, `SIGINT`, `SIGHUP`), the user removes the application (iOS), the page is unloaded (the web). `null` stops it. The core sets one while an application runs and ends the application inside the callback (`App.Ending` is raised and its windows close), so the platform calls it from the system's own notice and lets the system go on when it returns: the process may be gone right after. Where the process goes on running (a signal), the platform ends its event loop after the callback, as `IPlatform.Quit` does. The default does nothing: the system gives no such notice.
- `void Post(Action action)`: Queues an action to run on the UI thread at the event loop's next opportunity. Unlike every other member, this one may be called from any thread.
- `void Quit()`: Asks the event loop to end, so that `IPlatform.Run` returns. It does not terminate the process, and windows that are still open stay open.
- `void Run(Action onReady)`: Hands control to the operating system's event loop. `onReady` is called once the application may create windows. On macOS, Windows and Linux the call returns after `IPlatform.Quit`, or when the user quits the application through the system (Cmd+Q on macOS); on platforms where the system owns the process lifetime it may never return.
- `void SetShowsInDock(bool shows)`: Shows the application in the Dock, the application switcher and the menu bar, or takes it out of them (on macOS, the activation policy: regular or accessory); see `App.ShowsInDock`. Called before the event loop runs for an application that starts out of the Dock, and whenever the application changes it. The default does nothing.


## IPlatformAccessibility

`interface IPlatformAccessibility : IDisposable`

The platform's side of a window's accessibility, created by `IPlatformWindow.ConnectAccessibility`.

**Methods**

- `void Announced(string message, LiveRegion urgency)`: The application announced a message (`WindowHost.Announce`), whether or not an assistive technology is attached; `urgency` is never `LiveRegion.Off`. A system's platform does nothing here: an attached assistive technology gets the message from the tree, as a live status element. A test platform records it, so that a test sees every announcement in order.
- `void TreeChanged()`: The active tree changed, or focus moved: the platform delivers the changes now (with AccessKit: `update_if_active` with `AccessibilityTree.AccessKitUpdateFactory`, then raising the queued events). Called on the UI thread, after a frame or from an input handler, never during layout or painting.


## IPlatformContextMenu

`interface IPlatformContextMenu`

The system's context menu, shown over one window (`Modifiers.NativeContextMenu`). A platform window implements it alongside `Platform.IPlatformWindow` where the system has one; the core finds it by a type test and shows its own drawn menu when the window does not implement it or declines.

**Methods**

- `bool ShowContextMenu(MenuEntry[] items, Point position, LayoutDirection direction, Action<MenuEntry> invoke)`: Shows a context menu at a point of the window's content.


## IPlatformDragData

`interface IPlatformDragData : IDisposable`

The data of a drag that is over a window, as the platform gives it to the core. One object per drag over a window: it lives from `IDropEvents.DragEnter` until the core disposes it, after the drag has left or the drop handler has finished.

**Properties**

- `DataFormat[] Formats { get; }`: The formats the drag offers, fixed for the drag: `DataFormat.Text`, `DataFormat.Url` and `DataFormat.Files` where the system's own formats for them are present, then every other format the system can name, as a custom format.
- `IPlatformDragSource? LocalSource { get; }`: The source object passed to `IPlatformDragDrop.BeginDrag`, when this process started the drag; otherwise `null`.

**Methods**

- `ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken)`: Reads one format, after the drop. The task completes on the UI thread.


## IPlatformDragDrop

`interface IPlatformDragDrop : IPlatformDropTarget`

The system's drag and drop for one window. A platform window implements it alongside `Platform.IPlatformWindow`; the core finds it by a type test and uses nothing of it unless the application has a drop target or a drag source in that window.

**Properties**

- `float DragThreshold { get; }`: How far, in logical pixels, a primary press must move before it becomes a drag: the system's setting where it has one (`SM_CXDRAG` on Windows), otherwise the platform's choice.

**Methods**

- `bool EnableDragGesture(Action<Point> start)`: Readies the system's own gesture for starting a drag, on a system that has one instead of a distance: iOS's drag interaction lifts what is under a long press of a finger, or under a press that moves with a pointer. The core calls it when the first drag source mounts in the window. A platform that readies one returns true and, when the system recognises the gesture during a primary press, calls `start` with the press's position: the core then starts the drag of the drag source pressed, calling `IPlatformDragDrop.BeginDrag` before `start` returns, or does nothing when no drag source is pressed. In such a window a press that moves past `IPlatformDragDrop.DragThreshold` starts no drag. The default returns false.
- `void BeginDrag(IPlatformDragSource source, in DragImage image)`: Starts a system drag from the primary press in progress.


## IPlatformDragSource

`interface IPlatformDragSource`

A drag this process started, as the platform sees it: the core implements it and passes it to `IPlatformDragDrop.BeginDrag`. All calls arrive on the UI thread.

**Properties**

- `DataFormat[] Formats { get; }`: The formats the drag offers, in the source's order of preference.
- `DragEffects AllowedEffects { get; }`: The effects the source allows.

**Methods**

- `bool IsExportable(DataFormat format)`: Whether a custom format can leave the process: the source has a serialiser for it.
- `object? Provide(DataFormat format)`: The data of one format, for a target in another process.
- `void Ended(DragEffects effect)`: The drag ended: dropped with `effect`, or cancelled (or refused by the target) with `DragEffects.None`. Called once; after it the platform drops its references to this object.


## IPlatformDropTarget

`interface IPlatformDropTarget`

A window that can receive drops, including a surface that cannot start a system drag, such as a web page. The core registers it only when the first drop target mounts.

**Methods**

- `void AddDropFormats(ReadOnlySpan<DataFormat> formats)`: Tells the platform which formats the window's drop targets accept, as targets mount: called after `IPlatformDropTarget.EnableDrop` with each target's accepted formats (only when it names any). A system that delivers a drag only to windows registered for one of its types (macOS's `registerForDraggedTypes:`) registers the custom ones; the platform always registers text, URLs, files and its own drags itself. The default does nothing.
- `void EnableDrop(IDropEvents events)`: Makes the window a drop target; drags over it are reported to `events`. Called at most once per window.


## IPlatformEditMenu

`interface IPlatformEditMenu`

Implemented by a platform window whose system shows the edit menu over text itself (iOS's `UIEditMenuInteraction`). A text's edit bar, the commands a finger gets on a selection, is then that menu instead of a drawn one: it looks and behaves as the system's own text views' does, and its Paste reads the clipboard without the system's permission prompt, which a drawn Paste cannot. The core finds it by a type test; a platform without it keeps the drawn bar.

**Methods**

- `void HideEditMenu()`: Hides the edit menu, if shown, without reporting it to its source.
- `void ShowEditMenu(Rect around, IEditMenuSource source)`: Shows the system's edit menu beside a selection, with the source's commands, replacing one already shown. The menu runs the command the user picks through `IEditMenuSource.Perform` and reports through `IEditMenuSource.OnDismissed` when it goes by itself (a tap elsewhere).


## IPlatformFilePicker

`interface IPlatformFilePicker`

The system's file pickers, shown on behalf of one window. A platform window implements it alongside `Platform.IPlatformWindow`; `Fuju.FilePicker` finds it by a type test.

**Methods**

- `Task<FileItem?> SaveAsync(FilePickerRequest request, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken)`: Saves a file: asks where and has `write` write it. The default asks first (`IPlatformFilePicker.PickAsync`) and then writes into the chosen file; a system that can only export a file that exists (iOS) overrides it to write first and then ask.
- `Task<StorageItem[]?> PickAsync(FilePickerRequest request, CancellationToken cancellationToken)`: Shows a picker owned by this window.
- `bool SupportsFilePicker(FilePickerKind kind)`: Whether the window can show this picker now. A platform whose picker depends on a service (the desktop portal on Linux) asks it; the answer may change while the application runs.


## IPlatformLocale

`interface IPlatformLocale`

Language and regional preferences of a platform or one of its windows. A window's own choice takes precedence, so each remote page can report its own settings. Report changes through `IWindowEvents.OnLocaleChanged`.

**Properties**

- `UiLocale Locale { get; }`: The current preferences, captured with `UiLocale.FromPreferences`.


## IPlatformMenuBar

`interface IPlatformMenuBar`

The system's menu bar, set for the whole application (`Fuju.SystemMenuBar`). A platform implements it alongside `Platform.IPlatform` where the system has one; the core finds it by a type test, so an application that never sets a menu bar keeps none of it.

**Methods**

- `void SetMenuBar(MenuBarItem[] items, Action<MenuEntry> invoke)`: Replaces the application's menus in the system's menu bar; an empty array leaves only the system's own.


## IPlatformNativeTextField

`interface IPlatformNativeTextField : IDisposable`

One of the platform's own text fields, placed into the paint stream via `IPaintSink.PlaceTextField`.

**Methods**

- `void SetFocused(bool focused)`: Gives keyboard focus to the platform field or takes it away.
- `void SetSelection(int anchor, int caret)`: Sets the selection in UTF-16 code units; equal indices place the caret.
- `void SetText(ReadOnlySpan<char> text)`: Replaces the field's text as an application change, without reporting back through `INativeTextFieldClient.OnTextReplaced`.
- `void Update(in NativeTextFieldState state)`: Updates the visual presentation and editing constraints of the field; called only when a field of `state` changes.


## IPlatformNativeTextFields

`interface IPlatformNativeTextFields`

Optional on a window (`Platform.IPlatformWindow`) that paints into a sink: provides platform-native text fields that take over editing inside `Fuju.TextEditorNode`.

**Methods**

- `IPlatformNativeTextField? CreateTextField(INativeTextFieldClient client)`: Creates a native text field bound to `client`, or returns `null` to keep Fuju's built-in rendering and editing.


## IPlatformNotification

`interface IPlatformNotification`

A notification shown by `Platform.IPlatformNotifications`.

**Methods**

- `void Withdraw()`: Removes the notification from the screen and from the system's list of notifications, if it is still there; nothing is reported for it afterwards. Calls after the first do nothing.


## IPlatformNotifications

`interface IPlatformNotifications`

Notifications shown by the system (`Fuju.SystemNotification`). A platform implements it alongside `Platform.IPlatform` where the system has a notification service; the core finds it by a type test, so an application that never shows a notification keeps none of it.

**Properties**

- `PermissionSource? NotificationPermission { get; }`: The platform's code for the permission to show notifications (`SystemPermission.Notifications`), where the system's notification framework asks for it and has no channel by name (`Platform.IPlatformPermissions`): the notification centre on macOS and iOS, the notifier's setting on Windows. `null`, the default, where the system asks nothing: the permission is then granted. Read once, on the UI thread, the first time the permission's status is read.
- `PixelSize NotificationImagePixelSize { get; }`: The largest size, in pixels, a picture is worth decoding at; the core fits the picture into it.
- `bool CanShowNotifications { get; }`: Whether the system can show this process's notifications: on macOS only in an application bundle, on Linux only with a session bus and a notification service on it. Read on the UI thread; a platform may ask the system the first time and keep the answer.
- `bool ShowsNotificationImages { get; }`: Whether the system shows a picture in a notification (`SystemNotification.SupportsImages`); `false` unless a platform says otherwise. Read on the UI thread, where `IPlatformNotifications.CanShowNotifications`.
- `int MaximumNotificationButtons { get; }`: How many buttons a notification can have (`SystemNotification.MaximumButtons`); zero, the default, where it has none. Read on the UI thread, where `IPlatformNotifications.CanShowNotifications`.

**Methods**

- `IPlatformNotification? ShowNotification(NotificationRequest request, INotificationEvents events)`: Shows a notification with a picture and buttons, as `IPlatformNotifications.ShowNotification` shows one without. The core calls this one; the default shows the title and the text only.
- `IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events)`: Shows a notification, or returns `null` and shows nothing where `IPlatformNotifications.CanShowNotifications` is `false`. Where the system asks the user's permission first, the notification is shown once the user has allowed it, and never if the user does not.
- `object? PrepareNotificationImage(DecodedImage image)`: Turns a decoded picture into what `NotificationRequest.Image` holds: a file, a bitmap, the bytes the system takes. Called off the UI thread, since encoding and writing take time. The core disposes the result if the notification is withdrawn before it is shown and the result is `System.IDisposable`.


## IPlatformOpenRequests

`interface IPlatformOpenRequests`

The system's requests to open files with the application: those it was started with (a double-click in the file manager, "Open with") and those it is given while it runs (a file dropped on its Dock icon, a document opened in it on iOS or Android). A platform implements it alongside `Platform.IPlatform`; the core finds it by a type test.

**Methods**

- `void ObserveOpenRequests(Action<StorageItem[]>? requested)`: Sets the callback the platform calls, on the UI thread, with the files and folders the system asks the application to open (never an empty array), or `null` to stop. Requests that arrived while none was set are delivered to the new callback before this returns.


## IPlatformPermissions

`interface IPlatformPermissions`

The system's own channel for the user's permissions, where it has one that works by name for any permission (`Fuju.SystemPermission`): Android's runtime permissions, the web's Permissions API, Windows' privacy settings, the system's settings page. A platform implements it alongside `Platform.IPlatform`; the core finds it by a type test, so an application that never asks for a permission keeps none of it.

**Methods**

- `Task<PermissionStatus>? RequestAsync(SystemPermission permission, IPlatformWindow? window)`: Asks the user, where the platform has a channel to ask through; `null` where it has none. The task completes, on any thread, with the status after the user's answer, or with the status as it is when the question was dismissed or could not be shown.
- `Task<bool> OpenSettingsAsync(SystemPermission permission)`: Shows the system's settings for the permission; whether the system showed them.
- `bool CanOpenSettings(SystemPermission permission)`: Whether the platform can show the system's settings where the user changes the permission (the application's page of the system's settings, or the page of the permission's kind). The default is `false`.
- `bool TryQuery(SystemPermission permission, out PermissionStatus status)`: The permission's status, where the platform has a channel for it (Android: its `SystemPermission.AndroidPermissions`; the web: its `SystemPermission.WebPermission`; Windows: its `SystemPermission.WindowsCapability`); `false` where it has none. Cheap: a platform whose system answers asynchronously keeps the last answer and refreshes the permission when the next arrives (`SystemPermission.Refresh`).
- `void Watch(SystemPermission permission)`: Starts reporting changes of the permission that the system announces, by calling `SystemPermission.Refresh` on the UI thread. Called once per permission, the first time its status is read. The default reports nothing: the core reads the status again whenever the application becomes active, which is when a change made in the system's settings shows.


## IPlatformPopup

`interface IPlatformPopup : IPlatformWindow, IDisposable`

A popup: a surface of its own, owned by another window, that never takes keyboard focus from it. Created with `IPlatformWindow.CreatePopup`.

**Properties**

- `PopupPlacement Placement { get; }`: Where the content is now, relative to the owner's content, and the side it ended up on.

**Methods**

- `void Place(in PopupRequest request)`: Moves or resizes the popup as a new request says (the anchor moved, the content changed size). The placement is resolved again from scratch; a change of size is reported through `IWindowEvents.OnResize`.


## IPlatformScrollBarWatch

`interface IPlatformScrollBarWatch`

Optional for an `Platform.IPlatform` whose "always show scroll bars" setting (`SystemAppearance.ScrollBars`) takes code of its own to read or watch: Windows' registry watcher, macOS's scroller style and its notification.

**Methods**

- `void WatchScrollBars()`: From now on, report changes of the scroll-bar setting through the appearance callback given to `IPlatform.ObserveAppearance`, while one is set. UI thread only.


## IPlatformSettingsStore

`interface IPlatformSettingsStore`

Where the system keeps an application's settings (`Fuju.AppSettings`): string values by key, per user and per application, kept across runs. A platform implements it alongside `Platform.IPlatform`; the core finds it by a type test the first time a setting is read, so an application without settings keeps none of it.

**Methods**

- `string? ReadSetting(string key)`: The value stored for a key, or `null` if there is none.
- `void WriteSetting(string key, string? value)`: Stores a value for a key, or removes it for `null`.


## IPlatformStorageAccess

`interface IPlatformStorageAccess`

Keeps access to files and folders across runs where the system ties access to a grant rather than a path (a security-scoped bookmark, a persisted URI permission, a stored handle). A platform implements it alongside `Platform.IPlatform`; `StorageItem.RestoreAsync` asks it for every token it does not understand itself.

**Methods**

- `Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken)`: The item a token from one of this platform's items' `StorageItem.Remember` names.
- `string? RememberPath(string path)`: A token for a path-backed item (`StorageItem.FromPath`) where a path alone would not give access in a later run (a sandboxed macOS application's security-scoped bookmark); `null` to let the core use the path. The default is `null`.


## IPlatformTrayIcon

`interface IPlatformTrayIcon : IDisposable`

One icon in the system's tray, created by `IPlatformTrayIcons.CreateTrayIcon`.

**Properties**

- `bool IsShown { get; }`: Whether the system shows the icon now that it has an image (or a title shown alone). `true` unless a platform says otherwise; one whose desktop can stop showing icons by itself (Linux, when the panel that hosts them goes) reports each change with `ITrayIconEvents.OnShownChanged`. Read only while the icon has an image, or a title where `IPlatformTrayIcons.ShowsTitleWithoutImage`.

**Methods**

- `void SetActivates(bool activates)`: Whether `TrayIcon.Activated` is set; `false` until the first call. A system that lets an icon say that a click opens its menu (Linux's `ItemIsMenu`) says so for an icon with a menu and no action. Ignored where the system has no such setting.
- `void SetImage(DecodedImage? image, Size size)`: Shows the icon with an image, or changes its image; `null` removes the image, keeping the icon's other settings, and the icon with it until the next image, unless it has a title that the system shows alone (`IPlatformTrayIcons.ShowsTitleWithoutImage`).
- `void SetMenu(MenuEntry[]? items)`: Sets the menu the icon opens; `null` for none. The platform reads titles, accelerators and structure during the call and reads the enabled, checked and selected state each time the menu opens.
- `void SetMenuDirection(LayoutDirection direction)`: Sets the direction the menu is laid out in: the application's interface direction, given before the first menu opens and again when it changes. Left to right until the first call. The default ignores it, for a system whose tray menus have no direction of their own.
- `void SetTemplate(bool template)`: Whether the image is a template, which the system tints for the light or dark menu bar (macOS). A platform whose system has no such images ignores it.
- `void SetTitle(string? text)`: Sets the text the system shows beside the image in the tray (`TrayIcon.Title`); `null` for none, never empty. Where `IPlatformTrayIcons.ShowsTitleWithoutImage`, an icon with a title and no image shows the title alone. A platform whose system shows no text in its tray ignores it.
- `void SetToolTip(string? text)`: Sets the text the system shows when the pointer rests on the icon; `null` or empty for none.


## IPlatformTrayIcons

`interface IPlatformTrayIcons`

Icons in the system's tray (`Fuju.TrayIcon`). A platform implements it alongside `Platform.IPlatform` where the system has a tray; the core finds it by a type test, so an application that never creates a tray icon keeps none of it.

**Properties**

- `PixelSize TrayIconPixelSize { get; }`: The size, in device pixels, the system shows a tray icon's image at: the core decodes the image to cover it. Read each time an image is decoded, and again after `ITrayIconEvents.OnIconSizeChanged`.
- `bool ShowsTitleWithoutImage { get; }`: Whether the system shows an icon that has a title (`IPlatformTrayIcon.SetTitle`) and no image: the title alone, as macOS shows a status item of text. `false` unless a platform says otherwise: the icon is then shown only while it has an image.
- `bool ShowsTrayIcons { get; }`: Whether the system shows tray icons now: `TrayIcon.IsSupported`. `true` unless a platform says otherwise; a platform whose desktop can gain or lose its tray while the application runs (Linux) answers for the moment it is asked.
- `float TrayIconScale { get; }`: Device pixels per logical pixel where the tray shows: decides which high-DPI variant of an image file is read (`logo@2x.png`).

**Methods**

- `IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events)`: Creates an icon, not yet shown: the system shows it once it has an image (`IPlatformTrayIcon.SetImage`), or a title where `IPlatformTrayIcons.ShowsTitleWithoutImage`.


## IPlatformUriLauncher

`interface IPlatformUriLauncher`

Opening a URI in the program the system has for it (`Fuju.UriLauncher`): a web address in the default browser, a `mailto:` address in the mail program. A platform implements it alongside `Platform.IPlatform` where the system can do that; the core finds it by a type test, so an application that never opens a URI keeps none of it.

**Properties**

- `bool CanOpenUris { get; }`: Whether the system can open URIs for this process: on Linux only with a desktop portal on the session bus or `xdg-open` on the path. Read on the UI thread; a platform may ask the system the first time and keep the answer.

**Methods**

- `Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)`: Asks the system to open a URI in the program it has for the URI's scheme. Does not throw when the system refuses: the task's result says so.


## IPlatformWindow

`interface IPlatformWindow : IDisposable`

A native window and the surface inside it.

**Properties**

- `Edges KeyboardInsets { get; }`: The area along each physical edge of the window currently covered by an on-screen keyboard, in logical pixels. Changes are reported through `IWindowEvents.OnSafeAreaChanged`.
- `Edges SafeAreaInsets { get; }`: The area along each physical edge of the window obscured by system bars, display cutouts or rounded corners, in logical pixels. Changes are reported through `IWindowEvents.OnSafeAreaChanged`.
- `IPaintSink? PaintSink { get; }`: What the window's content is painted into instead of a scene, or `null` (the default) for a window drawn by its `IPlatformWindow.Renderer`. Read once, when the window is created.
- `IRenderer Renderer { get; }`: The renderer that draws to this window's surface.
- `NativeWindow? Native { get; }`: The window system's objects behind the window, for `AppWindow.Native`, or `null` (the default) where the platform offers none. A platform returns the subclass of `Platform.NativeWindow` for its system, one object for the window's lifetime whose members read the current values.
- `PixelSize PixelSize { get; }`: The size of the renderer's surface, in device pixels. It is the platform's exact figure, which need not equal `IPlatformWindow.Size` times `IPlatformWindow.Scale` rounded.
- `Point Position { get; }`: Where the content's top-left corner is, in logical pixels from the top-left corner of the primary screen's work area (see `WindowOptions.Position`); moves are reported through `IWindowEvents.OnMoved`.
- `Rect SystemTitleBarControls { get; }`: With a custom title bar, the part of the content the system's own window controls cover, in logical pixels of the content (macOS's traffic lights), which the application should keep clear of; empty where the application draws every control or the system draws the title bar.
- `Size Size { get; }`: The content size, in logical pixels.
- `TimeSpan? FrameClockNow { get; }`: The time now on the clock of the timestamps `IWindowEvents.OnFrame` gives, or `null` to leave it to the core: what a wait that starts between frames counts from (a long press, from the moment the finger landed, however long the window has been still), and the clock an event's time is on (`PointerEvent.Time`, `ScrollEvent.Time`, `PinchEvent.Time`).
- `WindowState State { get; }`: The window's state now; changes are reported through `IWindowEvents.OnStateChanged`.
- `bool IsFocused { get; }`: Whether the window has keyboard focus now. Changes are reported through `IWindowEvents.OnFocusChanged`. The default, for platforms that do not track focus, is `true`.
- `bool IsOccluded { get; }`: Whether the system says that nothing of the window can be seen now, although the application has not hidden it (`IPlatformWindow.SetVisible`) and it is not minimised: covered by other windows, on a virtual desktop or workspace that is not shown, its application hidden (Cmd+H on macOS), its scene or activity in the background (iOS, Android), its page in a tab that is not shown (the web). Changes are reported through `IWindowEvents.OnOcclusionChanged`. The default, for a platform that cannot tell, is `false`: the window counts as seen while it is shown and not minimised.
- `float Scale { get; }`: Device pixels per logical pixel.
- `nint NativeHandle { get; }`: The operating system's native handle for this window (`HWND` on Windows, `NSWindow` on macOS, the `wl_surface` under Wayland and the window's XID under X11), or `0` where the platform has none or the window is closed.

**Methods**

- `IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)`: Connects the window to the system's assistive technologies: the platform answers their questions about the window from `tree` (see `Platform.AccessibilityTree`). The core calls it once, right after creating the window, and only in applications that keep accessibility (the `Fuju.Accessibility.IsSupported` feature switch). The platform does as little here as the system allows: the core builds nothing until an assistive technology asks, and the platform should create its adapter then too (macOS does); where the system requires it earlier, it is created here (Windows: UI Automation must be initialised before the first `WM_GETOBJECT`). The default returns `null`: the platform has no accessibility, and the window is invisible to assistive technologies. Popups are not connected: their content is part of the tree of the window that opened them.
- `IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)`: Opens a popup owned by this window (which may itself be a popup): a surface of its own placed as the request says, which may extend past this window, never takes the keyboard focus, stays above its owner and closes with it. See `Platform.IPlatformPopup` for what the platform does and reports. The default returns `null`: the platform has no popups, and the core does not open the popup.
- `MaterialSupport GetMaterialSupport(in Backdrop backdrop)`: How much of this system's part of `backdrop` the platform draws now: behind the whole window for a window (`WindowOptions.Backdrop`; the core paints the background colour where it is `MaterialSupport.None`), behind part of the surface for a popup (see `IPlatformWindow.SetMaterial`). `MaterialSupport.None` where nothing is stated for this system. It changes when the user turns transparency effects off or on, when the battery saver turns them off, or when a compositor starts or stops offering a blur; the platform then calls `IWindowEvents.OnMaterialSupportChanged`. The default, for platforms without materials, is `MaterialSupport.None`: the core paints the solid colour.
- `bool BeginWindowDrag()`: Asks the window system to move the window with the pointer press in progress, as a press on the title bar does: the system takes the pointer until the press is released, and the window receives no release for it. The call returns at once. The core calls it from `AppWindow.BeginWindowDrag`, inside the handling of a pointer event. A platform that accepts lets go of the press as `IPlatformWindow.ReleasePress` does, and the core then ends the press on its side as for `AppWindow.GivePressToSystem`. Where the window system moves windows, a platform implements it for every pointer type it can; the default does nothing and returns `false`, for systems without such a move.
- `bool InterpretKey()`: During `IWindowEvents.OnKey` for a key press, while text input is active: has the system's text handling interpret that press now, as it would once `OnKey` returned unhandled, and report what it makes of it before this returns: text through `IWindowEvents.OnTextInput`, compositions through the composition callbacks, editing commands through `IWindowEvents.OnTextCommand`. The press is then not interpreted again after `OnKey` returns. A text box calls it at its own place in the key's route, after the application's handlers, so that the system's key bindings decide what the key does in it.
- `void Activate()`: Brings the window to the front and gives it the keyboard focus, as far as the system's rules for taking the focus allow: shows it if it is hidden and restores it if it is minimised first. Where the system refuses to put the application in front (the user is working in another application and has not asked for this one), the platform does what the system does instead (Windows flashes the taskbar button, a Wayland compositor may mark the window as wanting attention) and reports no error. Activations that follow the user's own action reach the front: a click on the application's tray icon or its notification, on its Dock icon, or input in the application itself. The default does nothing.
- `void Close()`: Closes the window, without asking (`IWindowEvents.OnCloseRequested` is not called): its popups first, then the window itself. `IWindowEvents.OnClosed` is called once, before this method returns, after which no other callback arrives; a second call does nothing. Every platform keeps this guarantee, which the core relies on to tear the tree down at once.
- `void PerformLongPressFeedback()`: Gives the feedback a phone gives when a long press took effect (a text's word selected under the finger, a context menu about to open): a short vibration. The default does nothing, as on a desktop.
- `void ReleasePress()`: The core gave the press in progress to the window system (`AppWindow.GivePressToSystem`): forget it, since the system sends no release for a press it takes, and let go of any pointer capture or grab held for it, so that the system can take the pointer. A release of the press that still arrives may be reported: the core drops it. The default does nothing.
- `void RequestFrame()`: Asks for one `IWindowEvents.OnFrame` callback at the next display refresh. Calling it again before that callback arrives has no further effect.
- `void RequestFrameAfter(TimeSpan delay)`: Asks for one `IWindowEvents.OnFrame` callback no earlier than `delay` from now, on the clock of `OnFrame`'s timestamps: for waits (a scroll bar that fades two seconds after scrolling stops, a held repeat button's next repeat) during which nothing is drawn. A later call replaces an earlier one that is still pending; `IPlatformWindow.RequestFrame` is independent of it.
- `void SetAlwaysOnTop(bool alwaysOnTop)`: Puts the window above windows that are not always on top, or back among them.
- `void SetAppearance(bool isDark)`: Whether the content's theme is dark: what the platform draws for the window itself (its frame, title bar and window buttons, and the system material behind the content, `WindowOptions.Backdrop`) follows it instead of the system's appearance, so that it matches the content when the application chooses a theme of its own (light content on a light material on a dark system, and the reverse). The core calls it on a window, not a popup (a popup's material carries `MaterialRequest.IsDark`), before its first frame and whenever the system's appearance or the application's theme settings change (so possibly with the same value again); a high-contrast theme passes the darkness of its background. The default does nothing: the platform draws nothing of its own whose appearance could differ (the web's canvas).
- `void SetBackdrop(in Backdrop backdrop)`: Changes what shows behind the content; see `WindowOptions.Backdrop`.
- `void SetContentSize(Size size)`: Resizes the content, in logical pixels, keeping the top-left corner; the change is reported through `IWindowEvents.OnResize`. A window that is not normal is restored first.
- `void SetCursor(CursorShape cursor)`: Sets the cursor shown while the pointer is over the window's content. The platform keeps the shape and shows it again whenever the pointer comes back, until it is set again. The default does nothing.
- `void SetFrameRateHint(FrameRateCategory category, float framesPerSecond)`: What the window's content needs from the display from now on: `FrameRateCategory.High` while the user's input moves it or it scrolls, `FrameRateCategory.Normal` for ordinary animations, `FrameRateCategory.Content` with `framesPerSecond` while only content of a fixed rate moves (a video), `FrameRateCategory.None` once nothing does. The core says it when it changes: at once when the need rises, and when it falls only after it has stayed lower for a second, so it changes about once a second at most.
- `void SetMaterial(in MaterialRequest request)`: For a popup: shows this system's part of the request's backdrop behind a rounded rectangle of the surface, or takes it away (a solid backdrop), with the frame being presented; a later request replaces the earlier one. The core asks only for a material whose `IPlatformWindow.GetMaterialSupport` is not `MaterialSupport.None`, and only on a surface with alpha (a popup that is not opaque). Where the support is `MaterialSupport.None`, the platform draws nothing. The default does nothing.
- `void SetPosition(Point position)`: Moves the content's top-left corner, in the coordinates of `IPlatformWindow.Position`.
- `void SetSizeLimits(Size minimum, Size maximum)`: The content sizes the user may resize to, in logical pixels; zero in a direction for no limit. A window outside them is resized into them.
- `void SetState(WindowState state)`: Maximises, minimises, restores or makes the window full screen. A change is reported through `IWindowEvents.OnStateChanged` once it has happened.
- `void SetTextInput(in TextInputState state)`: Tells the platform whether the focused element takes text, where its caret is and what of its text the input method may see. The core calls it when focus moves, whenever the caret, the selection or the text changes, and before an input method's callback returns. The default does nothing.
- `void SetTitle(string title)`: Changes the title.
- `void SetVisible(bool visible)`: Hides the window or shows it again. A hidden window stays open: it keeps its content, size, position and state, receives no input, and is neither on the screen nor in the system's lists of windows (the taskbar, the window switcher, the Dock's window list). Showing does not take the keyboard focus: the window comes back where it was, in the state it was in, as the system orders a window it shows without activating it. The core calls it only with a change, and asks for no state change while the window is hidden. The default does nothing: the platform cannot hide its windows (the web), and the window stays shown.
- `void SetWindowButtonsOffset(Point offset)`: Moves the system's own window buttons of a custom title bar by an offset from where the system puts them; see `WindowOptions.WindowButtonsOffset`. The default does nothing: a platform whose custom title bar has no buttons of the system's ignores it.
- `void ShowSoftKeyboard()`: Asks for the on-screen keyboard while text input is active: the user pressed an element that takes text, or the program focused one. The core calls it after `IPlatformWindow.SetTextInput` has made text input active. Focus that comes back by itself (after the focused element went away) and focus moved with `Tab` do not ask, so the keyboard does not cover the window unasked; activating text input shows no keyboard on its own. The default does nothing, as on a system whose keyboard is a physical one.


## ITrayIconEvents

`interface ITrayIconEvents`

What a tray icon reports to the core. Called on the UI thread.

**Methods**

- `void OnActivated()`: The user activated the icon (by the system's convention: a click, or the keyboard).
- `void OnIconSizeChanged()`: `IPlatformTrayIcons.TrayIconPixelSize` or `IPlatformTrayIcons.TrayIconScale` changed (the display's scale changed): the core decodes the image again.
- `void OnMenuEntryChosen(MenuEntry entry)`: The user chose an entry of the icon's menu (never a header, a separator or a submenu).
- `void OnShownChanged()`: `IPlatformTrayIcon.IsShown` changed by the system's doing: the desktop started or stopped showing the icon. Not reported for the platform's own calls that remove the icon (an image of `null`, `IDisposable.Dispose`).


## IWindowEvents

`interface IWindowEvents`

The callbacks through which a platform drives a window. The core implements this; platforms call it.

**Properties**

- `bool MayPaste { get; }`: Whether a paste (`TextCommand.Paste`) would find something to paste where the focus is: a text box has it and the clipboard may have text, or the application takes pastes there. A platform whose system asks which standard actions apply answers with it for Paste. It does not read the clipboard's content.

**Methods**

- `FrameHit HitTestFrame(Point position)`: With a custom title bar (`WindowOptions.TitleBar`), what a point of the content is to the system: the drag area, a window button or ordinary content. The platform asks while the pointer moves over the window and before it handles a press; the answer must come from the last layout, without running any of the application's code. The default is `FrameHit.Client` everywhere.
- `Rect ReadTextBounds(int start, int length)`: Where a range of the focused element's text is shown, in logical window coordinates (as `TextInputState.CaretBounds`): the part of it on its first line, or the caret at its start when it is empty, so that the input method can put its windows beside the text it works on. An element that keeps its text to itself gives its caret; with none focused, and by default, the rectangle is empty, and the platform uses the caret bounds.
- `bool OnKey(in KeyEvent keyEvent)`: A key was pressed, repeated or released.
- `bool OnTextCommand(TextCommand command, bool extendSelection)`: The system's text handling turned a key press, or a menu item's standard action (`copy:`), into an editing command for the focused text-taking element: on macOS, a selector sent through `doCommandBySelector:` or to the first responder. Only platforms that interpret keys themselves (see `IPlatformWindow.InterpretKey`) send these; elsewhere the core's own key tables decide.
- `int HitTestText(Point point)`: The offset of the character of the focused element's text under a point in logical window coordinates, in UTF-16 code units; -1 where there is none (past a line's end, outside the element, an element that keeps its text to itself), and by default.
- `string ReadText(int start, int length)`: The input method reads the focused element's text: the characters of a range, while `TextInputState.Content` is available. The range is clamped to the text; an element that keeps its text to itself, or none, gives the empty string.
- `void OnCloseRequested()`: The user asked to close the window. The window stays open unless the core closes it.
- `void OnClosed()`: The window is gone. No further callbacks arrive. The receiver owns the window from here on and disposes it.
- `void OnCompositionEnd()`: The composition ended, accepted (its text has just arrived through `IWindowEvents.OnTextInput`) or cancelled.
- `void OnCompositionStart()`: An input method started a composition.
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)`: The text being composed changed.
- `void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)`: The text being composed changed, with the clauses the input method marks in it. A platform that reads clauses calls this instead of the overload without them; the default passes the update on without the clauses, and a text box then derives the underline from the selection (thin under the composition, thick under the selection).
- `void OnEffectSupportChanged()`: `IRenderer.SupportsEffect` may have changed after asynchronous shader compilation or validation failed. The core repaints the window so nodes and fallbacks update cleanly.
- `void OnFocusChanged(bool focused)`: The window gained or lost keyboard focus: it became, or stopped being, the window that receives key presses. The value a window starts with is `IPlatformWindow.IsFocused`. A composition in progress when the window loses focus is discarded by the platform without being reported; the core ends it on its side.
- `void OnFrame(TimeSpan timestamp)`: A frame was requested and the display is ready for it.
- `void OnLocaleChanged()`: The language preferences or regional settings reported by `Platform.IPlatformLocale` changed.
- `void OnMaterialSupportChanged()`: `IPlatformWindow.GetMaterialSupport` may have changed: the user turned transparency effects off or on, or the compositor started or stopped offering a blur. The core asks again and repaints what the answer changes.
- `void OnMoved()`: The window moved; `IPlatformWindow.Position` says where to, for a receiver that wants to know.
- `void OnOcclusionChanged(bool occluded)`: Whether the system says that nothing of the window can be seen changed (`IPlatformWindow.IsOccluded`). Called on the UI thread; the core holds the window's frames while it is occluded and has done what the change asks of the application (`AppLifecycle.State`, `AppWindow.IsOnScreen`) before this returns, so a platform calls it from the system's own callback, which may be the application's last chance to run.
- `void OnPinch(in PinchEvent pinchEvent)`: A trackpad pinched over the window, as the system recognised it. Where the system reports a trackpad's pinch only as `Ctrl` with the wheel, the platform sends that as a scroll instead.
- `void OnPlacementChanged()`: For a popup: the platform placed it again by itself (an adjustment after the screen changed, or a compositor's answer that arrives later, as Wayland's `configure` does), and `IPlatformPopup.Placement` changed. After `IPlatformPopup.Place` or creation the core reads the placement itself; a change of size comes through `IWindowEvents.OnResize` as well.
- `void OnPointer(in PointerEvent pointerEvent)`: A pointer event occurred.
- `void OnRendererReset()`: The window's renderer started again: it lost its device (a driver update or reset, a GPU removed or switched) and moved to a new one, or the system discarded its textures' contents. Every `Graphics.TextureId` the renderer handed out still exists, with its size and format, but its contents are undefined; the core uploads again what it draws (the glyph atlas rasterises its glyphs and colour paths again as they are drawn, the image atlas writes its bitmaps again from their pixels) and paints the next frame afresh. The frame being rendered when the loss was found may be dropped. Called on the UI thread, possibly from inside `IRenderer.Render`.
- `void OnResize(Size size, float scale)`: The window's content size or scale changed.
- `void OnSafeAreaChanged()`: The window's safe-area or on-screen keyboard insets (`IPlatformWindow.SafeAreaInsets`, `IPlatformWindow.KeyboardInsets`) changed.
- `void OnScroll(in ScrollEvent scrollEvent)`: A wheel or trackpad scrolled over the window.
- `void OnStateChanged(WindowState state)`: The window's state changed (the user maximised or restored it, say). The value it starts with is `IPlatformWindow.State`.
- `void OnTextInput(ReadOnlySpan<char> text)`: Text was entered: typed characters, a dead-key sequence's result, or an input method's accepted text.
- `void OnTextReplace(int start, int length, ReadOnlySpan<char> text)`: The input method replaces a range of the focused element's text: an autocorrection, an accepted suggestion, the deletion of the text around the caret. It is one edit, undone in one step, filtered as typed text is (a single-line field turns line breaks into spaces, the maximum length cuts it). A selection after the range moves with the text; one inside it, or a range that holds the selection, leaves the caret after the new text. A platform ends its composition before it replaces text outside it.
- `void OnTextSelect(int anchor, int caret)`: The input method moves the focused element's selection (or caret, when both ends are equal).


## IWindowFeatureTarget

`interface IWindowFeatureTarget`

The window features a platform window applies when `WindowOptions.ApplyFeatures` asks: one member per feature, called only for the features the options set. A platform implements it on its window class and keeps each feature's code reachable only from its member, so that an application that never sets a feature does not carry it. The defaults do nothing: a platform without a feature ignores it.

**Methods**

- `void UseAlwaysOnTop()`: The window stays above windows that are not.
- `void UseBackdrop(in Backdrop backdrop)`: The window has a backdrop other than `Backdrop.Solid`: transparent, or a material stated for some system, of which the platform reads its own system's part.
- `void UseCustomTitleBar()`: The application draws the title bar; see `TitleBarStyle.Custom`.
- `void UseHidden()`: The window opens hidden (see `WindowOptions.Hidden`): the platform creates it without showing it, and shows it, with the state and placement it would have opened with, when `IPlatformWindow.SetVisible` or `IPlatformWindow.Activate` first asks.
- `void UsePlacementKey(string key)`: The window's placement is remembered under a key; see `WindowOptions.PlacementKey`.
- `void UsePosition(Point position)`: The window opens at a position (see `WindowOptions.Position`) instead of centred.
- `void UseSizeLimits(Size minimum, Size maximum)`: The window has size limits; zero in a direction for no limit.
- `void UseState(WindowState state)`: The window opens in a state other than `WindowState.Normal`.
- `void UseWindowButtonsOffset(Point offset)`: The system's own window buttons move by an offset from where the system puts them; see `WindowOptions.WindowButtonsOffset`.


## KeyCode

`enum KeyCode : ushort`

A physical key: where the key is on the keyboard, whatever the layout prints on it. Modelled on the `code` values of the W3C UI Events specification; each member's name is the value that specification uses.

**Fields**

- `AltLeft = 51`: The left `Alt` key; `Option` on Apple keyboards.
- `AltRight = 52`: The right `Alt` key; `AltGr` on many layouts, `Option` on Apple keyboards.
- `ArrowDown = 77`: The down arrow.
- `ArrowLeft = 78`: The left arrow.
- `ArrowRight = 79`: The right arrow.
- `ArrowUp = 80`: The up arrow.
- `AudioVolumeDown = 147`: Volume down.
- `AudioVolumeMute = 148`: Mute.
- `AudioVolumeUp = 149`: Volume up.
- `Backquote = 1`: `'~` on a US keyboard.
- `Backslash = 2`: `\|` on a US keyboard.
- `Backspace = 53`: `Backspace`; `Delete` on Apple keyboards.
- `BracketLeft = 3`: `[{` on a US keyboard.
- `BracketRight = 4`: `]}` on a US keyboard.
- `BrowserBack = 129`: Browser back.
- `BrowserFavorites = 130`: Browser favourites.
- `BrowserForward = 131`: Browser forward.
- `BrowserHome = 132`: Browser home.
- `BrowserRefresh = 133`: Browser refresh.
- `BrowserSearch = 134`: Browser search.
- `BrowserStop = 135`: Browser stop.
- `CapsLock = 54`: `CapsLock`.
- `Comma = 5`: `,<` on a US keyboard.
- `ContextMenu = 55`: The context menu key.
- `ControlLeft = 56`: The left `Control` key.
- `ControlRight = 57`: The right `Control` key.
- `Convert = 65`: `変換` on a Japanese keyboard.
- `Delete = 70`: Forward delete.
- `Digit0 = 6`: `0)` on a US keyboard.
- `Digit1 = 7`: `1!` on a US keyboard.
- `Digit2 = 8`: `2@` on a US keyboard.
- `Digit3 = 9`: `3#` on a US keyboard.
- `Digit4 = 10`: `4$` on a US keyboard.
- `Digit5 = 11`: `5%` on a US keyboard.
- `Digit6 = 12`: `6^` on a US keyboard.
- `Digit7 = 13`: `7&` on a US keyboard.
- `Digit8 = 14`: `8*` on a US keyboard.
- `Digit9 = 15`: `9(` on a US keyboard.
- `Eject = 136`: Eject.
- `End = 71`: `End`.
- `Enter = 58`: `Enter` or `Return`.
- `Equal = 16`: `=+` on a US keyboard.
- `Escape = 100`: `Escape`.
- `F1 = 101`: `F1`.
- `F10 = 110`: `F10`.
- `F11 = 111`: `F11`.
- `F12 = 112`: `F12`.
- `F13 = 113`: `F13`.
- `F14 = 114`: `F14`.
- `F15 = 115`: `F15`.
- `F16 = 116`: `F16`.
- `F17 = 117`: `F17`.
- `F18 = 118`: `F18`.
- `F19 = 119`: `F19`.
- `F2 = 102`: `F2`.
- `F20 = 120`: `F20`.
- `F21 = 121`: `F21`.
- `F22 = 122`: `F22`.
- `F23 = 123`: `F23`.
- `F24 = 124`: `F24`.
- `F3 = 103`: `F3`.
- `F4 = 104`: `F4`.
- `F5 = 105`: `F5`.
- `F6 = 106`: `F6`.
- `F7 = 107`: `F7`.
- `F8 = 108`: `F8`.
- `F9 = 109`: `F9`.
- `Fn = 125`: `Fn`, where the system reports it.
- `Help = 72`: `Help`.
- `Home = 73`: `Home`.
- `Insert = 74`: `Insert`.
- `IntlBackslash = 17`: The key between the left `Shift` and `Z` on ISO keyboards.
- `IntlRo = 18`: `ろ` on a Japanese keyboard.
- `IntlYen = 19`: `¥` on a Japanese keyboard.
- `KanaMode = 66`: `カタカナ/ひらがな/ローマ字` on a Japanese keyboard.
- `KeyA = 20`: `A` on a US keyboard.
- `KeyB = 21`: `B` on a US keyboard.
- `KeyC = 22`: `C` on a US keyboard.
- `KeyD = 23`: `D` on a US keyboard.
- `KeyE = 24`: `E` on a US keyboard.
- `KeyF = 25`: `F` on a US keyboard.
- `KeyG = 26`: `G` on a US keyboard.
- `KeyH = 27`: `H` on a US keyboard.
- `KeyI = 28`: `I` on a US keyboard.
- `KeyJ = 29`: `J` on a US keyboard.
- `KeyK = 30`: `K` on a US keyboard.
- `KeyL = 31`: `L` on a US keyboard.
- `KeyM = 32`: `M` on a US keyboard.
- `KeyN = 33`: `N` on a US keyboard.
- `KeyO = 34`: `O` on a US keyboard.
- `KeyP = 35`: `P` on a US keyboard.
- `KeyQ = 36`: `Q` on a US keyboard.
- `KeyR = 37`: `R` on a US keyboard.
- `KeyS = 38`: `S` on a US keyboard.
- `KeyT = 39`: `T` on a US keyboard.
- `KeyU = 40`: `U` on a US keyboard.
- `KeyV = 41`: `V` on a US keyboard.
- `KeyW = 42`: `W` on a US keyboard.
- `KeyX = 43`: `X` on a US keyboard.
- `KeyY = 44`: `Y` on a US keyboard.
- `KeyZ = 45`: `Z` on a US keyboard.
- `Lang1 = 67`: `한/영` on a Korean keyboard, `かな` on an Apple Japanese keyboard.
- `Lang2 = 68`: `한자` on a Korean keyboard, `英数` on an Apple Japanese keyboard.
- `LaunchApp1 = 137`: Launches the first application.
- `LaunchApp2 = 138`: Launches the second application.
- `LaunchMail = 139`: Launches mail.
- `MediaPlayPause = 140`: Play or pause.
- `MediaSelect = 141`: Selects media.
- `MediaStop = 142`: Stop.
- `MediaTrackNext = 143`: Next track.
- `MediaTrackPrevious = 144`: Previous track.
- `MetaLeft = 59`: The left Windows, `Command` or Super key.
- `MetaRight = 60`: The right Windows, `Command` or Super key.
- `Minus = 46`: `-_` on a US keyboard.
- `NonConvert = 69`: `無変換` on a Japanese keyboard.
- `NumLock = 81`: `NumLock`; `Clear` on Apple keyboards.
- `Numpad0 = 82`: Keypad `0`.
- `Numpad1 = 83`: Keypad `1`.
- `Numpad2 = 84`: Keypad `2`.
- `Numpad3 = 85`: Keypad `3`.
- `Numpad4 = 86`: Keypad `4`.
- `Numpad5 = 87`: Keypad `5`.
- `Numpad6 = 88`: Keypad `6`.
- `Numpad7 = 89`: Keypad `7`.
- `Numpad8 = 90`: Keypad `8`.
- `Numpad9 = 91`: Keypad `9`.
- `NumpadAdd = 92`: Keypad `+`.
- `NumpadComma = 93`: Keypad `,` (Brazilian and Japanese keyboards).
- `NumpadDecimal = 94`: Keypad `.`.
- `NumpadDivide = 95`: Keypad `/`.
- `NumpadEnter = 96`: Keypad `Enter`.
- `NumpadEqual = 97`: Keypad `=`.
- `NumpadMultiply = 98`: Keypad `*`.
- `NumpadSubtract = 99`: Keypad `-`.
- `PageDown = 75`: `Page Down`.
- `PageUp = 76`: `Page Up`.
- `Pause = 128`: `Pause`.
- `Period = 47`: `.>` on a US keyboard.
- `Power = 145`: Power.
- `PrintScreen = 126`: `PrintScreen`.
- `Quote = 48`: `'"` on a US keyboard.
- `ScrollLock = 127`: `ScrollLock`.
- `Semicolon = 49`: `;:` on a US keyboard.
- `ShiftLeft = 61`: The left `Shift` key.
- `ShiftRight = 62`: The right `Shift` key.
- `Slash = 50`: `/?` on a US keyboard.
- `Sleep = 146`: Sleep.
- `Space = 63`: The space bar.
- `Tab = 64`: `Tab`.
- `Unidentified = 0`: A key the platform could not identify.
- `WakeUp = 150`: Wake up.


## KeyEvent

`readonly struct KeyEvent : IEquatable<KeyEvent>`

A key press or release delivered to a window.

**Constructors**

- `KeyEvent(KeyEventKind Kind, KeyCode Code, Key Key, KeyModifiers Modifiers, bool IsRepeat = false)`: Creates a key event.

**Properties**

- `Key Key { get; init; }`: What the key means with the current layout.
- `KeyCode Code { get; init; }`: The physical key.
- `KeyEventKind Kind { get; init; }`: Whether the key went down or up.
- `KeyModifiers Modifiers { get; init; }`: The modifiers held, including the key itself if it is a modifier going down.
- `bool IsRepeat { get; init; }`: Whether this is an automatic repeat of a key that is being held.

**Methods**

- `bool Equals(KeyEvent other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(KeyEvent left, KeyEvent right)`: Whether two events differ.
- `static bool operator ==(KeyEvent left, KeyEvent right)`: Whether two events are equal.


## KeyEventKind

`enum KeyEventKind : byte`

The kind of a key event.

**Fields**

- `Down = 0`: A key went down, or repeats while held (`KeyEvent.IsRepeat`).
- `Up = 1`: A key was released.


## MacEntitlementAttribute

`sealed class MacEntitlementAttribute : Attribute`

Says that the component needs the macOS entitlement `key`, a Boolean set to true, in the application's signature: `com.apple.security.device.camera`, `com.apple.security.device.audio-input` and `com.apple.security.personal-information.location` for what the hardened runtime, with which a packaged application is signed, refuses without them. Merged into the application's own entitlements (`FujuCodesignEntitlements`), where its value wins.

**Constructors**

- `MacEntitlementAttribute(string key)`: Says that the component needs the macOS entitlement `key`, a Boolean set to true, in the application's signature: `com.apple.security.device.camera`, `com.apple.security.device.audio-input` and `com.apple.security.personal-information.location` for what the hardened runtime, with which a packaged application is signed, refuses without them. Merged into the application's own entitlements (`FujuCodesignEntitlements`), where its value wins.

**Properties**

- `string Key { get; }`: The entitlement.


## MaterialRequest

`readonly struct MaterialRequest : IEquatable<MaterialRequest>`

What the core asks a popup's surface to show behind its content: a backdrop, behind a rounded rectangle, at an opacity. It describes the shape in the surface's own logical pixels, never as a platform mechanism.

**Constructors**

- `MaterialRequest(Backdrop Backdrop, Rect Bounds, CornerRadii Radii)`: Creates a request.

**Properties**

- `Backdrop Backdrop { get; init; }`: The backdrop; solid takes the material away.
- `Color Fallback { get; init; }`: The solid colour the content paints where there is no material: its own background. A platform whose system needs a moment to prepare a material shows it in the same shape until the material is there. Transparent when the content has no background.
- `CornerRadii Radii { get; init; }`: The corner radii of the rectangle, in logical pixels, by physical corner (the core has resolved start and end). A platform whose material can only cover rectangles (a compositor region) approximates the corners with rectangles a unit high, so that the material does not show outside the content's corners.
- `MaterialTint Tint { get; init; }`: The acrylic tint for a platform that composes acrylic itself: `WindowsBackdrop.AcrylicTint` if stated, else Fluent's for the theme in effect.
- `Rect Bounds { get; init; }`: The rectangle, in logical pixels from the top-left corner of the surface (for a popup, of its whole surface, margin included): the content's shape, not the surface.
- `bool IsDark { get; init; }`: Whether the content is in a dark theme: the material's appearance follows it, not the system's.
- `bool ShowsMaterial { get; }`: Whether the request shows a material (its backdrop is not solid).
- `float Opacity { get; init; }`: The material's opacity, from 0 to 1: the content's own while it fades. One by default.

**Methods**

- `bool Equals(MaterialRequest other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(MaterialRequest left, MaterialRequest right)`: Whether two requests differ.
- `static bool operator ==(MaterialRequest left, MaterialRequest right)`: Whether two requests are equal.


## MaterialSupport

`enum MaterialSupport : byte`

How much of a material a platform draws; what the core paints over it depends on it.

**Fields**

- `Blur = 1`: A blur of what is behind the surface only, without a tint (a compositor's blur behind a region). The core paints the tint over it: `MaterialTint.TintColor` at `MaterialTint.LuminosityOpacity`.
- `Full = 2`: The whole material, as the system's own surfaces show it: the core paints nothing behind the content.
- `None = 0`: Nothing: the core paints the solid colour (for a popup, its content's own background).


## NativeTextFieldState

`readonly struct NativeTextFieldState : IEquatable<NativeTextFieldState>`

Snapshot of styling and configuration properties for an `Platform.IPlatformNativeTextField`.

**Properties**

- `Color CaretColor { get; init; }`: The caret colour.
- `Color Foreground { get; init; }`: The resolved text foreground colour.
- `Color SelectionBackground { get; init; }`: The highlight colour behind selected text.
- `FontFeatures? Features { get; init; }`: The OpenType feature settings the text is shaped with, or `null` for the font's defaults. A field that cannot set them shows the font's defaults.
- `FontId Font { get; init; }`: The resolved font identifier.
- `TextAlignment Alignment { get; init; }`: The horizontal alignment of lines within the viewport.
- `TextInputPurpose Purpose { get; init; }`: The semantic input purpose (including password masking state).
- `bool IsEnabled { get; init; }`: Whether the field is effectively enabled for interaction.
- `bool IsMultiline { get; init; }`: Whether the field accepts multiple lines.
- `bool IsReadOnly { get; init; }`: Whether user edits are disallowed while selection and copy remain enabled.
- `bool IsRightToLeft { get; init; }`: Whether the layout direction is right-to-left.
- `bool ReportsPaste { get; init; }`: Whether the application takes pastes in the field: the platform then holds back the control's own paste and calls `INativeTextFieldClient.OnPaste` instead. Otherwise the control pastes by itself and reports the text.
- `bool WrapsLines { get; init; }`: Whether lines wrap at the viewport width.
- `float FontSize { get; init; }`: The font size in logical pixels.
- `float LetterSpacing { get; init; }`: The space added after each character, in logical pixels; zero for none. Where it is not zero the optional ligatures are off unless `NativeTextFieldState.Features` turns them on, as in drawn text.
- `float LineHeight { get; init; }`: The line height in logical pixels.
- `int LengthLimit { get; init; }`: Maximum number of UTF-16 code units permitted, or `0` for unlimited.

**Methods**

- `bool Equals(NativeTextFieldState other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(NativeTextFieldState left, NativeTextFieldState right)`: Whether two states differ.
- `static bool operator ==(NativeTextFieldState left, NativeTextFieldState right)`: Whether two states are equal.


## NativeWindow

`abstract class NativeWindow`

The window system's objects behind an open window (`AppWindow.Native`), for calling the system's own interfaces where Fuju has no call of its own. Each platform gives the subclass for its system: test for it with a pattern (`window.Native is WaylandNativeWindow wayland`). Its members read the current values: read them where they are used, on the UI thread, and keep none for later.

**Constructors**

- `protected NativeWindow()`: For the platform that implements its system's subclass.


## NotificationRequest

`sealed class NotificationRequest`

What a platform is asked to show (`IPlatformNotifications.ShowNotification`).

**Constructors**

- `NotificationRequest(string title)`: Describes a notification.

**Properties**

- `NotificationButton[] Buttons { get; init; }`: The buttons, in order; `INotificationEvents.OnButtonInvoked` reports one by its index.
- `object? Image { get; init; }`: The picture as `IPlatformNotifications.PrepareNotificationImage` made it; `null` for none.
- `string Title { get; }`: The title.
- `string? Body { get; init; }`: The text below the title; `null` for none, never empty.
- `string? ImageDescription { get; init; }`: What the picture shows, for assistive technologies; `null` where it was not said.


## OpenRequestQueue

`sealed class OpenRequestQueue`

Holds a platform's open requests (`Platform.IPlatformOpenRequests`) until the core observes them, and delivers them in order. UI thread only.

**Constructors**

- `OpenRequestQueue()`

**Properties**

- `bool IsObserved { get; }`: Whether the core observes the requests.

**Methods**

- `static StorageItem[] FromArguments(ReadOnlySpan<string> arguments)`: The items a command line names: each argument that is the path of an existing file or folder, absolute or relative to the current directory, in order; the other arguments are left to the application. This is how Windows ("Open with", a double-click) and a Linux desktop entry's `%F` hand an application its files.
- `void Deliver(StorageItem[] items)`: Delivers a request to the callback, or holds it until one is set. An empty request is dropped.
- `void Observe(Action<StorageItem[]>? requested)`: Sets the callback; what arrived before it is delivered to it now, in order. See `IPlatformOpenRequests.ObserveOpenRequests`.


## PinchEvent

`readonly struct PinchEvent : IEquatable<PinchEvent>`

A trackpad's pinch or rotation, as the system recognises it (macOS' magnify and rotate gestures, a pinch or rotation on an iPad's trackpad, Wayland's pointer gestures, Safari's gesture events). A touch screen's fingers are not reported this way: they arrive as pointer events, and the core recognises their pinch itself. A system that recognises the pinch and the rotation as two gestures reports them as one: it starts with the first and ends with the last.

**Constructors**

- `PinchEvent(PinchPhase Phase, Point Position, float Scale, float Rotation = 0f)`: Creates a pinch event.

**Properties**

- `PinchPhase Phase { get; init; }`: Where the pinch is.
- `Point Position { get; init; }`: The pointer, in logical pixels relative to the top-left of the window's content.
- `TimeSpan Time { get; init; }`: When the system says the event happened, on the clock of the timestamps `IWindowEvents.OnFrame` gives, or zero where the platform does not say (`PointerEvent.Time`).
- `float Rotation { get; init; }`: How far the fingers have turned since the pinch began, in radians, clockwise on the screen.
- `float Scale { get; init; }`: The magnification since the pinch began: 1 at the start, above 1 as the fingers spread.

**Methods**

- `bool Equals(PinchEvent other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PinchEvent left, PinchEvent right)`: Whether two events differ.
- `static bool operator ==(PinchEvent left, PinchEvent right)`: Whether two events are equal.


## PlatformEntryAttribute

`sealed class PlatformEntryAttribute : Attribute`

Declares, on a platform's assembly, the platform an application's `[Main]` entry point starts when the application is built for `PlatformEntryAttribute.Platform` and references the assembly.

**Constructors**

- `PlatformEntryAttribute(string platform, Type platformType, PlatformEntryKind kind)`: Declares the entry-point platform type for `platform`.

**Properties**

- `PlatformEntryKind Kind { get; }`: How the generated entry point starts the platform.
- `Type? PlatformType { get; }`: The platform type started by the generated entry point; `null` if the registration passed none, which FUJU0018 reports.
- `string? Platform { get; }`: The `FujuPlatform` value it serves: macos, windows, linux, android, ios or browser; `null` if the registration passed none, which FUJU0018 reports.


## PlatformEntryKind

`enum PlatformEntryKind : byte`

How a platform's host starts an application: the shape of the entry point `[Main]` generates for it.

**Fields**

- `Async = 1`: A `Main` that returns to its host's event loop: it calls the platform type's `public static Task<int> RunAsync(App app)` and returns its task.
- `Main = 0`: A process `Main` that creates the platform with its public parameterless constructor and calls `App.Run`, which returns when the event loop ends.


## PointerButton

`enum PointerButton : byte`

A pointer button.

**Fields**

- `Middle = 3`: The middle button.
- `None = 0`: No button; used for moves.
- `Primary = 1`: The primary button.
- `Secondary = 2`: The secondary button.


## PointerEvent

`readonly struct PointerEvent : IEquatable<PointerEvent>`

A pointer event delivered to a window.

**Constructors**

- `PointerEvent(PointerEventKind Kind, Point Position, PointerButton Button)`: Creates a pointer event.

**Properties**

- `KeyModifiers Modifiers { get; init; }`: The modifiers held.
- `Point Position { get; init; }`: Where, in logical pixels relative to the top-left of the window's content.
- `PointerButton Button { get; init; }`: The button involved, for presses and releases.
- `PointerEventKind Kind { get; init; }`: What happened.
- `PointerType PointerType { get; init; }`: The kind of device.
- `TimeSpan Time { get; init; }`: When the system says the event happened, on the clock of the timestamps `IWindowEvents.OnFrame` gives (`IPlatformWindow.FrameClockNow`), or zero where the platform does not say: the window then takes the moment it handles the event. A drag's and a fling's velocity is measured between these times, so a platform that gives the system's own keeps it steady when events are delivered late or in bursts.
- `int ClickCount { get; init; }`: For a press, its position in a series of presses in quick succession at about the same place, counted by the system's rules: 1 for a single click, 2 for the press of a double click, and so on. The release that ends a press carries the same count. Zero for other events.
- `uint PointerId { get; init; }`: Distinguishes pointers that are down at the same time: each touch has its own identifier for as long as it lasts. Zero for the mouse.

**Methods**

- `bool Equals(PointerEvent other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PointerEvent left, PointerEvent right)`: Whether two events differ.
- `static bool operator ==(PointerEvent left, PointerEvent right)`: Whether two events are equal.


## PointerEventKind

`enum PointerEventKind : byte`

The kind of a pointer event.

**Fields**

- `Cancel = 4`: The system took the pointer away (a touch turned into a system gesture, say): any press it began ends without a click.
- `Down = 1`: A button was pressed.
- `Leave = 3`: The pointer left the window.
- `Move = 0`: The pointer moved.
- `Up = 2`: A button was released.


## PointerType

`enum PointerType : byte`

The kind of device behind a pointer.

**Fields**

- `Mouse = 0`: A mouse or trackpad.
- `Pen = 2`: A pen or stylus.
- `Touch = 1`: A finger on a touch screen.


## PopupAdjustments

`[Flags] enum PopupAdjustments : byte`

What a platform may do to keep a popup on screen, in this order: flip, slide, then shrink.

**Fields**

- `All = 7`: All of them: what overlay controls want.
- `Flip = 1`: Open on the opposite side of the anchor when the requested side has less room and the popup does not fit there.
- `None = 0`: Nothing: the popup goes where it was asked to, even off screen.
- `Shrink = 4`: Make the popup smaller than asked when it is larger than the work area.
- `Slide = 2`: Move along the anchor's side (and, if it still does not fit, across it) until the popup is inside the work area.


## PopupAlignment

`enum PopupAlignment : byte`

How a popup lines up with its anchor along the anchor's side: for `PopupSide.Below` and `PopupSide.Above`, horizontally; for `PopupSide.Left` and `PopupSide.Right`, vertically. Physical, like `Platform.PopupSide`.

**Fields**

- `Center = 1`: The popup centred on the anchor.
- `Leading = 0`: The popup's left (or top) edge on the anchor's left (or top) edge.
- `Trailing = 2`: The popup's right (or bottom) edge on the anchor's right (or bottom) edge.


## PopupPlacement

`readonly struct PopupPlacement : IEquatable<PopupPlacement>`

Where a popup's content went: its bounds and the side of the anchor it ended up on.

**Constructors**

- `PopupPlacement(Rect Bounds, PopupSide Side)`: Creates a placement.

**Properties**

- `PopupSide Side { get; init; }`: The side it ended up on, after any flip.
- `Rect Bounds { get; init; }`: The content's bounds, without the margin. From `IPlatformPopup.Placement`, in logical pixels relative to the owner's content; from `PopupPositioner.Place`, in the units of its arguments.

**Methods**

- `bool Equals(PopupPlacement other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PopupPlacement left, PopupPlacement right)`: Whether two placements differ.
- `static bool operator ==(PopupPlacement left, PopupPlacement right)`: Whether two placements are equal.


## PopupPositioner

`static class PopupPositioner`

The placement rule every platform with screen coordinates applies (Windows, macOS, X11, the fake platform, an in-page popup on the web), so that a popup lands in the same place on each. Wayland gives the same request to the compositor's `xdg_positioner` instead, whose anchor, gravity and constraint adjustments express it.

**Methods**

- `static PopupPlacement Place(in PopupRequest request, Rect anchor, Rect workArea, float unitsPerLogicalPixel, float stepsPerUnit = 1f)`: Places a popup's content next to an anchor inside a work area. All rectangles are in one unit, the platform's screen units (device pixels on Windows, points on macOS); `unitsPerLogicalPixel` converts the request's logical sizes and distances into it, at the scale of the screen the popup goes on: the screen that contains the centre of the anchor, or else the one nearest to it.
- `static PopupSide Opposite(PopupSide side)`: The opposite side.


## PopupRequest

`readonly struct PopupRequest : IEquatable<PopupRequest>`

What the core asks for when it opens or moves a popup: a rectangle of the owner to anchor to, a side, an alignment, a size, and what the platform may change to keep the popup on screen. It describes the popup by its relation to the owner, never by screen coordinates, so that a platform without global coordinates (Wayland's `xdg_positioner`) or without separate windows (the web) can honour it.

**Constructors**

- `PopupRequest(Rect Anchor, Size Size, PopupSide Side = PopupSide.Below, PopupAlignment Alignment = PopupAlignment.Leading)`: Creates a request.

**Properties**

- `Point Offset { get; init; }`: A shift of the content from where `PopupRequest.Side`, `PopupRequest.Alignment` and `PopupRequest.Gap` put it, in logical pixels, x to the right and y down (physical), applied before the platform's adjustments look at the work area; zero by default. A drop-down that opens over its anchor with its selected item on the anchor shifts itself up by that item's offset; a submenu that overlaps its parent menu shifts itself back by the parent's padding. Wayland's `xdg_positioner.set_offset` is the same thing.
- `PopupAdjustments Adjustments { get; init; }`: What the platform may do to keep the popup on screen. `PopupAdjustments.All` by default.
- `PopupAlignment Alignment { get; init; }`: How to line up with the anchor along that side.
- `PopupSide Side { get; init; }`: The side of the anchor to open on.
- `Rect Anchor { get; init; }`: The rectangle to open next to, in logical pixels relative to the owner's content; it may extend past the owner.
- `Size Size { get; init; }`: The size of the popup's content, in logical pixels.
- `bool LightDismiss { get; init; }`: Whether the popup is light-dismissed (`PopupOptions.LightDismiss`): a menu, a flyout or a drop-down, which goes away on a press anywhere outside it, as opposed to a tooltip or a teaching tip, which stays until the core closes it. `false` by default.
- `bool Opaque { get; init; }`: Whether the surface is opaque. The default, `false`, gives a surface with alpha that the core clears to transparent, so that the content can have rounded corners and a shadow in `PopupRequest.Margin`, and what is behind shows through elsewhere.
- `float Gap { get; init; }`: The distance between the anchor and the content, in logical pixels.
- `float Margin { get; init; }`: Room around the content on every side, in logical pixels, which is part of the popup's surface but not of its content: where the core draws the content's shadow. Placement and adjustments apply to the content; the surface is the content grown by this margin, and `IPlatformWindow.Size` is the surface's size. The platform delivers pointer input in the margin to the popup as anywhere else; the core passes it on to the owner, so that what lies under a shadow can still be hovered and pressed.

**Methods**

- `bool Equals(PopupRequest other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(PopupRequest left, PopupRequest right)`: Whether two requests differ.
- `static bool operator ==(PopupRequest left, PopupRequest right)`: Whether two requests are equal.


## PopupSide

`enum PopupSide : byte`

The side of its anchor a popup opens on. Physical: the core has already resolved start and end.

**Fields**

- `Above = 1`: Above the anchor.
- `Below = 0`: Below the anchor.
- `Left = 2`: To the left of the anchor.
- `Right = 3`: To the right of the anchor.


## ScrollEvent

`readonly struct ScrollEvent : IEquatable<ScrollEvent>`

A wheel or trackpad scroll delivered to a window.

**Constructors**

- `ScrollEvent(Point Position, float DeltaX, float DeltaY)`: Creates a scroll event.

**Properties**

- `KeyModifiers Modifiers { get; init; }`: The modifiers held.
- `Point Position { get; init; }`: The pointer position, in logical pixels relative to the top-left of the window's content.
- `ScrollPhase Phase { get; init; }`: Where this event falls in a gesture; `ScrollPhase.None` outside gestures.
- `TimeSpan Time { get; init; }`: When the system says the event happened, on the clock of the timestamps `IWindowEvents.OnFrame` gives, or zero where the platform does not say (`PointerEvent.Time`).
- `bool IsMomentum { get; init; }`: Whether the system generated this event as momentum after the fingers left the surface.
- `bool IsPrecise { get; init; }`: Whether the delta is continuous (trackpad) rather than converted from wheel notches.
- `float DeltaX { get; init; }`: How far to scroll horizontally, in logical pixels; positive scrolls right.
- `float DeltaY { get; init; }`: How far to scroll vertically, in logical pixels; positive scrolls down.

**Methods**

- `bool Equals(ScrollEvent other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ScrollEvent left, ScrollEvent right)`: Whether two events differ.
- `static bool operator ==(ScrollEvent left, ScrollEvent right)`: Whether two events are equal.


## ScrollPhase

`enum ScrollPhase : byte`

Where a scroll event falls in a gesture, for devices that report gestures.

**Fields**

- `Began = 2`: The gesture (or its momentum) started.
- `Cancelled = 5`: The gesture was cancelled, or fingers that touched without moving were lifted.
- `Changed = 3`: The gesture (or its momentum) continues.
- `Ended = 4`: The gesture (or its momentum) ended.
- `MayBegin = 1`: Fingers touched the surface; a gesture may follow. Scrollers stop any animation in progress.
- `None = 0`: Not part of a gesture: a mouse wheel notch, or a device or platform that reports no phases.


## ScrollProfile

`readonly struct ScrollProfile : IEquatable<ScrollProfile>`

Parameters that shape the smooth glide of discrete mouse-wheel notches on a platform: base and minimum durations (shorter on fast repeated flicks via inverse-delta scaling), launch slope of the monotonic cubic Hermite easing (0 to 3, where 3 is cubic ease-out), and the minimum slope kept when continuing in the same direction.

**Constructors**

- `ScrollProfile(float BaseDurationMs, float MinDurationMs, float FastDistance, float LaunchSlope, float MinContinuationSlope)`: Creates a wheel scroll profile.

**Properties**

- `float BaseDurationMs { get; init; }`: Duration in milliseconds for a single notch (up to 100 logical pixels).
- `float FastDistance { get; init; }`: Remaining distance in logical pixels at which the duration reaches `ScrollProfile.MinDurationMs`.
- `float LaunchSlope { get; init; }`: Normalized initial slope (0 to 3; 3 is cubic ease-out) when launching from rest.
- `float MinContinuationSlope { get; init; }`: Minimum normalized slope (0 to 3) kept when retargeting an active glide in the same direction.
- `float MinDurationMs { get; init; }`: Minimum duration in milliseconds under rapid repeated wheel notches.
- `static ScrollProfile Default { get; }`: The default wheel profile when a platform specifies none (`ScrollProfile.Windows`).
- `static ScrollProfile Linux { get; }`: Linux mouse-wheel feel (cubic ease-out, 180 ms scaling down to 125 ms under rapid flicks).
- `static ScrollProfile MacOS { get; }`: macOS discrete mouse-wheel feel (crisp 120 ms scaling down to 85 ms).
- `static ScrollProfile Windows { get; }`: Windows mouse-wheel feel (impulse ease-out, 220 ms scaling down to 150 ms under rapid flicks).

**Methods**

- `bool Equals(ScrollProfile other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(ScrollProfile left, ScrollProfile right)`: Whether two profiles differ.
- `static bool operator ==(ScrollProfile left, ScrollProfile right)`: Whether two profiles are equal.


## SystemAppearance

`readonly struct SystemAppearance : IEquatable<SystemAppearance>`

The user's appearance settings as the system reports them: light or dark, high contrast and its colours, the accent colour and its palette, whether to reduce motion and transparency, how scroll bars show, and the hover, menu and caret blink times. Read through `IPlatform.Appearance`; the default theme follows it.

**Constructors**

- `SystemAppearance(bool IsDark, bool IsHighContrast = false, bool ReducesMotion = false, Color? AccentColor = null, HighContrastColors? HighContrastColors = null)`: Creates a description of the system's appearance.

**Properties**

- `AccentPalette? AccentPalette { get; init; }`: The whole accent palette, where the system publishes one (Windows: `AccentPalette`, the shades `UISettings.GetColorValue` returns as `AccentLight1` to `AccentDark3`); `null` where it gives only `SystemAppearance.AccentColor`, from which the theme then derives the shades (`AccentPalette.Derive`). Its `AccentPalette.Accent` is `SystemAppearance.AccentColor`.
- `Color? AccentColor { get; init; }`: The accent colour, or `null` if the system has none.
- `HighContrastColors? HighContrastColors { get; init; }`: The high-contrast colours, or `null` if the system does not report them.
- `ScrollBarMode ScrollBars { get; init; }`: How the system shows scroll bars: whether they hide, and whether a bar that stays takes space from the content (see `Fuju.ScrollBarMode` for what each platform reports). `ScrollBarMode.AutoHide` by default.
- `bool IsDark { get; init; }`: Whether the system uses a dark appearance.
- `bool IsHighContrast { get; init; }`: Whether a high-contrast (or increased-contrast) mode is on.
- `bool ReducesMotion { get; init; }`: Whether the user asked for less motion. Animations then jump to their end.
- `bool ReducesTransparency { get; init; }`: Whether the user asked for less transparency: Windows' transparency effects off (`EnableTransparency`) or the battery saver on, macOS's "Reduce transparency" (`accessibilityDisplayShouldReduceTransparency`). System materials then show their solid colour; a platform says so through `IPlatformWindow.GetMaterialSupport` as well, so the core needs nothing more, but an application's own translucent surfaces may follow it. `false` where the system reports nothing (Linux).
- `bool ShowsTypedPasswordCharacters { get; init; }`: Whether the system shows each character typed into a password field for a moment before masking it, which a password box with `PasswordMasking.System` follows. Android: the user's "Show passwords" setting (`Settings.System.TEXT_SHOW_PASSWORD`). iOS: always, as its secure text fields do. Windows, macOS, Linux and the web have no such behaviour and report `false`.
- `float MinimumFlingVelocity { get; init; }`: The least speed, in logical pixels per second, at which a finger, a pen or a trackpad gesture that lifts leaves the content gliding on. Zero when the platform does not report it, and then 50 applies, Android's default. Android: `ViewConfiguration.getScaledMinimumFlingVelocity`. No other system tells applications one.
- `float TextScale { get; init; }`: How much larger than designed the user wants text, as a factor (1.25: a quarter larger); 0, the default, and 1 both mean as designed. Every font size and absolute line height the core lays text out with is multiplied by it, and nothing else is: padding, icons and control heights stay as they are, so controls that size to their text grow with it. A change lays the window's text out again.
- `float TouchSlop { get; init; }`: How far, in logical pixels, a finger or a pen moves before it pans, drags or pinches instead of tapping. Zero when the platform does not report it, and then 8 applies, Android's default. Android: the touch slop (`ViewConfiguration.getScaledTouchSlop`), which the device's maker sets. Linux: the desktop's drag threshold (KDE's `StartDragDist`, GNOME's `drag-threshold`), after which GTK's scrolled windows and Qt Quick's flickables pan too. Windows, iOS and the web tell applications none.
- `int HoverTimeMilliseconds { get; init; }`: The time, in milliseconds, the pointer must rest before it counts as hovering (Windows' `SPI_GETMOUSEHOVERTIME`); tooltips open after twice this. Zero when the platform does not report it: macOS and Linux have no such setting (none documented in AppKit; GTK's gtk-tooltip-timeout is ignored since 3.10), so there the WinUI default of 400 ms applies.
- `int LongPressMilliseconds { get; init; }`: How long, in milliseconds, a finger or a pen must stay down, still, to be a long press (a press and hold): the context menu, a tooltip, the lifting of an item to drag. Zero when the platform does not report it, and then 500 ms applies, UIKit's (`UILongPressGestureRecognizer.minimumPressDuration`, "The default duration is 0.5 seconds"). Android: the user's touch and hold delay (`ViewConfiguration.getLongPressTimeout`).
- `int? CaretBlinkMilliseconds { get; init; }`: How long, in milliseconds, the text caret stays on and then off while it blinks; 0 if the user turned blinking off; `null` when the platform does not report it, and then WinUI's default of 500 ms applies. Windows: `GetCaretBlinkTime` unless `SM_CARETBLINKINGENABLED` is off, as WinUI's `CTextBoxHelpers::GetCaretBlinkingPeriod` reads it (0 becomes 500 ms, at most 10 s). Linux (GNOME, through the settings portal): half of `org.gnome.desktop.interface``cursor-blink-time`, which is the whole cycle, or 0 when `cursor-blink` is off. No documented macOS setting was found.
- `int? MenuShowDelayMilliseconds { get; init; }`: The delay, in milliseconds, before a submenu opens under the pointer and before an open one closes when the pointer rests on another item (Windows' `MenuShowDelay`, `SPI_GETMENUSHOWDELAY`; zero opens at once), or `null` when the platform does not report it: macOS and Linux have no such setting (GTK's `gtk-menu-popup-delay` is deprecated and ignored), so there WinUI's default of 400 ms applies.
- `string? InterfaceFontFamily { get; init; }`: The family of the interface font the user chose on the desktop (GNOME's `font-name`, KDE's general font), or `null` where the system reports none or its interface font is fixed (Windows, macOS). The platform's text system already resolves a description without a family to it; the core lays text out again when it changes, so that text follows the new font.

**Methods**

- `bool Equals(SystemAppearance other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(SystemAppearance left, SystemAppearance right)`: Whether two descriptions differ.
- `static bool operator ==(SystemAppearance left, SystemAppearance right)`: Whether two descriptions are equal.


## TextCommand

`enum TextCommand : byte`

A text editing command: what an editing key does in a text box. The core's key tables (Windows', which Linux shares, and macOS's) map key presses to these; on macOS the system decides instead, through its key bindings (the user's `DefaultKeyBinding.dict` included), and the platform reports the commands it sends (`doCommandBySelector:`) through `IWindowEvents.OnTextCommand`.

**Fields**

- `CapitalizeWord = 48`: Capitalises each word of the selection, or the word at the caret.
- `CenterCaret = 55`: Scrolls the view so that the caret is in its middle.
- `Copy = 24`: Copies the selection to the clipboard.
- `Cut = 25`: Cuts the selection to the clipboard.
- `DeleteBackward = 17`: Deletes the selection, or the character before the caret.
- `DeleteForward = 18`: Deletes the selection, or the character after the caret.
- `DeleteSelection = 36`: Deletes the selection and nothing else.
- `DeleteToLineEnd = 34`: Deletes the selection, or on to the end of the visual line.
- `DeleteToLineStart = 21`: Deletes the selection, or back to the start of the visual line.
- `DeleteToMark = 40`: Deletes from the caret to the mark.
- `DeleteToParagraphEnd = 22`: To the paragraph's end, or the line break if the caret is there (macOS `Control`+`K`).
- `DeleteToParagraphStart = 35`: Deletes the selection, or back to the start of the paragraph.
- `DeleteWordBackward = 19`: Deletes the selection, or back to the start of the word.
- `DeleteWordForward = 20`: Deletes the selection, or on to the next word.
- `InsertLineBreak = 29`: Inserts a line break where line breaks are accepted.
- `LowercaseWord = 47`: Makes the selection, or the word at the caret, lower case.
- `MoveBackward = 30`: One character backward (logical).
- `MoveDocumentEnd = 16`: To the end of the text.
- `MoveDocumentStart = 15`: To the start of the text.
- `MoveDown = 12`: One line down.
- `MoveForward = 31`: One character forward (logical).
- `MoveLeft = 1`: One character to the left (visual).
- `MoveLineEnd = 8`: To the end of the visual line.
- `MoveLineStart = 7`: To the start of the visual line.
- `MovePageDown = 14`: One page down, the caret moving with the view.
- `MovePageUp = 13`: One page up, the caret moving with the view.
- `MoveParagraphEnd = 10`: To the end of the paragraph, or of the next one if already there.
- `MoveParagraphStart = 9`: To the start of the paragraph, or of the previous one if already there.
- `MoveRight = 2`: One character to the right (visual).
- `MoveUp = 11`: One line up.
- `MoveWordBackward = 32`: To the start of the previous word (logical).
- `MoveWordEndRight = 5`: macOS: to the end of the next word (visual).
- `MoveWordForward = 33`: To the end of the next word (logical).
- `MoveWordLeft = 3`: To the start of the previous word, in the direction of the arrow (visual).
- `MoveWordRight = 4`: Windows: to the start of the next word, past white space (visual).
- `MoveWordStartLeft = 6`: macOS: to the start of the previous word; the same as `TextCommand.MoveWordLeft`, kept apart for the tables.
- `None = 0`: Nothing.
- `Paste = 26`: Pastes the clipboard's text.
- `Redo = 28`: Redoes the last undone edit.
- `ScrollLineDown = 52`: Scrolls the view a line down without moving the caret.
- `ScrollLineUp = 51`: Scrolls the view a line up without moving the caret.
- `ScrollPageDown = 50`: Scrolls the view a page down without moving the caret.
- `ScrollPageUp = 49`: Scrolls the view a page up without moving the caret.
- `ScrollToEnd = 54`: Scrolls the view to the end of the text without moving the caret.
- `ScrollToStart = 53`: Scrolls the view to the start of the text without moving the caret.
- `SelectAll = 23`: Selects all the text.
- `SelectLine = 44`: Selects the visual line around the caret.
- `SelectParagraph = 45`: Selects the paragraph around the caret.
- `SelectToMark = 41`: Selects from the caret to the mark.
- `SelectWord = 43`: Selects the word around the caret.
- `SetMark = 39`: Remembers the caret position as the mark.
- `SwapWithMark = 42`: Swaps the caret and the mark.
- `Transpose = 37`: Swaps the characters around the caret (the two before it at the end of a line).
- `Undo = 27`: Undoes the last edit.
- `UppercaseWord = 46`: Makes the selection, or the word at the caret, upper case.
- `Yank = 38`: Inserts the text the last deletion to a line or paragraph edge removed (the kill buffer).


## TextInputContent

`readonly struct TextInputContent : IEquatable<TextInputContent>`

The text of the element that takes text, as an input method sees it: its length, the selection, the composition and a version that changes with every edit. The characters themselves are read when the input method asks, through `IWindowEvents.ReadText`; changes the input method makes come back through `IWindowEvents.OnTextReplace` and `IWindowEvents.OnTextSelect`.

**Constructors**

- `TextInputContent(int length, int anchor, int caret, int compositionStart, int compositionLength, int version)`: Creates the content of an element that shows its text to input methods.

**Properties**

- `bool IsAvailable { get; }`: Whether the element shows its text to input methods.
- `int Anchor { get; }`: The selection's fixed end.
- `int Caret { get; }`: The selection's moving end, where the caret is.
- `int CompositionEnd { get; }`: Where the composition ends, or -1 while there is none.
- `int CompositionLength { get; }`: The composition's length; zero while there is none.
- `int CompositionStart { get; }`: Where the composition starts, or -1 while there is none.
- `int Length { get; }`: The length of the text, in UTF-16 code units.
- `int SelectionEnd { get; }`: The end of the selection: the greater of `TextInputContent.Anchor` and `TextInputContent.Caret`.
- `int SelectionStart { get; }`: The start of the selection: the lesser of `TextInputContent.Anchor` and `TextInputContent.Caret`.
- `int Version { get; }`: A number that changes whenever the text changes, whoever changed it, so that a platform can tell an edit that leaves the length and the selection as they were (a word replaced by one as long) from no edit.

**Methods**

- `bool Equals(TextInputContent other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextInputContent left, TextInputContent right)`: Whether two contents differ.
- `static bool operator ==(TextInputContent left, TextInputContent right)`: Whether two contents are equal.


## TextInputPurpose

`enum TextInputPurpose : byte`

What kind of text the focused element takes, for on-screen keyboards and input methods to adapt to.

**Fields**

- `Email = 5`: An e-mail address.
- `MultilineText = 1`: Free text over several lines; `Enter` inserts a line break.
- `Number = 3`: A number.
- `Password = 2`: A password: input methods, prediction and autocorrection are off.
- `Phone = 4`: A telephone number.
- `Search = 7`: A search query.
- `Text = 0`: Free text.
- `Url = 6`: A URL.


## TextInputState

`readonly struct TextInputState : IEquatable<TextInputState>`

What the core tells a window about text input: whether the focused element takes text and, if so, where its caret is, so that the platform can enable its input method, show an on-screen keyboard and place an input method's candidate window next to the caret, and what of its text the input method may see (`TextInputState.Content`).

**Constructors**

- `TextInputState(bool IsActive, Rect CaretBounds, TextInputPurpose Purpose)`: Creates a text input state.

**Properties**

- `Rect CaretBounds { get; init; }`: The caret, or the first line of the selection, in logical pixels relative to the top-left of the window's content. Candidate windows are placed next to it.
- `TextInputContent Content { get; init; }`: The element's text as the input method sees it: its length, selection, composition and version. Not available (the default) for an element that keeps its text to itself, a password box among them.
- `TextInputPurpose Purpose { get; init; }`: What kind of text the element takes.
- `bool IsActive { get; init; }`: Whether the focused element takes text. While it does not, the platform keeps its input method out of the way: key presses are reported through `IWindowEvents.OnKey` only, and no text or composition is reported.
- `static TextInputState Inactive { get; }`: The state while nothing takes text.

**Methods**

- `bool Equals(TextInputState other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(TextInputState left, TextInputState right)`: Whether two states differ.
- `static bool operator ==(TextInputState left, TextInputState right)`: Whether two states are equal.


## TouchOverscroll

`enum TouchOverscroll : byte`

What a scrolling container shows when a finger drags or flings its content past an edge.

**Fields**

- `Bounce = 1`: The content follows the finger past the edge, ever more slowly, and springs back when the finger lifts; a fling that reaches the edge carries on past it and springs back. As on iOS.
- `None = 0`: Nothing: the content stops at the edge. The default, and the desktop systems'.
- `Stretch = 2`: The content stretches along the drag from the edge it is pulled past, more slowly the further the finger goes, and springs back when the finger lifts; a fling that reaches the edge stretches it and springs back. As on Android 12 and later.


## WaylandNativeWindow

`abstract class WaylandNativeWindow : NativeWindow`

A Wayland window: an `xdg_toplevel` on a `wl_surface`.

**Constructors**

- `protected WaylandNativeWindow()`

**Properties**

- `abstract nint Display { get; }`: The `wl_display`.
- `abstract nint Seat { get; }`: The `wl_seat` Fuju takes input from, or 0 while the compositor offers none.
- `abstract nint Surface { get; }`: The window's `wl_surface`, which lasts as long as the window; 0 once it has closed.
- `abstract nint Toplevel { get; }`: The `xdg_toplevel`, or 0 while the window is hidden: hiding destroys it and showing creates another, so read it again when `AppWindow.IsVisible` becomes true.
- `abstract uint PressSerial { get; }`: The serial of the last pointer button press or touch down on this window, kept until the next one (also after `AppWindow.GivePressToSystem`); 0 when there has been none. Requests that name the user's action (`xdg_toplevel.move`, `resize`, `show_window_menu`) take it while the press is held: a compositor ignores one whose press has ended.


## Win32NativeWindow

`abstract class Win32NativeWindow : NativeWindow`

A Win32 window.

**Constructors**

- `protected Win32NativeWindow()`

**Properties**

- `abstract nint Hwnd { get; }`: The window's `HWND`; 0 once it has closed.


## WindowFeature

`abstract class WindowFeature`

A window feature that `Platform.WindowOptions` asks a platform for; see `WindowOptions.ApplyFeatures`.

**Constructors**

None that is public or protected.


## WindowOptions

`readonly struct WindowOptions : IEquatable<WindowOptions>`

What an application asks for when it opens a window.

**Constructors**

- `WindowOptions(string Title, Size Size)`: Creates window options.

**Properties**

- `Backdrop Backdrop { get; init; }`: What shows behind the content where it does not paint.
- `Point WindowButtonsOffset { get; init; }`: With a custom title bar (`WindowOptions.TitleBar`), how far the system's own window buttons move from where the system puts them, in logical pixels: `Point.X` inward from the edge they sit at, `Point.Y` downward. Zero (the default) leaves them where they are. Only macOS keeps its own buttons in a custom title bar; elsewhere the setting does nothing.
- `Point? Position { get; init; }`: Where the window's content opens: its top-left corner in logical pixels from the top-left corner of the primary screen's work area, at that screen's scale. `null` (the default) centres the window on the screen the system chooses. A position off every screen is moved onto the nearest one.
- `Size MaxSize { get; init; }`: The largest content size the user may resize the window to, in logical pixels; zero in a direction for no limit.
- `Size MinSize { get; init; }`: The smallest content size the user may resize the window to, in logical pixels; zero in a direction for no limit.
- `Size Size { get; init; }`: The initial content size, in logical pixels.
- `TitleBarStyle TitleBar { get; init; }`: Who draws the title bar.
- `WindowState State { get; init; }`: How the window opens: normally, maximised, minimised or full screen.
- `bool AlwaysOnTop { get; init; }`: Whether the window stays above windows that are not.
- `bool Hidden { get; init; }`: Opens the window hidden: it is created, its content is built and it is open, but the system does not show it until the core asks (`IPlatformWindow.SetVisible` or `IPlatformWindow.Activate`). The state and remembered placement it opens with apply when it is first shown. `false` (the default) shows it at once.
- `bool ShowInactive { get; init; }`: Opens the window without making it the active window: it appears, but the keyboard focus stays where it is. The default, `false`, is what an application's windows want: a window the user has just opened is the one they type into.
- `string Title { get; init; }`: The window title; empty in the default value.
- `string? PlacementKey { get; init; }`: A name under which the platform remembers the window's position, size and state across runs, or `null` to remember nothing. A remembered placement wins over `WindowOptions.Size`, `WindowOptions.Position` and `WindowOptions.State`, except that a window remembered minimised opens normally. Each platform says where it keeps it.

**Methods**

- `bool Equals(WindowOptions other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `void ApplyFeatures(IWindowFeatureTarget target)`: Applies the window features these options ask for (size limits, position, state, always on top, remembered placement, custom title bar, backdrop, window buttons offset, opening hidden) to a window being created, through `target`: each feature that was set calls its member once, in the order custom title bar, backdrop, size limits, position, always on top, placement, state, window buttons offset, hidden. A platform calls it once, after creating its native window and before showing it.

**Operators**

- `static bool operator !=(WindowOptions left, WindowOptions right)`: Whether two sets of options differ.
- `static bool operator ==(WindowOptions left, WindowOptions right)`: Whether two sets of options are equal.


## X11NativeWindow

`abstract class X11NativeWindow : NativeWindow`

A window of an X server.

**Constructors**

- `protected X11NativeWindow()`

**Properties**

- `abstract nint Connection { get; }`: The connection (`xcb_connection_t*`). XCB owns its event queue, which Fuju reads: make requests and wait for their replies; events, including those of windows of the application's own, go to Fuju and are dropped.
- `abstract nint Display { get; }`: The Xlib `Display*` that opened `X11NativeWindow.Connection`, for libraries that take one. Do not read events through it.
- `abstract uint Root { get; }`: The root window of the window's screen.
- `abstract uint Window { get; }`: The window's XID; 0 once it has closed.


## iOSEntitlementAttribute

`sealed class iOSEntitlementAttribute : Attribute`

Says that the component needs the iOS entitlement `key`, a Boolean set to true, in the application's signature (`com.apple.developer.healthkit`), which its provisioning profile must also allow. Added to the iOS build's `CustomEntitlements`, unless the application sets the entitlement itself.

**Constructors**

- `iOSEntitlementAttribute(string key)`: Says that the component needs the iOS entitlement `key`, a Boolean set to true, in the application's signature (`com.apple.developer.healthkit`), which its provisioning profile must also allow. Added to the iOS build's `CustomEntitlements`, unless the application sets the entitlement itself.

**Properties**

- `string Key { get; }`: The entitlement.
