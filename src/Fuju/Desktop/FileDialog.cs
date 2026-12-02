using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The system's file dialogs: open one or several files, save a file, choose a folder.
/// </summary>
/// <remarks>
/// <para>
/// <c>var file = await FileDialog.Open(new() { Filters = [new("Images", "png", "jpg")] });</c>
/// </para>
/// <para>
/// Call these on the UI thread, from a component's code (a handler, a binding, an effect): the dialog belongs to that
/// code's window, and to its scope. Code in a secondary window gets a dialog on that window; code in a popup gets one
/// on the window that opened the popup. The <c>await</c> resumes on the UI thread. When the user cancels, the result is
/// <see langword="null"/> (or empty). When the scope is disposed while the dialog is up (the component went away, the
/// window closed), the dialog closes and the task is cancelled; as with all work of a disposed scope, nothing after
/// the <c>await</c> runs. Passing <c>cancellationToken</c> closes it as well.
/// </para>
/// <para>
/// <b>Menus and other popups.</b> A menu item's action runs in the scope of the code that attached the menu (the
/// component that built the menu's button), not in the menu's, so <c>MenuFlyoutItem("Open…", () =&gt; _ = OpenAsync())</c>
/// in a window's component shows a dialog that outlives the menu, and <c>OpenAsync</c> resumes in that component when
/// the user answers. Code in any other popup that goes away by itself (light dismissal, which the dialog taking the
/// focus causes) gets a dialog whose lifetime is its window's: it stays when the popup goes, and closes with the
/// window. The awaiting code itself belonged to the popup and does not resume once the popup has gone; the task
/// still completes, so give the result to code that outlives the popup, or put the command in a menu. A dialog asked
/// for from a popup that is not light-dismissed closes with that popup's scope, as for any other component.
/// </para>
/// <para>
/// Every handler the framework invokes runs in its node's scope with its window set (a synchronous click handler as
/// much as an asynchronous one), so the dialog finds its window from any of them. Outside every window's code (where
/// <see cref="AppWindow.Current"/> throws), set <see cref="FileDialogOptions.Owner"/>; without it, the call throws
/// <see cref="InvalidOperationException"/>. A
/// platform without file dialogs throws <see cref="NotSupportedException"/>. Both are thrown by the call itself, not
/// through the task.
/// </para>
/// </remarks>
public static class FileDialog
{
    /// <summary>Lets the user choose one existing file.</summary>
    /// <param name="options">Title, filters and starting folder; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the dialog.</param>
    /// <returns>The file, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<FileItem?> Open(FileDialogOptions? options = null, CancellationToken cancellationToken = default) =>
        Then(First, Show(FileDialogKind.Open, false, options, cancellationToken, out Scope? resumeIn), resumeIn);

    /// <summary>Lets the user choose one or several existing files.</summary>
    /// <param name="options">Title, filters and starting folder; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the dialog.</param>
    /// <returns>The files, in the order the system gives them; empty if the user cancelled.</returns>
    public static Task<FileItem[]> OpenMany(FileDialogOptions? options = null, CancellationToken cancellationToken = default) =>
        Then(All, Show(FileDialogKind.Open, true, options, cancellationToken, out Scope? resumeIn), resumeIn);

    /// <summary>
    /// Lets the user choose where to save a file. When the chosen file exists, the dialog asks before replacing it
    /// (see <see cref="FileDialogOptions.ConfirmOverwrite"/>). Nothing is written: the application writes the file.
    /// </summary>
    /// <param name="options">Title, filters, suggested name and folder; <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the dialog.</param>
    /// <returns>The file to write, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<FileItem?> Save(FileDialogOptions? options = null, CancellationToken cancellationToken = default) =>
        Then(First, Show(FileDialogKind.Save, false, options, cancellationToken, out Scope? resumeIn), resumeIn);

    /// <summary>Lets the user choose a folder.</summary>
    /// <param name="options">Title and starting folder; filters are ignored. <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the dialog.</param>
    /// <returns>The folder, or <see langword="null"/> if the user cancelled.</returns>
    public static Task<FileItem?> ChooseFolder(FileDialogOptions? options = null, CancellationToken cancellationToken = default) =>
        Then(First, Show(FileDialogKind.Folder, false, options, cancellationToken, out Scope? resumeIn), resumeIn);

    /// <summary>Lets the user choose one or several folders.</summary>
    /// <param name="options">Title and starting folder; filters are ignored. <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Closes the dialog.</param>
    /// <returns>The folders; empty if the user cancelled.</returns>
    public static Task<FileItem[]> ChooseFolders(FileDialogOptions? options = null, CancellationToken cancellationToken = default) =>
        Then(All, Show(FileDialogKind.Folder, true, options, cancellationToken, out Scope? resumeIn), resumeIn);

    private static async Task<FileItem?> First(Task<FileItem[]?> dialog)
    {
        FileItem[]? items = await dialog.ConfigureAwait(true);
        return items is { Length: > 0 } ? items[0] : null;
    }

    private static async Task<FileItem[]> All(Task<FileItem[]?> dialog) => await dialog.ConfigureAwait(true) ?? [];

    /// <summary>
    /// Turns the dialog's result into what the method returns, in <paramref name="resumeIn"/> if it is given: the
    /// dialog's own continuation then runs in the window's scope, so the returned task completes even after the scope
    /// that asked (a light-dismissed popup's) has gone.
    /// </summary>
    private static Task<T> Then<T>(Func<Task<FileItem[]?>, Task<T>> then, Task<FileItem[]?> dialog, Scope? resumeIn)
    {
        if (resumeIn is null)
            return then(dialog);
        Scope.Activation activation = resumeIn.Enter();
        try
        {
            return then(dialog);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    /// <summary>Finds the owner window and its dialogs, links the scope's token in, and shows the dialog.</summary>
    /// <remarks><c>resumeIn</c> receives the scope the dialog's result is delivered in when it is not the asking one.</remarks>
    internal static Task<FileItem[]?> Show(FileDialogKind kind, bool multiple, FileDialogOptions? options, CancellationToken cancellationToken,
        out Scope? resumeIn)
    {
        resumeIn = null;
        options ??= FileDialogOptions.Default;
        Scope? scope = Scope.CurrentScope;
        WindowHost host = TopLevel(options.Owner?.OpenHost ?? WindowHost.Ambient ??
            throw new InvalidOperationException("A file dialog needs a window: call it from a window's code (a Build, a binding, an event handler), or set FileDialogOptions.Owner."));
        if (host.IsClosed)
            return Task.FromCanceled<FileItem[]?>(new CancellationToken(canceled: true));
        if (host.Window is not IPlatformFileDialogs dialogs)
            throw new NotSupportedException("This platform has no file dialogs.");
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<FileItem[]?>(cancellationToken);

        // The dialog closes with the scope that asked, or with the window if the code runs outside any scope or in a
        // popup that goes away by itself (the dialog taking the focus would dismiss it).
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
        if (!cancellationToken.CanBeCanceled)
            return dialogs.ShowFileDialogAsync(kind, multiple, options, scopeToken);
        if (resumeIn is null)
            return ShowLinked(dialogs, kind, multiple, options, scopeToken, cancellationToken);

        // The linking await resumes in the window's scope too, or it would never finish once the popup has gone.
        Scope.Activation activation = resumeIn.Enter();
        try
        {
            return ShowLinked(dialogs, kind, multiple, options, scopeToken, cancellationToken);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    /// <summary>
    /// The window a dialog asked for from <paramref name="host"/> belongs to: the window itself, or for a popup the
    /// window that opened it (through nested popups). A popup is a transient surface that a dialog taking the focus
    /// would light-dismiss, and on the systems a dialog must hang off a real window.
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

    private static async Task<FileItem[]?> ShowLinked(IPlatformFileDialogs dialogs, FileDialogKind kind, bool multiple, FileDialogOptions options,
        CancellationToken scopeToken, CancellationToken cancellationToken)
    {
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(scopeToken, cancellationToken);
        return await dialogs.ShowFileDialogAsync(kind, multiple, options, linked.Token).ConfigureAwait(true);
    }
}

/// <summary>What a file dialog shows. Every property is optional.</summary>
public sealed class FileDialogOptions
{
    internal static readonly FileDialogOptions Default = new();

    /// <summary>The dialog's title or message; the system's own by default.</summary>
    public string? Title { get; init; }

    /// <summary>
    /// The kinds of file offered, the first one selected. Open and save dialogs only. On Windows the user picks one
    /// from a list; on macOS the open panel shows the files any filter allows, and the save panel uses the first filter's
    /// first extension. With no filters every file is shown.
    /// </summary>
    public FileFilter[] Filters { get; init; } = [];

    /// <summary>The folder the dialog starts in; the system's choice (usually the last folder used) by default.</summary>
    public string? Folder { get; init; }

    /// <summary>The name a save dialog suggests; for open dialogs, the name it preselects where the system supports that.</summary>
    public string? DefaultName { get; init; }

    /// <summary>
    /// Whether a save dialog asks before replacing an existing file. The default is <see langword="true"/>. macOS always
    /// asks: its save panel has no setting for it.
    /// </summary>
    public bool ConfirmOverwrite { get; init; } = true;

    /// <summary>The window that owns the dialog; by default, the window of the code that asks.</summary>
    public AppWindow? Owner { get; init; }
}

/// <summary>A kind of file a file dialog offers, by name and extensions.</summary>
public readonly struct FileFilter : IEquatable<FileFilter>
{
    /// <summary>Creates a filter.</summary>
    /// <param name="Name">What the user sees, such as <c>Images</c>.</param>
    /// <param name="Extensions">Extensions without the dot (<c>png</c>, <c>jpg</c>); <c>*</c> for every file.</param>
    public FileFilter(string Name, params string[] Extensions)
    {
        this.Name = Name;
        this.Extensions = Extensions;
    }

    /// <summary>What the user sees.</summary>
    public string Name { get; }

    /// <summary>Extensions without the dot; <c>*</c> for every file.</summary>
    public string[] Extensions { get; }

    /// <inheritdoc/>
    public bool Equals(FileFilter other) => string.Equals(Name, other.Name, StringComparison.Ordinal) && ReferenceEquals(Extensions, other.Extensions);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FileFilter other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Name is null ? 0 : string.GetHashCode(Name, StringComparison.Ordinal), Extensions);

    /// <summary>Whether two filters are the same.</summary>
    public static bool operator ==(FileFilter left, FileFilter right) => left.Equals(right);

    /// <summary>Whether two filters differ.</summary>
    public static bool operator !=(FileFilter left, FileFilter right) => !left.Equals(right);
}

/// <summary>A file or folder that the user chose in a file dialog or dropped on the application.</summary>
/// <remarks>
/// On the desktop systems an item has a path, which the application opens as any other. The type does not assume one:
/// a system without a file system the application can reach (a browser) hands out a name and a handle instead, so
/// <see cref="Path"/> is <see langword="null"/> there.
/// </remarks>
public sealed class FileItem
{
    /// <summary>Creates an item for a path.</summary>
    /// <param name="path">The full path.</param>
    public FileItem(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        Path = path;
        // Either separator: on Windows a path may end in '/' as well as '\'.
        ReadOnlySpan<char> separators = [System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar];
        Name = System.IO.Path.GetFileName(path.AsSpan().TrimEnd(separators)).ToString();
    }

    /// <summary>Creates an item without a path: a name and what the platform reaches the file through.</summary>
    /// <param name="name">The file or folder name.</param>
    /// <param name="platformHandle">The platform's handle to it.</param>
    public FileItem(string name, object platformHandle)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(platformHandle);
        Name = name;
        PlatformHandle = platformHandle;
    }

    /// <summary>The full path; <see langword="null"/> where the system gives none (see the remarks).</summary>
    public string? Path { get; }

    /// <summary>The file or folder name: the last part of the path.</summary>
    public string Name { get; }

    /// <summary>
    /// What the platform needs to reach the file or keep access to it beyond the path, where it needs anything: on a
    /// sandboxed macOS application a security-scoped bookmark, in a browser the file handle. <see langword="null"/> on
    /// every platform implemented so far.
    /// </summary>
    public object? PlatformHandle { get; init; }
}
