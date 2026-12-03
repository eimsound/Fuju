using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The system's file pickers: open one or several files, save a file, choose a folder.
/// </summary>
/// <remarks>
/// <para>
/// <c>FileItem? file = await FilePicker.PickFile(new() { Types = [FileType.Images] });</c> then
/// <c>byte[] bytes = await file.ReadAllBytesAsync();</c>. What a picker returns is read and written through the item
/// (<see cref="FileItem"/>, <see cref="FolderItem"/>), which works on every system, including those without paths.
/// </para>
/// <para>
/// Saving gives the content with the call: <c>await FilePicker.Save(new() { SuggestedName = "notes.txt" }, text)</c>, or a
/// callback that writes into a stream. The system decides the order: the desktop systems and Android ask where and
/// then write into the chosen file; iOS writes a copy and then asks where to export it. The returned file can be
/// written again (a later save without a picker) where <see cref="FileItem.CanWrite"/> says so.
/// </para>
/// <para>
/// Call these on the UI thread, from a component's code (a handler, a binding, an effect): the picker belongs to that
/// code's window, and to its scope. Code in a secondary window gets a picker on that window; code in a popup gets one
/// on the window that opened the popup. The <c>await</c> resumes on the UI thread. When the user cancels, the result is
/// <see langword="null"/> (or empty). When the scope is disposed while the picker is up (the component went away, the
/// window closed), the picker closes and the task is cancelled; as with all work of a disposed scope, nothing after
/// the <c>await</c> runs. Passing <c>cancellationToken</c> closes it as well.
/// </para>
/// <para>
/// <b>Menus and other popups.</b> A menu item's action runs in the scope of the code that attached the menu (the
/// component that built the menu's button), not in the menu's, so <c>MenuFlyoutItem("Open…", () =&gt; _ = OpenAsync())</c>
/// in a window's component shows a picker that outlives the menu, and <c>OpenAsync</c> resumes in that component when
/// the user answers. Code in any other popup that goes away by itself (light dismissal, which the picker taking the
/// focus causes) gets a picker whose lifetime is its window's: it stays when the popup goes, and closes with the
/// window. The awaiting code itself belonged to the popup and does not resume once the popup has gone; the task
/// still completes, so give the result to code that outlives the popup, or put the command in a menu. A picker asked
/// for from a popup that is not light-dismissed closes with that popup's scope, as for any other component.
/// </para>
/// <para>
/// Every handler the framework invokes runs in its node's scope with its window set, so the picker finds its window
/// from any of them. Outside every window's code (where <see cref="AppWindow.Current"/> throws), set the options'
/// <c>Owner</c>; without it, the call throws <see cref="InvalidOperationException"/> from the call itself. On a system
/// without the picker (<see cref="IsSupported"/>, <see cref="CanPickFolder"/>) the call shows nothing and returns as
/// if the user had cancelled.
/// </para>
/// </remarks>
public static class FilePicker
{
    /// <summary>
    /// Whether the window whose code runs can show the open and save pickers. False outside every window's code, and
    /// on Linux without the desktop portal's file chooser.
    /// </summary>
    public static bool IsSupported => Supports(FilePickerKind.Open);

    /// <summary>Whether the window whose code runs can show the folder picker.</summary>
    public static bool CanPickFolder => Supports(FilePickerKind.Folder);

    /// <summary>Lets the user choose one existing file.</summary>
    /// <param name="options">Title, file types and starting place; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the picker.</param>
    /// <returns>The file, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<FileItem?> PickFile(FilePickerOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= FilePickerOptions.Default;
        FilePickerRequest request = new(FilePickerKind.Open, false, options.Title, options.Types, options.StartIn, null);
        return Run(request, options.Owner, cancellationToken, (picker, token) => FirstFile(picker.PickAsync(request, token)));
    }

    /// <summary>Lets the user choose one or several existing files.</summary>
    /// <param name="options">Title, file types and starting place; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the picker.</param>
    /// <returns>The files, in the order the system gives them; empty if the user cancelled.</returns>
    public static Task<FileItem[]> PickFiles(FilePickerOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= FilePickerOptions.Default;
        FilePickerRequest request = new(FilePickerKind.Open, true, options.Title, options.Types, options.StartIn, null);
        return Run(request, options.Owner, cancellationToken, (picker, token) => AllFiles(picker.PickAsync(request, token)), []);
    }

    /// <summary>Lets the user choose a folder, which the application can then list and create files in.</summary>
    /// <param name="options">Title and starting place; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the picker.</param>
    /// <returns>The folder, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<FolderItem?> PickFolder(FolderPickerOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= FolderPickerOptions.Default;
        FilePickerRequest request = new(FilePickerKind.Folder, false, options.Title, [], options.StartIn, null);
        return Run(request, options.Owner, cancellationToken, (picker, token) => FirstFolder(picker.PickAsync(request, token)));
    }

    /// <summary>
    /// Saves a file the user places: <paramref name="write"/> writes its content into the stream it is given. When the
    /// chosen file exists the system asks before it is replaced. If <paramref name="write"/> throws, the task fails
    /// with its exception, and what it wrote before stays.
    /// </summary>
    /// <param name="options">Suggested name, title, file types and starting place.</param>
    /// <param name="write">Writes the content; runs on the UI thread, before or after the picker depending on the system.</param>
    /// <param name="cancellationToken">Closes the picker, and is passed to <paramref name="write"/>.</param>
    /// <returns>The saved file, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<FileItem?> Save(SaveFileOptions options, Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(write);
        FilePickerRequest request = new(FilePickerKind.Save, false, options.Title, options.Types, options.StartIn, options.SuggestedName);
        return Run(request, options.Owner, cancellationToken, (picker, token) => picker.SaveAsync(request, write, token));
    }

    /// <summary>Saves text, as UTF-8, in a file the user places; see the overload with a callback.</summary>
    /// <param name="options">Suggested name, title, file types and starting place.</param>
    /// <param name="text">The file's content.</param>
    /// <param name="cancellationToken">Closes the picker.</param>
    /// <returns>The saved file, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<FileItem?> Save(SaveFileOptions options, string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return Save(options, (stream, token) => stream.WriteAsync(bytes, token).AsTask(), cancellationToken);
    }

    private static bool Supports(FilePickerKind kind) =>
        WindowHost.Ambient is { } host && TopLevel(host) is { IsClosed: false, Window: IPlatformFilePicker picker } && picker.SupportsFilePicker(kind);

    private static async Task<FileItem?> FirstFile(Task<StorageItem[]?> pick) =>
        await pick.ConfigureAwait(true) is [FileItem file, ..] ? file : null;

    private static async Task<FolderItem?> FirstFolder(Task<StorageItem[]?> pick) =>
        await pick.ConfigureAwait(true) is [FolderItem folder, ..] ? folder : null;

    private static async Task<FileItem[]> AllFiles(Task<StorageItem[]?> pick)
    {
        StorageItem[]? items = await pick.ConfigureAwait(true);
        if (items is null)
            return [];
        var files = new List<FileItem>(items.Length);
        foreach (StorageItem item in items)
        {
            if (item is FileItem file)
                files.Add(file);
        }

        return [.. files];
    }

    /// <summary>
    /// Finds the owner window and its picker, decides whose lifetime the picker has, links the caller's token in, and
    /// runs <paramref name="show"/>. Its continuations run in the window's scope when the asking scope may go first (a
    /// light-dismissed popup's), so the returned task completes even then.
    /// </summary>
    private static Task<T> Run<T>(FilePickerRequest request, AppWindow? owner, CancellationToken cancellationToken,
        Func<IPlatformFilePicker, CancellationToken, Task<T>> show, T unsupported = default!)
    {
        Scope? scope = Scope.CurrentScope;
        WindowHost host = TopLevel(owner?.OpenHost ?? WindowHost.Ambient ??
            throw new InvalidOperationException("A file picker needs a window: call it from a window's code (a Build, a binding, an event handler), or set the options' Owner."));
        if (host.IsClosed)
            return Task.FromCanceled<T>(new CancellationToken(canceled: true));
        if (host.Window is not IPlatformFilePicker picker || !picker.SupportsFilePicker(request.Kind))
            return Task.FromResult(unsupported);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<T>(cancellationToken);

        // The picker closes with the scope that asked, or with the window if the code runs outside any scope or in a
        // popup that goes away by itself (the picker taking the focus would dismiss it).
        Scope? resumeIn = null;
        CancellationToken scopeToken;
        if (scope?.Host is { } scopeHost && TopLevel(scopeHost) == host)
        {
            if (InLightDismissedPopup(scopeHost))
            {
                resumeIn = host.RootScope;
                scopeToken = host.RootScope.CancellationToken;
            }
            else
            {
                scopeToken = scope.CancellationToken;
            }
        }
        else
        {
            scopeToken = host.RootScope.CancellationToken;
            if (scope?.Host is { } other && InLightDismissedPopup(other))
                resumeIn = host.RootScope; // An explicit owner, asked for from a popup that may go first.
        }

        if (resumeIn is null)
            return Start(picker, show, scopeToken, cancellationToken);
        Scope.Activation activation = resumeIn.Enter();
        try
        {
            return Start(picker, show, scopeToken, cancellationToken);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private static Task<T> Start<T>(IPlatformFilePicker picker, Func<IPlatformFilePicker, CancellationToken, Task<T>> show,
        CancellationToken scopeToken, CancellationToken cancellationToken) =>
        cancellationToken.CanBeCanceled ? Linked(picker, show, scopeToken, cancellationToken) : show(picker, scopeToken);

    private static async Task<T> Linked<T>(IPlatformFilePicker picker, Func<IPlatformFilePicker, CancellationToken, Task<T>> show,
        CancellationToken scopeToken, CancellationToken cancellationToken)
    {
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(scopeToken, cancellationToken);
        return await show(picker, linked.Token).ConfigureAwait(true);
    }

    /// <summary>
    /// The window a picker asked for from <paramref name="host"/> belongs to: the window itself, or for a popup the
    /// window that opened it (through nested popups). A popup is a transient surface that a picker taking the focus
    /// would light-dismiss, and on the systems a picker must hang off a real window.
    /// </summary>
    internal static WindowHost TopLevel(WindowHost host)
    {
        while (host.IsPopup && host.Owner is { } owner)
            host = owner;
        return host;
    }

    /// <summary>Whether <paramref name="host"/> is, or is nested in, a popup that is light-dismissed.</summary>
    private static bool InLightDismissedPopup(WindowHost host)
    {
        for (WindowHost? h = host; h is { IsPopup: true }; h = h.Owner)
        {
            if (h.PopupNode is { Options.LightDismiss: true })
                return true;
        }

        return false;
    }
}

/// <summary>What the open picker shows. Every property is optional.</summary>
public sealed class FilePickerOptions
{
    internal static readonly FilePickerOptions Default = new();

    /// <summary>The picker's title or message; the system's own by default. The mobile systems show none.</summary>
    public string? Title { get; init; }

    /// <summary>
    /// The kinds of file offered, the first one selected; every file when empty. On Windows and Linux the user picks
    /// one from a list; on macOS, iOS, Android and the web the picker shows the files any of them allows.
    /// </summary>
    public FileType[] Types { get; init; } = [];

    /// <summary>
    /// Where the picker starts: a folder, or a file whose folder it starts in, from an earlier pick; the system's choice
    /// (usually the last place used) by default.
    /// </summary>
    public StorageItem? StartIn { get; init; }

    /// <summary>The window that owns the picker; by default, the window of the code that asks.</summary>
    public AppWindow? Owner { get; init; }
}

/// <summary>What the folder picker shows. Every property is optional.</summary>
public sealed class FolderPickerOptions
{
    internal static readonly FolderPickerOptions Default = new();

    /// <summary>The picker's title or message; the system's own by default. The mobile systems show none.</summary>
    public string? Title { get; init; }

    /// <summary>Where the picker starts; the system's choice by default.</summary>
    public StorageItem? StartIn { get; init; }

    /// <summary>The window that owns the picker; by default, the window of the code that asks.</summary>
    public AppWindow? Owner { get; init; }
}

/// <summary>What the save picker shows. Every property is optional.</summary>
public sealed class SaveFileOptions
{
    /// <summary>The name the picker suggests, with its extension.</summary>
    public string? SuggestedName { get; init; }

    /// <summary>The picker's title or message; the system's own by default. The mobile systems show none.</summary>
    public string? Title { get; init; }

    /// <summary>
    /// The kinds of file the user may save as, the first one selected; a name typed without an extension gets the
    /// selected kind's first extension on Windows and macOS.
    /// </summary>
    public FileType[] Types { get; init; } = [];

    /// <summary>Where the picker starts; the system's choice by default.</summary>
    public StorageItem? StartIn { get; init; }

    /// <summary>The window that owns the picker; by default, the window of the code that asks.</summary>
    public AppWindow? Owner { get; init; }
}

/// <summary>
/// A kind of file a picker offers: a name the user sees, file extensions, and optionally media types for the systems
/// that filter by type. The common kinds are predefined.
/// </summary>
/// <remarks>
/// The extensions are enough on every system: Android, iOS and the web derive the type of each from its extension. Give
/// media types as well where a whole family is meant (<c>image/*</c>), which extensions cannot list.
/// </remarks>
public sealed class FileType
{
    /// <summary>Creates a kind of file.</summary>
    /// <param name="name">What the user sees, such as <c>Images</c>.</param>
    /// <param name="extensions">Extensions, with or without the dot (<c>png</c>, <c>jpg</c>); none for every file.</param>
    public FileType(string name, params string[] extensions)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(extensions);
        Name = name;
        var trimmed = new List<string>(extensions.Length);
        foreach (string extension in extensions)
        {
            if (extension.TrimStart('.') is { Length: > 0 } e && e != "*")
                trimmed.Add(e);
        }

        Extensions = [.. trimmed];
    }

    /// <summary>What the user sees.</summary>
    public string Name { get; }

    /// <summary>Extensions without the dot; empty for every file.</summary>
    public string[] Extensions { get; }

    /// <summary>Media types (<c>image/png</c>, <c>image/*</c>) for the systems that filter by them; none by default.</summary>
    public string[] MediaTypes { get; init; } = [];

    /// <summary>Whether the kind allows every file: no extensions and no media types.</summary>
    public bool IsAnyFile => Extensions.Length == 0 && MediaTypes.Length == 0;

    /// <summary>Pictures: PNG, JPEG, GIF, WebP, HEIC, TIFF, BMP and the rest of <c>image/*</c>.</summary>
    public static FileType Images { get; } = new("Images", "png", "jpg", "jpeg", "gif", "webp", "heic", "heif", "tif", "tiff", "bmp") { MediaTypes = ["image/*"] };

    /// <summary>Sound: MP3, AAC, M4A, WAV, FLAC, Ogg, Opus and the rest of <c>audio/*</c>.</summary>
    public static FileType Audio { get; } = new("Audio", "mp3", "aac", "m4a", "wav", "flac", "ogg", "opus") { MediaTypes = ["audio/*"] };

    /// <summary>Video: MP4, MOV, M4V, WebM, MKV, AVI and the rest of <c>video/*</c>.</summary>
    public static FileType Video { get; } = new("Video", "mp4", "mov", "m4v", "webm", "mkv", "avi") { MediaTypes = ["video/*"] };

    /// <summary>Plain text.</summary>
    public static FileType Text { get; } = new("Text", "txt") { MediaTypes = ["text/plain"] };

    /// <summary>PDF documents.</summary>
    public static FileType Pdf { get; } = new("PDF", "pdf") { MediaTypes = ["application/pdf"] };

    /// <summary>Every file.</summary>
    public static FileType AnyFile { get; } = new("All files");

    /// <summary>The name.</summary>
    public override string ToString() => Name;
}
