# Desktop integration

This page covers what an application does with the rest of the desktop: the system's file pickers, opening the files
the system hands the application, drag and drop
into and out of the application, the clipboard, opening links in the system's programs, settings, the system menu bar,
tray icons and system notifications. The first three are
asynchronous, so read [Asynchronous work](async.md) first; [Windows, popups and materials](windows.md) explains the windows and popups
mentioned here.

## File pickers

`FilePicker` shows the system's own pickers: `PickFile`, `PickFiles`, `PickFolder` and `Save`. Each returns a task;
`await` it in an asynchronous handler. There is no synchronous form.

What a picker returns is a `FileItem` or a `FolderItem`, and the application reads and writes through it, not through
a path: `OpenReadAsync` and `OpenWriteAsync` give streams, and `ReadAllTextAsync`, `ReadAllBytesAsync`,
`WriteAllTextAsync` and `WriteAllBytesAsync` do the whole file at once. This works on every system, including those
that give no path (Android, the web). `Name` is what the user sees; `LocalPath` is the path where the system gives one
(always on macOS, Windows and Linux), for code that must hand a path to something else.

On iOS the picker is the document picker, and its files are the originals behind security-scoped URLs. On Android the
pickers are the Storage Access Framework's (`ACTION_OPEN_DOCUMENT`, `ACTION_CREATE_DOCUMENT`,
`ACTION_OPEN_DOCUMENT_TREE`), and their files are documents behind `content://` URIs. Neither shows a title. `Remember`
keeps a bookmark on iOS and the persisted URI permission the picker granted on Android; a file given without a
persistable grant (most drops on Android) gives `null`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/FilePickers.cs#open -->
```csharp
public sealed partial class Opener : Component
{
    [State] public partial string Opened { get; set; } = "Nothing open";
    [State] public partial string Content { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("opened"),
            Text(() => Content).TestId("content"),
            Button("Open…", async () =>
            {
                FileItem? file = await FilePicker.PickFile(new() { Types = [new("Text", "txt", "md")] });
                if (file is null)
                    return;
                Opened = file.Name;
                Content = await file.ReadAllTextAsync();
            })
        ).Gap(8);
}
```
<!-- endsnippet -->

When the user cancels, the result is `null` (or an empty array for `PickFiles`).

`Save` takes the content with the call, as text or as a callback that writes into a stream, because the systems
differ in their order: macOS, Windows, Linux and Android ask where and then write; iOS writes the file and then asks
where to export it. When the chosen file exists, the system asks before it is replaced. `Save` returns the saved file,
which the application can write again without a picker when `CanWrite` is true:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/FilePickers.cs#save -->
```csharp
public sealed partial class Editor : Component
{
    [State] public partial string Body { get; set; } = "";
    public FileItem? Document { get; private set; }

    protected override Node Build() =>
        Column(
            TextArea(() => Body, v => Body = v),
            Button("Save", async () =>
            {
                if (Document is { CanWrite: true } document)
                    await document.WriteAllTextAsync(Body); // Saved before: write it again, without a picker.
                else
                    Document = await FilePicker.Save(new() { SuggestedName = "notes.txt", Types = [FileType.Text] }, Body);
            })
        );
}
```
<!-- endsnippet -->

A folder from `PickFolder` lists what it holds (`GetItemsAsync`) and creates files in it (`CreateFileAsync`):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/FilePickers.cs#folder -->
```csharp
Button("Export to folder…", async () =>
{
    FolderItem? folder = await FilePicker.PickFolder(new() { Title = "Export to" });
    if (folder is null)
        return;
    FileItem report = await folder.CreateFileAsync("report.csv");
    await report.WriteAllTextAsync("month,total\n");
    Exported = folder.Name;
});
```
<!-- endsnippet -->

The options are `FilePickerOptions`, `FolderPickerOptions` and `SaveFileOptions`: `Title`, `Types` (the kinds of file
offered, the first one selected), `StartIn` (a folder or file from an earlier pick to start in; the system's choice
by default), `SuggestedName` for `Save`, and `Owner`. A `FileType` is a name and extensions
(`new FileType("Text", "txt", "md")`), with media types (`MediaTypes = ["image/*"]`) where a whole family is meant;
`FileType.Images`, `Audio`, `Video`, `Text`, `Pdf` and `AnyFile` are predefined.

| | Windows | macOS | Linux | Web |
|---|---|---|---|---|
| Picker | The common item dialogs (`IFileOpenDialog`, `IFileSaveDialog`), which disable the owner window. | `NSOpenPanel` and `NSSavePanel`, shown as sheets on the owner window. | The desktop portal's file chooser (`org.freedesktop.portal.FileChooser`), asked to be modal over the owner window; the dialog is drawn by the portal's back end, which the desktop provides. | The File System Access API's pickers (`showOpenFilePicker`, `showSaveFilePicker`, `showDirectoryPicker`) where the browser has them (Chrome, Edge); elsewhere a hidden `<input type="file">` to open, and saving offers the content as a download. No title is shown. |
| File types | A list the user picks one from; the first is selected. Matched by extension; a type with only media types shows every file. | No list: the open panel shows every file any type allows; the save panel uses the first type's first extension. | A list the user picks one from; the first is selected. Extensions match in either case; media types are passed to the portal. | The files any type allows, extensions and media types alike; the File System Access API's pickers keep their "All files" choice only when a type allows every file. |
| Without the picker | Always has it. | Always has it. | Without a session bus or the portal's file chooser (`FilePicker.IsSupported` is false), the calls show nothing and return as cancelled. | Open and save always work. Without `showDirectoryPicker` (Firefox, Safari) `FilePicker.CanPickFolder` is false and `PickFolder` shows nothing and returns as cancelled. |

On iOS the document picker is always there; its file types become content types, and the folder picker shows folders
only. On Android the file types become media types (an extension's from Android's own table; a type that allows every
file, or an extension Android has no type for, shows every file), and on a device without the system's document
picker `FilePicker.IsSupported` (or `CanPickFolder`) is false and the call returns as cancelled.

While a picker is up, the application's frames, posted work and timers keep running.

On the web a browser shows a picker only while the page handles a click or a key press, so ask for it from an input
handler, before any `await`; a picker asked for at another time shows nothing and returns as cancelled, with a warning
in the browser's console. Files from the File System Access API can be read and written again (`CanWrite` is true):
one that was opened, not saved, asks the user for write access on its first write, which also needs a click or a key
press. Files from the `<input>` are read only (`CanWrite` is false). Where saving is a download, `Save` returns a read
only file holding what was written, and never `null`: the browser does not tell the page whether the user kept the
download. Reading loads the whole file into memory; write with the asynchronous `Stream` methods, which complete when
the browser has written (`WriteAllTextAsync` and `WriteAllBytesAsync` do), since the page cannot wait for the browser.
The browser's pickers cannot be closed from the page: a cancelled token completes the task at once, and what the user
chooses afterwards is ignored.

### Keeping files across runs

`Remember()` gives a token, a string the application stores as it stores any text (a setting, a list of recent
files), and `StorageItem.RestoreAsync(token)` gives the item back in a later run, or `null` when it has gone or access
to it has been lost:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/FilePickers.cs#recent -->
```csharp
public sealed partial class RecentDocument : Component
{
    private static readonly Setting<string> Last = AppSettings.String("lastDocument");

    [State] public partial string Opened { get; set; } = "Nothing open";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("recent"),
            Button("Open…", async () =>
            {
                if (await FilePicker.PickFile() is { } file)
                {
                    Last.Value = file.Remember() ?? "";
                    Opened = file.Name;
                }
            }),
            Button("Reopen last", async () =>
            {
                if (Last.Value.Length > 0 && await StorageItem.RestoreAsync(Last.Value) is FileItem file)
                    Opened = file.Name;
            })
        );
}
```
<!-- endsnippet -->

On Windows, Linux and an unsandboxed macOS application the token names the path. In the macOS App Sandbox it holds a
security-scoped bookmark, which needs the `com.apple.security.files.bookmarks.app-scope` entitlement besides
`com.apple.security.files.user-selected.read-write` (pass an entitlements file with `FujuCodesignEntitlements`; see
[Publishing](publishing.md)); without it the token is the path, which restores a file the application may not open.

On the web the token names a handle of the File System Access API, which the browser keeps in the application's
IndexedDB database. `RestoreAsync` gives the item back unless the user has refused access or the page may read it and it
has gone; a browser usually asks the user again in a later visit, and the item's first read or write asks, so use it from
a click or a key press. Clearing the site's data forgets every handle. Files from the `<input>` and downloads give no
token (`Remember()` is `null`).

### Which window owns a picker

A picker needs a window to belong to. Fuju takes it from the code that asks: a picker asked for from a component's
code belongs to that component's window, and to its scope.

- When the component goes away or its window closes while the picker is up, the picker closes and
  `await` throws `OperationCanceledException`. A `CancellationToken` passed to the call can also close it.
  Cleanup in `finally` runs in both cases. When the user cancels, the result is `null` or an empty array.
- A picker asked for from a secondary window belongs to that window; one asked for from a popup belongs to the
  window that opened the popup.
- Code outside every window's code (where `AppWindow.Current` throws) sets the options' `Owner` to an `AppWindow`.
  Without an owner, the call throws `InvalidOperationException` (from the call itself, not through the task).

Every handler runs in the scope of the code that built its node, so a synchronous click handler opens a picker as
an asynchronous one does:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/FilePickers.cs#sync-handler -->
```csharp
Button("Open…", () =>
{
    Pending = FilePicker.PickFile(); // A synchronous handler runs in the button's scope too.
});
```
<!-- endsnippet -->

An asynchronous handler, as in the first example, or a command ([Asynchronous work](async.md)) also disables the
button while the picker is up.

### Pickers opened from menus and popups

The usual "Open…" item of a menu works as it reads. A menu item's action runs in the scope of the component that
attached the menu, not in the menu's, so the picker belongs to the window, outlives the menu (which closes when the
item is clicked), and the code after the `await` resumes in that component:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/FilePickers.cs#menu -->
```csharp
public sealed partial class FileMenu : Component
{
    [State] public partial string Opened { get; set; } = "Nothing open";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("opened"),
            Button("File").MenuFlyout(
                MenuFlyoutItem("Open…", () => _ = OpenAsync()))
        );

    private async Task OpenAsync()
    {
        FileItem? file = await FilePicker.PickFile();
        if (file is not null)
            Opened = file.Name;
    }
}
```
<!-- endsnippet -->

Opening a picker can take focus away from a popup and dismiss it. For a popup with light dismissal,
the picker belongs to the window. The handler can use the selected file after the popup has closed.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/FilePickers.cs#popup-picker -->
```csharp
public sealed partial class RecentFiles : Component
{
    [State] public partial bool Open { get; set; }
    [State] public partial string Opened { get; set; } = "Nothing open";

    protected override Node Build() =>
        Column(
            Text(() => Opened).TestId("opened"),
            Button("Recent", () => Open = true),
            ShowPopup(() => Open, () =>
                Button("Browse…", async () =>
                {
                    FileItem? file = await FilePicker.PickFile();
                    Opened = file?.Name ?? "Cancelled"; // The popup may have closed while we waited.
                }),
                new PopupOptions { Dismissed = () => Open = false })
        );
}
```
<!-- endsnippet -->

A picker opened from a popup without light dismissal closes with that popup, as for any other component.

### What pickers cost

The pickers are asynchronous only. In an application that has no other asynchronous code, the first `await` brings
in the base library's thread pool and task machinery. An application that never opens a picker carries none of this.

## Opening files with the application

An application that opens documents declares the kinds of file it opens, and the system then offers it for them: a
double-click in the file manager, "Open with", a file dropped on its Dock icon, a document opened in it from another
application on iOS and Android. The files reach `OnOpenFiles` of the application as the same `FileItem`s and
`FolderItem`s a picker gives:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/OpenFiles.cs#open-files -->
```csharp
public sealed class MarkdownApp : App
{
    public readonly Signal<string> Title = new("Untitled");
    public readonly Signal<string> Body = new("");

    protected override Window MainWindow() =>
        new("Markdown", () => Column(
            Text(() => Title.Value).TestId("title"),
            Text(() => Body.Value).TestId("body")));

    // The files the application was started with, and those the system gives it while it runs.
    protected override void OnOpenFiles(StorageItem[] items)
    {
        if (items[0] is FileItem file)
            _ = OpenAsync(file);
    }

    private async Task OpenAsync(FileItem file)
    {
        Title.Value = file.Name;
        Body.Value = await file.ReadAllTextAsync(); // Resumes in the main window's scope.
    }
}
```
<!-- endsnippet -->

`OnOpenFiles` is called on the UI thread, in the main window's scope as `OnStarted` is: once, right after
`OnStarted`, with the files the application was started with, and again for each request while it runs. If the
application has no window open (on macOS after its last window closed), the main window opens again first, as
`ShowMainWindow` does, after `OnWindowReopened`. The default does nothing.

The kinds are items in the application's project file, one per kind:

```xml
<ItemGroup>
  <FujuDocumentType Include="Markdown" Extensions="md;markdown" MediaTypes="text/markdown"
                    ContentTypes="net.daringfireball.markdown" />
  <FujuDocumentType Include="Plain text" Extensions="txt" MediaTypes="text/plain"
                    ContentTypes="public.plain-text" Role="Viewer" />
</ItemGroup>
```

| Metadata | What it is | Used by |
|---|---|---|
| `Include` | The name the system shows for the kind | macOS, iOS |
| `Extensions` | File name extensions, without the dot | macOS and iOS, where no `ContentTypes` are given |
| `MediaTypes` | MIME types | Linux, Android; macOS where no `ContentTypes` are given |
| `ContentTypes` | Apple's uniform type identifiers | macOS, iOS |
| `Role` | `Editor` (the default) or `Viewer` | macOS, iOS |

Give all of them where you can: each system matches files by what it knows. An application without any
`FujuDocumentType` is never offered for a file, `OnOpenFiles` is never called, and it carries none of the code that
delivers them (the feature switch `Fuju.OpenFiles.IsSupported` is off).

| | What the system does |
|---|---|
| macOS | The bundle's `Info.plist` lists the kinds in `CFBundleDocumentTypes` (by `ContentTypes`, else by extensions and MIME types), and the Finder offers the application for them. Files opened from the Finder, with `open -a`, or dropped on the Dock icon arrive through the application delegate's `application:openURLs:`, at launch and while the application runs, to the running application. |
| Windows | Nothing is registered: the zip has no installer. "Open with" and a double-click on a file associated with the executable start it with the file's path on its command line, and the arguments that name existing files or folders are the files. Each launch is a process of its own with its own window, as for Windows programs without an installer; nothing is passed to an instance already running. |
| Linux | The desktop entry gets `MimeType=` with the kinds' `MediaTypes` and `Exec=<executable> %F`, so the file manager offers the application for those types and starts it with the paths; the arguments that name existing files or folders, document portal paths included, are the files. Each launch is a process of its own. A kind without `MediaTypes` is not declared. |
| iOS | The app manifest lists the kinds in `CFBundleDocumentTypes` by `ContentTypes`; a kind given only by `Extensions` gets a type of the application's own (`<bundle id>.<name>`), declared in `UTImportedTypeDeclarations`, which the system uses only for an extension it does not know (for `txt`, give `public.plain-text`). The application declares that it opens documents in place (`LSSupportsOpeningDocumentsInPlace`): where the system opens one in place (from Files), the item reaches the file where it is, through a security-scoped URL, and can write it; otherwise (a document another application shares) it is the read-only copy iOS put in the application's `Inbox`. A document opened at launch and one opened while the application runs both arrive. |
| Android | The activity gets `intent-filter`s for `ACTION_VIEW` and `ACTION_SEND` with the kinds' `MediaTypes`, and opens as a single task, so a document opened while the application runs reaches the running one. The items read the `content://` URI through the content resolver; `LocalPath` is null, and `CanWrite` is true only when the sender granted write access. The intent `SEND` carries the file's URI in `EXTRA_STREAM`, which the sender grants as `ClipData`. A kind without `MediaTypes` is not declared. |
| The web | Nothing: a browser does not hand files to a page this way. |

`TestPlatform.RequestOpenFromSystem` delivers files in a test as the system does: inside `UITest.Run`, at once; on a
`TestPlatform` before `App.Run`, as the files the application starts with.

## Drag and drop

Nodes become drop targets and drag sources with modifiers. The data a drag carries is in one or more formats:
`DataFormat.Text`, `DataFormat.Url`, `DataFormat.Files` (read as the same `FileItem`s and `FolderItem`s a picker
gives), or a format the application defines,
`DataFormat.Custom("com.example.card")`. A drop's effect (`DragEffects`) says what it did: `Copy`, `Move` (the
source removes the original), or `Link`.

Drag and drop works on Windows, macOS and Linux (Wayland's data devices and X11's XDND, as source and as target), and
on iOS and Android. There a drag starts as the system's own do: a long press of a finger lifts the drag source, and so
does a press of a pointer or mouse that moves; a finger that moves at once scrolls. Text and URLs leave the application;
custom formats and, on Android, files stay within it. On a touch screen on Windows and Linux, a finger on a drag source
inside a scrolling container scrolls it, unless it was first held still for the long-press time, which lifts the source
as in WinUI's lists; a finger held still half a second longer asks for the context menu instead. In a browser a `DropTarget` that accepts
`DataFormat.Files` with `DragEffects.Copy` receives files dragged onto the page. Read them with
`GetFilesAsync()` in the drop handler and `FileItem.OpenReadAsync()`, as for files chosen in the browser's
picker. A browser does not disclose their paths. `DragSource` does nothing there.

On Linux, files dragged or copied between applications also go through the desktop's document portal, so that an
application in a sandbox (Flatpak) and one outside can give each other files that the sandbox cannot see. A file taken
that way has a path the application can open, which in a sandbox is not the file's own. This needs nothing from the
application and no permission in its Flatpak manifest; without the portal the files travel by their paths alone.

### Dropping onto the application

`.DropTarget(effects, formats...)` makes a node a drop target for drags that offer one of the formats (any format
when none is given), with the effects it can perform. `.OnDrop` runs when a drag is dropped on it, and `.DragOver`
styles the node while a drag it accepts is over it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/DragAndDrop.cs#drop-files -->
```csharp
public sealed partial class Attachments : Component
{
    [State] public partial string Names { get; set; } = "Drop files here";

    protected override Node Build() =>
        Text(() => Names).Padding(24).TestId("drop")
            .DropTarget(DragEffects.Copy, DataFormat.Files)
            .DragOver(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .OnDrop(async e =>
            {
                StorageItem[]? files = await e.Data.GetFilesAsync();
                Names = string.Join(", ", files?.Select(f => f.Name) ?? []);
            });
}
```
<!-- endsnippet -->

A drag over the window goes to the nearest drop target at or above the node under the pointer that accepts one of
its formats and shares an effect with the source, skipping disabled nodes. `.OnDragEnter`, `.OnDragOver` and
`.OnDragLeave` follow it; each receives a `DropEventArgs` (except leave), whose `Effect` a handler may change.
Setting `Effect` to `DragEffects.None` in an enter handler refuses the drag, which then goes on to the next drop
target above. The `DragOver` style takes precedence over every other interaction state except disabled.

### Formats while hovering, data after the drop

While a drag hovers, only its formats are visible (`e.Data.Formats`, `e.Data.Contains(format)`), so that a target
can show whether it accepts it. The data itself is read after the drop, with the asynchronous getters
`GetTextAsync`, `GetUrlAsync`, `GetFilesAsync` and `GetBytesAsync(format)`, because some systems allow nothing
else.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/DragAndDrop.cs#formats-then-data -->
```csharp
Text(() => Received).Padding(24).TestId("text")
    .DropTarget(DragEffects.Copy, DataFormat.Text)
    .OnDragEnter(e =>
    {
        // While the drag hovers, only its formats are visible.
        if (!e.Data.Contains(DataFormat.Text))
            e.Effect = DragEffects.None;
    })
    .OnDrop(async e => Received = await e.Data.GetTextAsync() ?? "");
```
<!-- endsnippet -->

Reading earlier throws `InvalidOperationException` from the call:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/DragAndDrop.cs#read-too-early -->
```csharp
.OnDragEnter(e =>
{
    try
    {
        _ = e.Data.GetTextAsync(); // Throws InvalidOperationException: nothing is readable before the drop.
    }
    catch (InvalidOperationException error)
    {
        ReadDuringHover = error;
    }
});
```
<!-- endsnippet -->

A read must start in the drop handler: before it returns, or in an asynchronous handler before its first `await`
completes. The read may complete later. Once the drop handler has finished, the data is released and reading
throws `ObjectDisposedException`. In a drop handler, a change to `Effect` made before the first `await` is what the
source is told.

### Files that are not on the disk

A mail's attachment, a picture in a photo library or on a web page and a file inside an archive have no path to drop. They
are offered as `DataFormat.Files` like any other, and `GetFilesAsync()` gives a **copy**: the source's contents are
written to a temporary folder when the drop reads them.

- The copy is read-only (`FileItem.CanWrite` is false) and is deleted when the application ends. Copy what is to be kept.
- A file whose contents the source does not give is left out; when none is left, `GetFilesAsync()` returns `null`.
- On Windows these are the files a source describes with `FileGroupDescriptorW` and gives as `FileContents`; a mail message
  dragged out of Outlook is saved as a `.msg` file, and folders keep their contents. The read runs inside the drop, so the
  window waits for it.
- On macOS they are file promises. The source writes them while the application runs on, so the read may take a while.
- On Linux they come from a source that saves directly (`XdndDirectSave0`), which exists on X11 only.
- On iOS every file from another application may be such a copy, and on Android a file is read from the application that has
  it through its `content://` address.

### Dragging out of the application

`.DragSource(start, ended)` makes a node a drag source. When a primary press on it moves past the system's drag
threshold, `start` returns what to drag (or `null` not to drag), a system drag starts with the node drawn under the
pointer, and the press ends without a click. A target in this application or in another one receives the data.
`ended` is called once, with what the drop did; after a `Move`, the source removes what it dragged.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/DragAndDrop.cs#cards -->
```csharp
public sealed partial class Board : Component
{
    private static readonly DataFormat CardFormat = DataFormat.Custom("com.example.card");

    public StateList<Card> Todo { get; } = [new Card("Write the guide")];
    public StateList<Card> Done { get; } = [];

    protected override Node Build() =>
        Row(
            Column(For(() => Todo, card => card, card =>
                Text(card.Title).Padding(8).DragSource(
                    () => new DragContent { Text = () => card.Title }
                        .Add(CardFormat, () => card, c => Encoding.UTF8.GetBytes(((Card)c).Title)),
                    result =>
                    {
                        if (result.Effect == DragEffects.Move)
                            Todo.Remove(card);
                    }))).TestId("todo"),
            Column(For(() => Done, card => card, card => Text(card.Title).Padding(8))).Grow().Padding(24).TestId("done")
                .DropTarget(DragEffects.Move, CardFormat)
                .OnDrop(e =>
                {
                    if (e.Data.GetLocal(CardFormat) is Card card)
                        Done.Add(card);
                })
        ).Gap(16);
}
```
<!-- endsnippet -->

`DragContent` says what the drag offers:

- `Text`, `Url` and `Files` (full paths) provide the standard formats; `Add(format, value, serialize)` adds a
  custom format.
- Every provider is called lazily, when a target reads its format, and may never be called. Providers run on the UI
  thread and must return promptly: a target in another process waits for them. On macOS the file provider is called
  when the drag starts, because each file is a separate item on the drag's pasteboard.
- A drop within the application (`e.Data.IsLocal`) reads the source's objects directly and never serialises:
  `e.Data.GetLocal(format)` returns the application's own object, and works while the drag hovers too. Another
  process gets the bytes the serialiser produced; a custom format without a serialiser is offered only within the
  application.
- `AllowedEffects` is copy and move by default. `Image` is the node drawn under the pointer (the source node by
  default; it must be mounted in the same window, is rendered once as it looks when the drag starts, and is cut off
  at 1024 device pixels a side); `NoImage` draws none.

A custom format is named by a reverse-domain identifier, which the platform passes to the system as the format's
name: the pasteboard type on macOS, a registered clipboard format on Windows, the MIME type `application/x-<name>` on
Linux (`com.example.card` is `application/x-com.example.card`; a name that is itself a MIME type, such as
`image/png`, is used as it is).

### Move or copy

A drop's effect starts as the framework's choice among the effects both sides allow: **move** for a drag within the
application (rearranging), **copy** for one from elsewhere (dropping a file into an application does not take it
away from where it was), then the other, then link. A handler may choose another one.

The modifier keys narrow the choice as each system's convention says. On Windows the platform applies the shell's
rule: Ctrl copies, Shift moves, Ctrl+Shift or Alt links, and a key asking for an effect the source does not allow
gives none. On macOS the system has already masked the source's operations by the keys held.

The drag threshold (how far a press must move before it becomes a drag) is the system's setting on Windows
(`SM_CXDRAG`), the desktop's on Linux (KDE's `StartDragDist` or GNOME's `drag-threshold` on Wayland, XSETTINGS'
`Net/DndDragThreshold` on X11; 8 pixels without one) and the touch slop on Android. macOS and iOS have no such
setting; Fuju uses 4 points there, Windows' default.

### `.Draggable` and `.DragSource` on one node

`.Draggable(...)` (see [Controls](controls/README.md)) moves something within the window as the pointer moves; it
is not a system drag. A node follows the pointer with one behaviour, so when a node has both, **the one applied
last wins** and replaces the other (the same holds for `.Repeating`):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/DragAndDrop.cs#last-wins -->
```csharp
Text("Card").Padding(8).TestId("drag-source-wins")
    .Draggable(e => Moves++)
    .DragSource(() => new DragContent { Text = () => "Card" }), // Applied last: a system drag.
Text("Handle").Padding(8).TestId("draggable-wins")
    .DragSource(() => new DragContent { Text = () => "Handle" })
    .Draggable(e => Moves++, threshold: 4), // Applied last: moved within the window, no system drag.
```
<!-- endsnippet -->

To move something within the window and also drag it out as a system drag, put the two on different nodes (a
handle and its card, say); the innermost node pressed takes the press.

### Testing drag and drop

`Fuju.Testing` plays the system's part: `UITest.DropFiles(target, paths...)`, `DropText(target, text)` and
`Drop(target, data)` drop data from another application, and `DragAndDrop(source, target)` drags a drag source onto
a node as a user would; `DropFiles` also takes `TestFile`s and `TestFolder`s, items held in memory.
`AnswerFilePicker(paths...)` or `AnswerFilePicker(items...)` and `CancelFilePicker()` answer the picker that is up,
and `OpenFilePicker` shows what the application asked for. A `TestFile` keeps what the application writes to it
(`Text`, `Content`). See [Testing](testing.md).

## The clipboard

`IClipboard` has `GetTextAsync()` and `SetTextAsync(text)`, both asynchronous, because some systems only offer the
clipboard that way (a browser's clipboard API, Wayland's pipe from the owning application). On Windows and macOS the
tasks are already complete when they are returned. Text fields copy, cut and paste by themselves; this is for the
application's own commands.

`SetContentAsync(content)` writes plain text with other formats beside it, so that an application pasting it takes
the richest one it understands: a `ClipboardContent` holds the text, and `content.Set("text/html", html)` adds a
format by MIME type. Each system gets the formats under its own names (HTML is `public.html` on macOS and CF_HTML on
Windows; Linux offers the MIME types themselves). A browser takes HTML beside the text and nothing else.

A successful write means the pasteboard accepted the data on macOS, the clipboard accepted it on Windows, or
the application took ownership of the selection on X11. On Wayland, await the write so the event loop can
process the compositor's reply. Fuju checks for a new selection offering the requested types between two
`wl_display.sync` callbacks around the request, with no cancellation of its source. The event carries no
source identifier, so a matching offer cannot prove ownership. A missing offer, a superseded request or
a timeout counts as failure.

In a browser the write waits for the clipboard promise. Without that API, Fuju checks that the copy command
succeeded and its event received the data. Call from an input handler so the browser can use the current gesture.

`GetFormatAsync(mimeType)` reads a format under the same names: `text/html` for another application's formatting
(on Windows the fragment that was copied, elsewhere the markup as written, often a whole document), `text/markdown`,
or a type of your own. It returns `null` when the clipboard has no such format. Browsers, Android and iOS read
`text/html` beside the text; iOS and Android tell the user when an application reads what another copied, so read
when the user pastes. `HasFormatAsync(mimeType)` says whether a format is there without reading it where the system
allows, to enable a "Paste with formatting" command. A paste that takes the richest format:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Clipboard.cs#paste-formatted -->
```csharp
public sealed partial class NotePad : Component
{
    [State] public partial string Pasted { get; set; } = "";

    protected override Node Build() =>
        Text(() => Pasted).Padding(8).Focusable().TestId("pad").OnPaste(e => _ = PasteAsync(e.Clipboard));

    private async Task PasteAsync(IClipboard clipboard)
    {
        // The richest format there is: another application's formatting, else its text.
        if (await clipboard.GetFormatAsync("text/html") is { } html)
            Pasted = "HTML: " + html;
        else if (await clipboard.GetTextAsync() is { } text)
            Pasted = text;
    }
}
```
<!-- endsnippet -->

The clipboard is `AppWindow.Clipboard` (`null` on a platform without one), reached from any handler with
`AppWindow.Current` or, in a key, scroll, context-menu or drop event, with the event's `Window`. A copy button:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Settings.cs#copy-button -->
```csharp
public sealed partial class Snippet(string code) : Component
{
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() =>
        Row(
            Text(code).Grow(),
            Button("Copy", async () =>
            {
                AppWindow window = AppWindow.Current; // The window of the code running: this click's.
                Status = window.Clipboard is { } clipboard && await clipboard.SetTextAsync(code) ? "Copied" : "Not copied";
            }),
            Text(() => Status).TestId("status")
        ).Gap(8);
}
```
<!-- endsnippet -->

### Pasting

`.OnPaste(handler)` hears of a paste the user makes while the node or something in it has the focus: with the paste key,
from the system's Edit menu, a text box's own menu or an on-screen keyboard. A text box pastes text by itself; the
handler runs first, and `e.Handled = true` takes the paste over. Pastes bubble like key presses, so one handler on a
page's root hears of every text box in it, with `e.Target` saying which. A node that takes no text only needs to be
focusable.

The second argument says what the handler takes: `PasteKinds.Text` (the default), `Image`, `Files`, or several. A text
box's menu then offers Paste for a copied picture too, and the handler is not called when the system knows that the
clipboard has nothing of the kind. Browsers and some other systems do not know before the clipboard is read, so check what you
got. A message box that takes pictures:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Clipboard.cs#paste-into-text -->
```csharp
public sealed partial class MessageBox : Component
{
    [State] public partial string Draft { get; set; } = "";

    [State] public partial int Pictures { get; set; }

    protected override Node Build() =>
        Column(
            TextArea(() => Draft, v => Draft = v).TestId("draft").OnPaste(async e =>
            {
                e.Handled = true; // Before the first await: the text box then leaves the paste to this handler.
                if (await e.Clipboard.GetImageAsync() is not null)
                    Pictures++;
                else
                    e.Continue(); // No picture after all: the text box pastes the text.
            }, PasteKinds.Image),
            Text(() => $"{Pictures} pictures").TestId("pictures")
        ).Gap(8);
}
```
<!-- endsnippet -->

In a browser, files are only there while the paste is handled: ask for them (`GetFilesAsync()`) before the first
`await` of anything else. A control of your own with a Paste command calls `node.RequestPaste(paste)` for it, so that
handlers hear of that command as well, and offers it while `node.MayPaste()` holds.

Copy with its key, and paste:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Clipboard.cs#clipboard -->
```csharp
public sealed partial class Swatch : Component
{
    private static readonly KeyChord Copy = new('c', KeyModifiers.Primary);

    [State] public partial string Hex { get; set; } = "#0F6CBD";

    protected override Node Build() =>
        Text(() => Hex).Padding(8).Focusable().TestId("swatch")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is { } clipboard && e.Matches(Copy))
                {
                    _ = clipboard.SetTextAsync(Hex);
                    e.Handled = true;
                }
            })
            .OnPaste(e => _ = PasteAsync(e.Clipboard));

    private async Task PasteAsync(IClipboard clipboard)
    {
        if (await clipboard.GetTextAsync() is { } text)
            Hex = text;
    }
}
```
<!-- endsnippet -->

Call the clipboard from an input handler, as here: some systems allow access only while the application handles
user input (Wayland and X11 need a recent input event; a browser needs a user gesture). `GetTextAsync` returns
`null` when the clipboard holds no text or access was refused; `SetTextAsync` returns whether the clipboard now holds
the text. On Linux the clipboard works on Wayland and on X11.

### Images

`SetImageAsync(png)` copies a PNG image, and `GetImageAsync()` pastes one as PNG bytes, which `ImageSource.FromBytes`
shows. `HasImage` says whether the clipboard offers an image where the system allows checking without reading, and
`SupportsImages` says whether the platform copies images at all (it is false by default, so a platform that does not
implement them answers `false` and `null`). The image methods replace the clipboard's contents as the text methods do.

Other applications' images are converted to PNG when pasted: a Windows CF_DIBV5 or CF_DIB, a macOS or iOS pasteboard
image type (`public.tiff` and the other image types), a Linux image type the platform decodes, an Android `content://`
image clip, and a browser's `image/*` clipboard item (through a canvas when it is not PNG). A file copied in a file
manager is not an image: `HasImage` answers `false` and `GetImageAsync` returns `null`; it is a file (below). Copying gives the system its
own image formats beside PNG where it has them (CF_DIBV5, CF_DIB and the registered `PNG` format on Windows,
`public.png` on macOS and iOS, `image/png` on Linux, an image clip on Android, an `image/png` clipboard item in a
browser). In a browser images need the asynchronous Clipboard API — a secure context — and user input, as text does;
over plain HTTP `SupportsImages` is false, `SetImageAsync` returns false and `GetImageAsync` returns null. Reading
another application's image may show the system's paste notice, as reading another format does, so read when the
user pastes.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Clipboard.cs#clipboard-image -->
```csharp
public sealed partial class PicturePad : Component
{
    [State] public partial byte[]? Png { get; set; }

    protected override Node Build() =>
        Text(() => Png is null ? "Paste an image" : $"{Png.Length} bytes").Padding(8).Focusable().TestId("picture-pad")
            .OnPaste(e => _ = PasteAsync(e.Clipboard), PasteKinds.Image);

    private async Task PasteAsync(IClipboard clipboard)
    {
        Png = await clipboard.GetImageAsync(); // PNG bytes: ImageSource.FromBytes(Png) shows them.
        if (Png is not null)
            _ = clipboard.SetImageAsync(Png); // And copying them puts the image back.
    }
}
```
<!-- endsnippet -->

### Files

`GetFilesAsync()` pastes the files and folders a file manager copied, as the `StorageItem`s a file picker or a drop
gives, and `SetFilesAsync(files)` copies files for a file manager or another application to paste. `HasFiles` says
whether there are any where the system tells without a read, and `SupportsFiles` whether the platform pastes files at
all. The clipboard names the files and does not hold their contents. On a desktop a file is copied by its path, so each
item needs a `LocalPath`; `SetFilesAsync` returns `false` and leaves the clipboard as it was when one has none.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Clipboard.cs#clipboard-files -->
```csharp
public sealed partial class FileShelf : Component
{
    private static readonly KeyChord Copy = new('c', KeyModifiers.Primary);

    [State] public partial StorageItem[] Files { get; set; } = [];

    protected override Node Build() =>
        Text(() => Files is [] ? "Paste files" : string.Join(", ", Files.Select(file => file.Name)))
            .Padding(8).Focusable().TestId("shelf")
            .OnKeyDown(e =>
            {
                if (e.Window.Clipboard is { SupportsFiles: true } clipboard && e.Matches(Copy))
                {
                    _ = clipboard.SetFilesAsync(Files);
                    e.Handled = true;
                }
            })
            .OnPaste(e => _ = PasteAsync(e.Clipboard), PasteKinds.Files);

    private async Task PasteAsync(IClipboard clipboard)
    {
        if (await clipboard.GetFilesAsync() is { } files)
            Files = files; // FileItem.OpenReadAsync reads one, as after a drop or a file picker.
    }
}
```
<!-- endsnippet -->

| | Pasting | Copying | Cut |
|---|---|---|---|
| Windows | `CF_HDROP`, or files a program offers as contents (a mail's attachments), written to a temporary folder | `CF_HDROP` | `Preferred DropEffect` |
| macOS | Each item's `public.file-url` | A file URL per item | None |
| Linux | The document portal's files, `text/uri-list`, or `x-special/gnome-copied-files` | All of them | `x-special/gnome-copied-files`, and `application/x-kde-cutselection` for KDE |
| iOS | A read-only copy of each file, or the original where it is offered in place | An item per file; one outside the application's container is copied first | None |
| Android | The clip's `content://` items | A clip of `content://` items; a file with a path of its own is copied to the cache first. Files only, no folders | None |
| Browser | The files of the paste event | Not possible: `SetFilesAsync` returns `false` | None |

Windows and Linux file managers mark files that were cut, and whoever pastes them moves them. `SupportsCutFiles` says
whether the system has that mark, `HasCutFilesAsync()` whether the files on the clipboard carry it, and
`SetFilesAsync(files, cut: true)` writes it. It is the pasting application that moves the files: after a paste of cut
files, move them rather than copy them. The Finder has no Cut for files; it moves copied ones pasted with `⌥⌘V`, which
is a command of the pasting application. Elsewhere `cut` is ignored.

A browser gives a page files only with the paste event, so call `GetFilesAsync` from the handler of the paste key, as
above, and not from a button. An image copied as an image arrives there as a file too, named `image.png` by the browser.

## Opening links

`UriLauncher.Open` hands a URI to the program the system has for it: a web address to the user's default browser, a
`mailto:` address to the mail program. It returns a task of whether the system took it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/OpeningUris.cs#open-uri -->
```csharp
public sealed partial class About : Component
{
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(Span("Read the "), Hyperlink("documentation", () => _ = UriLauncher.Open("https://example.com/docs"))),
            Button("Write to us", async () =>
                Status = await UriLauncher.Open("mailto:hello@example.com") ? "" : "No mail program answered"),
            Text(() => Status).TestId("status")
        ).Gap(8);
}
```
<!-- endsnippet -->

**What is opened.** Only an absolute URI, and only one whose scheme is allowed. `Open(uri)` allows `http`, `https`
and `mailto`. Those start a browser or a mail program and nothing else, so the call is safe with an address that
came from a document, a message or a server. The system itself would take much more: a `file:` URI opens a local
file in its program, which for an executable or a script means running it, and any installed program can register a
scheme of its own and be started with whatever the URI says. A link in content the application did not write must
not reach those, so another scheme is opened only when the calling code names it, and the schemes named replace the
default three:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/OpeningUris.cs#open-uri-schemes -->
```csharp
public sealed partial class Contact(string number) : Component
{
    protected override Node Build() =>
        // The application decides that telephone links may leave it; the three default schemes no longer apply.
        Button("Call", () => _ = UriLauncher.Open("tel:" + number, "tel")).Enabled(UriLauncher.IsSupported);
}
```
<!-- endsnippet -->

Write the schemes as constants; a list taken from the content allows whatever the content asks for. A URI that is
refused (a relative one, text that is not a URI, a scheme not allowed) is not passed to the system, and the result
is `false`.

**The result** is `false` as well when the system has no program for the scheme, when the user dismisses a chooser
the system showed, and where the platform cannot open URIs at all; nothing throws. `UriLauncher.IsSupported` says
whether it can, so that an application can leave out or disable a command that would do nothing. What the program
then does with the address (whether the page loads) is not reported.

| | Windows | macOS | Linux | iOS | Android | Web |
|---|---|---|---|---|---|---|
| Opened by | `ShellExecuteEx`, in the program registered for the scheme; with none registered the shell shows nothing of its own. | `NSWorkspace`, in the default application for the scheme. | The desktop portal (`org.freedesktop.portal.OpenURI`), also from inside a Flatpak or Snap sandbox; it may first let the user choose a program. Where the session has no portal, or the portal cannot open URIs, `xdg-open`, started with the URI as its one argument and never through a shell. | `UIApplication`'s `openURL:`, in the application that handles the scheme. | An `ACTION_VIEW` intent, in the user's chosen application for the address or in a chooser; with no application for the scheme the result is `false`. | The browser: an `http` or `https` address in a new tab that cannot reach the application's page, any other scheme in the browser's handler for it, through a hidden frame, so the page stays as it is. A `javascript:` URI is always refused. |
| `IsSupported` | Always. | Always. | With a desktop portal on the session bus or `xdg-open` installed. | Always. | Always. | Always. |
| The task | Complete when returned. | Complete when returned. | Completes when the portal answers, or with whether `xdg-open` reported success (a few seconds at most). | Completes when the system has answered. | Complete when returned. | Complete when returned; a browser does not say when it blocked the tab, so `true` means it was asked. |

Call it from a handler of user input, as here: a browser opens a tab only then. In tests nothing is started:
`ui.Platform.OpenedUris` lists what the application opened, and setting `ui.Platform.CanOpenUris` to `false` acts as
a system that cannot ([Testing](testing.md)).

## Settings

`AppSettings` keeps an application's own settings between runs, in the place each system keeps them: typed values
declared once, read and written as tracked state, stored at once when written.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Settings.cs#settings -->
```csharp
public sealed partial class Preferences : Component
{
    public static readonly Setting<bool> ShowGrid = AppSettings.Bool("showGrid", true);
    public static readonly Setting<int> RecentCount = AppSettings.Int("recentCount", 5);

    protected override Node Build() =>
        Column(
            ToggleSwitch("Show the grid", () => ShowGrid.Value, v => ShowGrid.Value = v),
            Text(() => $"Showing {RecentCount.Value} recent files").TestId("recent"),
            Button("Show more", () => RecentCount.Value++)
        ).Gap(8);
}
```
<!-- endsnippet -->

- `AppSettings.Bool`, `Int`, `Double` and `String` declare a `Setting<T>` by key with its default. `Value` is
  tracked; `Reset()` forgets the stored value. An enumeration is stored by a name of the application's own (a
  `String` setting), so that renaming a member does not lose what users chose.
- A setting is read from the store the first time it is read while the application runs (from `MainWindow`,
  `OnStarted` or any window's code). A value written before `App.Run`, or where the platform keeps no settings, is
  kept in memory and stored once a store can be reached.
- In tests, each test platform has its own in-memory settings: `TestOptions.Settings` starts a test with stored
  values, and `TestPlatform.Settings` shows what was stored.
- Changes made by another process are not followed. Settings are small values; documents and caches belong in
  files the application manages.

| | Windows | macOS | Linux | iOS | Android | Web |
|---|---|---|---|---|---|---|
| Where | `REG_SZ` values under `HKCU\Software\<id>\Settings`, beside the remembered placements in `HKCU\Software\<id>\Placements`. | The application's user defaults (`NSUserDefaults`, `~/Library/Preferences/<bundle identifier>.plist`), beside the windows' remembered frames; outside a bundle the domain is the executable's name. | A text file, `$XDG_CONFIG_HOME/<id>/settings` (`~/.config` when `XDG_CONFIG_HOME` is not set), replaced whole on each change. | The application's standard user defaults (`NSUserDefaults`, `Library/Preferences/<bundle identifier>.plist` in its container). | The application's default shared preferences (`shared_prefs/<package>_preferences.xml` in its data directory), written in the background, which the system finishes before the activity stops. | The page's `localStorage`, under keys that start with the application's declared identifier (`<id>.settings.<key>`). |

Every place is the application's own, named by its identifier, the one its notifications and its desktop entry carry:

- **`<id>`** on Windows and Linux is the identifier the application declares, `FujuApplicationId`, else
  `FujuBundleIdentifier` ([publishing](publishing.md)). On Linux the build always gives one
  (`com.example.<AssemblyName>` when neither is set); on Windows a program that declares none uses its own name.
- **On macOS** the system names the domain: the bundle identifier for an application bundle, the executable's name for
  a program run outside one.
- **On iOS and Android** the place is the application's own container or data directory, named by its bundle
  identifier or package name (`FujuBundleIdentifier`), and goes when the application is deleted or its data cleared.
- **A program run during development** (`dotnet run`, a test host) keeps its data where the same program would once
  published, since the build passes it the same identifier: a development run of an application that declares
  `org.example.Notes` shares its settings with the installed one on Windows and Linux. Without an identifier, the
  program's name is its assembly's name, also when `dotnet` runs the assembly, so two programs share data only if their
  assemblies share a name. On macOS a development run is outside a bundle, so its domain is the executable's name and
  apart from the packaged application's.

## The system menu bar

`SystemMenuBar.Set(items)` puts the application's menus in the system's menu bar. The menus are `MenuBarItem`s holding
the same entries as a drawn menu ([Menus and context menus](controls/overlays.md#menus-and-context-menus)):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/MenuBar.cs#menu-bar -->
```csharp
public static class NoteMenus
{
    public static readonly Signal<bool> WordWrap = new(false);
    public static readonly Signal<int> Saved = new(0);

    public static MenuBarItem[] Bar() =>
    [
        MenuBarItem("File",
            MenuFlyoutItem("Save", () => Saved.Value++, accelerator: "Ctrl+S"),
            MenuFlyoutSeparator(),
            MenuFlyoutSubItem("Export",
                MenuFlyoutItem("PDF…", () => { }),
                MenuFlyoutItem("HTML…", () => { }))),
        MenuBarItem("View",
            ToggleMenuFlyoutItem("Word wrap", () => WordWrap.Value, v => WordWrap.Value = v, accelerator: "Ctrl+Alt+W")),
    ];
}

public sealed class MenuNotesApp : App
{
    private readonly MenuBarItem[] _menus = NoteMenus.Bar(); // Described once, used both ways.

    protected override Window MainWindow() => new("Notes", () =>
        Column(
            // Where the system has no menu bar (Windows, Linux), the window draws the same menus.
            Show(() => !SystemMenuBar.IsSupported, () => MenuBar(_menus)),
            Text(() => $"Saved {NoteMenus.Saved.Value} times").TestId("saved")));

    // Runs in the main window's scope: so do the menus' actions.
    protected override void OnStarted() => SystemMenuBar.Set(_menus);
}
```
<!-- endsnippet -->

- Set the bar in `OnStarted`, or from any component's code while the application runs; outside both it throws.
  Setting it again replaces the application's menus, and `SystemMenuBar.Set()` with no items removes them.
- An item's action runs on the UI thread in the scope of the code that set the bar, as a drawn menu's action runs in
  the scope of the code that attached it. Set in `OnStarted`, that is the main window's scope, so a file picker an
  action opens belongs to the main window.
- Whether an item is enabled, checked or selected is read again each time a menu opens and each time the system looks
  up a key equivalent; a `MenuBarItem` with `isEnabled` disables its whole menu.
- A menu can change. `SystemMenuBar.Set(() => items)` sets the bar again when state the function read changes, an entry's text
  given as `Slot(() => ...)` follows its state, and a menu or submenu
  [made with a function](controls/overlays.md#menus-and-context-menus) is made each time it opens. The key equivalents in
  such a submenu work once it has opened.
- `SystemMenuBar.IsSupported` says whether the system of the running application has a menu bar that `Set` fills.
  Where it is `false` (every system but macOS), show the drawn `MenuBar` with the same items in the window, as the
  example does: the menus are described once, and each system gets its own form.

| | macOS | Windows, Linux, iOS, Android, the web |
|---|---|---|
| `Set` | The screen's menu bar: the application menu with Quit (Cmd+Q) comes first, then one menu for each item. | Does nothing. |
| `IsSupported` | `true` | `false` |
| Accelerators | Become key equivalents, which the menu shows and which run the item from the keyboard. | |
| Icons | Not shown. | |
| Headers | AppKit's section headers. | |

Write accelerators as the rest of Fuju does, `"Ctrl+S"`: on macOS `Ctrl` is the primary modifier and becomes Command
(⌘S), as `KeyModifiers.Primary` does. An accelerator is read as modifiers and a key joined by `+`, in any case: `Ctrl`,
`Cmd`, `Command`, `Meta` or `⌘` for Command; `Control` or `⌃` for the Control key; `Alt` (or `Option`, `Opt`, `⌥`) and
`Shift` (or `⇧`); then one character, `F1` to
`F20`, `Enter`, `Tab`, `Space`, `Esc`, `Backspace`, `Delete` (the key that deletes backwards), `Del` (forwards),
`Insert`, `Home`, `End`, `PageUp`, `PageDown` or an arrow (`Up`, `Down`, `Left`, `Right`, `↑`, `↓`, `←`, `→`). The
symbols may also come directly before the key, as macOS writes them (`⇧⌘S`). An accelerator written any other way
shows no key equivalent.

The system's own context menus are on the [overlays page](controls/overlays.md#menus-and-context-menus):
`.NativeContextMenu(entries)`.

## Tray icons

A `TrayIcon` puts an icon of the application in the system's tray: the status area at the right of the menu bar on
macOS, the notification area of the taskbar on Windows, the tray of the desktop's panel on Linux. It has an image, a
title, a tooltip, a menu described with the same entries as a drawn menu, and an action; each can change while the
icon is shown.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/TrayIcons.cs#tray-icon -->
```csharp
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
```
<!-- endsnippet -->

- Create the icon on the UI thread while the application runs: in `OnStarted`, or from any component's code; outside
  both the constructor throws. `Dispose()` removes it, and every tray icon is removed when the application ends.
- The image is any `ImageSource`, read and decoded off the UI thread at the size the tray shows it, so it is sharp at
  the display's scale: a file's high-DPI variants are read as for `Image(...)`, and an `SvgSource` is drawn at exactly
  that size. The icon shows once its image has loaded; with no image, or one that cannot be read, the tray shows
  nothing (or keeps the image it had), except on macOS for an icon with a `Title`, which shows the title alone. Only
  the first frame of an animated image is shown.
- `Activated` and the menu's actions run on the UI thread in the scope of the code that created the icon, as the
  system menu bar's do: created in `OnStarted`, the main window's. Once that scope has gone, they run outside every
  window's code. Whether an entry is enabled, checked or selected is read each time the menu opens; icons in entries
  are not shown.
- The icon is not tied to the scope that created it. A component that shows one disposes it when it goes:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/TrayIcons.cs#tray-component -->
```csharp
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
```
<!-- endsnippet -->

Each system's own convention decides what the user does with the icon:

| | Windows | macOS | Linux |
|---|---|---|---|
| The icon | In the notification area, at the small-icon size of the primary monitor's scale; an image of another shape is fitted into the square and centred. Added again when Explorer restarts, and decoded again when the scale changes. | A status item in the menu bar, as tall as the image's natural size up to 18 points, as wide as its shape. | In the tray of the panel of KDE Plasma, Xfce, LXQt, Cinnamon, MATE, Budgie, COSMIC or waybar, and of GNOME with the AppIndicator extension; stock GNOME shows none. The panel gets the image at 16 to 64 pixels, fitted into a square and centred, and draws the size nearest to its own. Shown while such a panel runs: the icon appears when one starts and comes back when one restarts. |
| Click | The primary button runs `Activated`; the secondary button opens `Menu`. | Opens `Menu` below the icon when there is one, and runs `Activated` when there is none. | The panel decides. Most run `Activated` on a click with the primary button and open `Menu` with the secondary one; an icon with a `Menu` and no `Activated` opens the menu on a click. GNOME's extension opens the menu on a click and runs `Activated` on a double click. The middle button and the wheel do nothing. |
| Keyboard | `Enter` or `Space` on the focused icon runs `Activated`; the menu key or `Shift`+`F10` opens `Menu`. | | Whatever the panel offers. |
| `Menu` | The system's popup menu, in the taskbar's light or dark theme (Windows 10 version 1903 and later); the accelerator's text shows at the end of an item; a header is a disabled item. | An `NSMenu`; an accelerator becomes the item's key equivalent, shown at the end; a header is AppKit's section header. | Drawn by the panel in its own style; accelerators are not shown; a header is an item that is never enabled, as the panels' menus have none. |
| `Title` | Does nothing: the notification area shows images only. | The status item's title, after the image in the menu bar's font; an icon with a title and no image shows the title alone. A title set while the first image is loading waits for it; one set before `Icon` shows alone until the image has loaded. | The label beside the image where the panel shows one: GNOME's AppIndicator extension (`XAyatanaLabel`); other panels show the image only. |
| `ToolTip` | Shown when the pointer rests on the icon; at most 127 characters. | The status item's tool tip. | Shown when the pointer rests on the icon in the panels that show tooltips, such as KDE Plasma's; GNOME's extension shows none. |
| `IsTemplate` | Does nothing. | The image is a template: the system draws its opacity in the menu bar's colour, light or dark. | Does nothing. |
| The menu's direction | That of the window whose code created the icon, as it changes (`AppWindow.Direction`); once that window has closed, that of the main window opened after it. | The same | The same, given to the panel, which lays the menu out |
| `IsSupported` | `true` | `true` | `true` while a panel that shows tray icons runs, which can change while the application runs |

On iOS, Android and the web a `TrayIcon` does nothing and reports no error (`IsSupported` is `false`), so the same
code runs everywhere, and on Linux the same holds while no panel shows tray icons; read `TrayIcon.IsSupported` to offer something else where there is no tray.

On Linux the icon is a StatusNotifierItem on the session bus with its menu exported through `com.canonical.dbusmenu`,
the route that Qt and Chromium applications take as well, so it shows wherever theirs do. A click on the icon or its
menu brings a window forward on Wayland when the action activates one, with the activation token the panel hands over
(KDE Plasma does). The icon owns no name on the bus, so an application in a Flatpak sandbox needs only to reach the
panel's watcher: add `--talk-name=org.kde.StatusNotifierWatcher` to its finish-args, with Fuju's packaging
`<FujuFlatpakFinishArgs>--talk-name=org.kde.StatusNotifierWatcher</FujuFlatpakFinishArgs>`.

### An application that lives in the tray

Two settings let an application go on without its window on the screen, for different needs:

- **Hiding the window** keeps it open. `HidesOnClose` on the window makes its close button hide it, and
  `AppWindow.Activate()` brings it back, exactly as it was left: its content, state and position are kept and its code
  goes on running. A hidden window is an open window, so the application keeps running without anything else.
- **`KeepsApplicationRunning`** on a tray icon is for an application that runs on with no window open at all on
  Windows and Linux: closing the last window really closes it, its tree goes, and the application runs on in the tray.
  It holds only while the icon is shown, so that the application never runs on with no way back to it: on Linux,
  closing the last window while no panel shows the icon ends the application, and when the panel goes while the
  application runs only for its icon, the icon counts as shown for ten more seconds, enough for a panel that restarts
  to show it again, after which the application ends.
  `App.Current.ShowMainWindow()` opens the main window again from its description. On macOS an application runs on
  without windows anyway, as the system's convention is ([Quitting](windows.md#quitting)), so the setting matters
  there only for an application that ends with its last window (`QuitsWithLastWindow`).

An application whose window closes to the tray and comes back hides it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/TrayIcons.cs#close-to-tray -->
```csharp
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
```
<!-- endsnippet -->

- The close button hides the window; the icon's click (Windows, and most Linux panels) and its menu's "Show" (every
  system) activate it again. Its menu's "Quit" quits: `App.Quit()` closes the hidden window, asking it first if it has `CanClose`, and
  Cmd+Q on macOS does the same.
- On macOS a click on the Dock icon while the window is hidden also brings it back.
- `HidesOnClose = TrayIcon.IsSupported` keeps the close button closing where there is no tray to come back from
  (iOS, Android, the web, and Linux while no panel shows tray icons). On Linux the answer is read once, when the window is described;
  a panel that goes later leaves the window hidden, and its icon comes back with the next panel.
An application that lives in the menu bar on macOS lets its window close and takes itself out of the Dock while it has
none, so that only its icon is left; the icon opens the window again, and the application goes back in the Dock with
it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/TrayIcons.cs#menu-bar-app -->
```csharp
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
```
<!-- endsnippet -->

- `OnLastWindowClosed()` and `OnWindowReopened()` are the moments to change `ShowsInDock`: when the last window has
  closed, and when the main window opens again.
- Out of the Dock, the icon and notifications are the ways back; `ShowMainWindow()` opens the window and brings it to
  the front, which macOS allows after the click on the icon.
- On Windows and Linux the same application runs on in the tray through `KeepsApplicationRunning`, and `ShowsInDock`
  does nothing.

- Windows lets a window come to the front from the icon's click and from its menu, because the taskbar hands the
  application the foreground for them; macOS activates the application after a click on its status item; on Linux
  the panel hands over an activation token where it supports one, which the window's activation uses. See the
  per-system table in [Hiding, showing and bringing a window forward](windows.md#hiding-showing-and-bringing-a-window-forward).

## System notifications

`SystemNotification.Show` asks the system to show a notification: in Notification Centre on macOS, as a toast in the
notification centre on Windows, through the desktop's notification service on Linux, in the notification centre on
iOS and in the notification shade on Android. It has a title, a text, and an action that runs when the user clicks or
taps it; `Withdraw()` removes it again.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Notifications.cs#notification -->
```csharp
public sealed partial class ExportPanel : Component
{
    private SystemNotification? _shown;

    [State] public partial int Opened { get; set; }

    protected override Node Build() => Column(
        Button("Export", () =>
        {
            // Runs in this component's scope when the user clicks the notification.
            _shown = SystemNotification.Show("Export finished", "report.pdf is ready.", () => Opened++);
        }),
        Button("Withdraw", () => _shown?.Withdraw()),
        Text(() => SystemNotification.IsSupported ? "Notifications appear in the system's list" : "No system notifications here"));
}
```
<!-- endsnippet -->

- Show it on the UI thread while the application runs, in `OnStarted` or from any component's code; outside both,
  `Show` throws.
- The action runs on the UI thread in the scope of the code that showed the notification, as a tray icon's do. Once
  that scope has gone, it runs outside every window's code. It runs only while the application runs, and not after
  `Withdraw()`.
- The system decides how the notification looks, how long it stays on the screen and whether it stays in its list,
  as for any other application's; the user's settings for the application apply. On macOS and iOS a notification
  also shows while the application is in front.
- Where nothing can be shown, `Show` returns a notification that does nothing, and `SystemNotification.IsSupported`
  is `false`; read it to offer something else, such as a toast drawn in the window ([Controls](controls/README.md)).
- `notShown` learns that a notification was not shown and why. It runs once at most, on the UI thread in the scope of
  the code that showed the notification, and not after `Withdraw()`:
  - where nothing can be shown at all (`IsSupported` is `false`), before `Show` returns;
  - on macOS, when the user has not allowed the application's notifications, or when the system does not allow them
    for the process at all (an application run from a temporary directory, for example). The system answers after
    `Show` has returned, and its own message is the reason;
  - on Windows, when notifications are turned off for the application or for the user, or by policy, before `Show`
    returns;
  - on Linux, when the notification service or the portal answers with an error, whose name and message are the reason;
  - on iOS, when the user has not allowed the application's notifications. The system answers after `Show` has
    returned;
  - on Android, when the user refuses the permission the first notification asks for (after `Show` has returned), or
    has turned the application's notifications off (before `Show` returns).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Notifications.cs#notification-not-shown -->
```csharp
public sealed partial class ReminderPanel : Component
{
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() => Column(
        Button("Remind me", () =>
        {
            Status = "Sent";
            // Runs instead when the system does not show it, with the system's reason where it gives one.
            SystemNotification.Show("Stand up", "An hour has passed.", notShown: reason => Status = "Not shown: " + reason);
        }),
        Text(() => Status));
}
```
<!-- endsnippet -->

### A picture and buttons

A `NotificationContent` describes a notification with a picture and buttons, and each system shows them in its own form:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Notifications.cs#notification-content -->
```csharp
public sealed partial class MessagePanel : Component
{
    [State] public partial bool Muted { get; set; }

    protected override Node Build() => Button("Receive", () =>
    {
        AppWindow window = AppWindow.Current;
        SystemNotification.Show(new NotificationContent("Ada")
        {
            Body = "Here is the view from the hut.",
            Image = ImageSource.File("photos/hut.jpg"),
            ImageDescription = "A valley under snow",
            Activated = window.Activate,
            Buttons =
            [
                new NotificationButton("Reply", window.Activate) { OpensApplication = true },
                new NotificationButton("Mute", () => Muted = true),
            ],
        });
    });
}
```
<!-- endsnippet -->

| | Picture | Buttons at most | Where they are seen |
|---|---|---|---|
| Windows | below the text | 5 | in the toast |
| macOS | an attachment | 10 | when the notification is hovered or opened; more than one are in a menu |
| iOS | an attachment | 10 | when the notification is held or pulled down |
| Android | large when expanded, small beside the text when collapsed | 3 | when expanded |
| Linux | beside the text, where the service shows pictures | 3, where the service has buttons | the desktop's choice |

- `SystemNotification.SupportsImages` and `SystemNotification.MaximumButtons` say what the running system shows. What it
  does not show is left out without an error: the first buttons are the ones shown, and the notification appears without a
  picture that cannot be read. Put what matters in the title and the text, and let whatever a button does be reached in
  the application too.
- The picture is read and decoded off the UI thread, and the notification is shown once that is done.
- A notification is answered once: a click on it or on one of its buttons removes it and runs that action, on the UI
  thread in the scope of the code that showed it.
- `OpensApplication` brings the application to the front for a button. macOS, iOS and Android do it by themselves; on
  Windows and Linux the action activates the window it wants, as `Activated` does. Without it the action runs where the
  application is.
- Actions run only while the application that showed the notification runs. After it has ended, no action runs, in that
  run or in a later one:
  - on macOS and iOS a click on the notification or on a button starts the application, which starts as it always does;
  - on Android a click on the notification, or on a button with `OpensApplication`, starts it; another button does nothing;
  - on Windows and Linux an answer only dismisses the notification.

  So an application that must act on every answer keeps what is open in its own data and shows it when it starts.

### What each system needs

What each system needs for a notification to appear:

| | What the application must have | What is written on the user's machine | `IsSupported` |
|---|---|---|---|
| macOS | To run from an application bundle with a bundle identifier, as a published `.app` is (`dotnet publish -c Release -p:FujuPackage=true`, with `FujuBundleIdentifier`), and the user's permission, which the first notification asks for. A program started with `dotnet run` is no bundle and shows nothing. | Nothing by Fuju; the system keeps the user's choice in its notification settings. | `true` in a bundle, else `false` |
| Windows | Nothing. The notification carries the application's name (the executable's file description, which the build sets to `FujuAppName`) and its icon. | When the first notification is shown, the key `HKEY_CURRENT_USER\Software\Classes\AppUserModelId\<id>` (`DisplayName`, `IconUri`, `CustomActivator`) and the icon as `%LOCALAPPDATA%\<id>\NotificationIcon.png`, where `<id>` is the application's identifier: `FujuApplicationId`, else `FujuBundleIdentifier`, else the program's name. The pictures of notifications are PNG files in `%LOCALAPPDATA%\<id>\Notifications` while the notification can be shown. All of it is removed, with the folder if nothing else is in it, when the application ends with none of its notifications left in the notification centre. | `true`, unless setting up the application with the notification centre fails |
| Linux | A session bus with a notification service (`org.freedesktop.Notifications`); in a Flatpak sandbox, the desktop portal. The desktop entry named by the application's identifier gives the name and icon. | Nothing. | `true` with a service, else `false` |
| iOS | The user's permission, which the first notification asks for. The notification carries the application's name and icon. | Nothing by Fuju; the system keeps the user's choice in its notification settings. | `true` |
| Android | The user's permission (`POST_NOTIFICATIONS`, which Fuju declares in the application's manifest), which the first notification asks for. The notification carries the application's name and its icon as the status bar's small icon, which Android draws as a silhouette. | A notification channel named after the application, created with the first notification, in which the user sets how its notifications appear. | `true` |
| Web | | Nothing. | `false` |

A notification whose click should bring the application's window forward activates it, which shows it first if it
is hidden:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/DesktopIntegration/Notifications.cs#notification-brings-window -->
```csharp
public sealed partial class DownloadPanel : Component
{
    protected override Node Build() => Button("Download", () =>
    {
        AppWindow window = AppWindow.Current;
        // A click on the notification brings this window forward: shown if it was hidden, restored, focused.
        SystemNotification.Show("Download finished", "report.pdf is in Downloads.", window.Activate);
    });
}
```
<!-- endsnippet -->

The click is the user's action with the application, so each system lets the window come to the front: macOS
activates the application for the click itself; on Windows the notification centre lets the process take the
foreground while it delivers the click, and the action runs within that time; on Linux the notification service hands
over an activation token with the click (version 1.2 of the specification), which the window's activation uses, on
Wayland through `xdg_activation_v1` and on X11 for the time in its startup id. A service that hands over no token
leaves the decision to the compositor or the window manager, which may only mark the window as wanting attention; so
does the Flatpak portal. On iOS the system brings the application forward for the tap itself. On Android the tap
starts the application's activity again with an intent that the running activity receives, so its task comes to the
front, and the notification goes away.

A click runs the action while the application runs. After it has ended, a click on a notification left in the list
opens the application bundle on macOS, as the system does, and only dismisses the notification on Windows; on Linux
it depends on the notification service. On iOS and Android it opens the application, which reports nothing.

Next: [Images and icons](images-and-icons.md), [Testing](testing.md).
