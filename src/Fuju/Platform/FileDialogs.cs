namespace Fuju.Platform;

/// <summary>Which file dialog to show.</summary>
public enum FileDialogKind : byte
{
    /// <summary>Choose one or several existing files to open.</summary>
    Open,

    /// <summary>Choose where to save a file, possibly over an existing one.</summary>
    Save,

    /// <summary>Choose one or several existing folders.</summary>
    Folder,
}

/// <summary>
/// The system's file dialogs, shown on behalf of one window. A platform window implements it alongside
/// <see cref="IPlatformWindow"/>; <see cref="FileDialog"/> finds it by a type test.
/// </summary>
/// <remarks>
/// <para>
/// The dialog is the system's own (<c>NSOpenPanel</c> and <c>NSSavePanel</c> on macOS, the common item dialogs on
/// Windows, the XDG desktop portal's FileChooser on Linux), owned by the window: a sheet on macOS, a dialog that
/// disables its owner on Windows, the portal's dialog for the window's <c>parent_window</c> identifier on Linux (made
/// modal over it by the desktop). The web has no file system: a browser platform would use the browser's file picker
/// and return items it can read, or not implement the interface. The method is called
/// on the UI thread and returns at once; the task completes on the UI thread when the user has chosen or cancelled.
/// While the dialog is up, the window's frames, posted work and timers keep running.
/// </para>
/// <para>
/// Cancelling <c>cancellationToken</c> closes the dialog as if the user had cancelled it and makes the task cancelled.
/// The core cancels it when the scope that asked is disposed (its component went away) and when the window closes.
/// </para>
/// <para>
/// What a dialog returns gives access to the files without anything further on macOS outside the App Sandbox, on
/// Windows and on Linux through the XDG document portal (which hands out paths under <c>/run/user/…/doc</c>). A
/// sandboxed macOS application can use the URLs for as long as it runs; to use them in a later run it must create a
/// security-scoped bookmark from each URL while it still has access (<c>bookmarkDataWithOptions:</c> with
/// <c>NSURLBookmarkCreationWithSecurityScope</c>, which needs the
/// <c>com.apple.security.files.bookmarks.app-scope</c> entitlement besides
/// <c>com.apple.security.files.user-selected.read-write</c>) and resolve it later with
/// <c>startAccessingSecurityScopedResource</c>. That would go in <see cref="FileItem.PlatformHandle"/>; it is not built.
/// </para>
/// </remarks>
public interface IPlatformFileDialogs
{
    /// <summary>Shows a file dialog owned by this window.</summary>
    /// <param name="kind">Which dialog.</param>
    /// <param name="allowsMultiple">Whether several files or folders may be chosen (open and folder dialogs only).</param>
    /// <param name="options">What the dialog shows; read during the call, not later.</param>
    /// <param name="cancellationToken">Closes the dialog.</param>
    /// <returns>What was chosen, at least one item; <see langword="null"/> when the user cancelled.</returns>
    Task<FileItem[]?> ShowFileDialogAsync(FileDialogKind kind, bool allowsMultiple, FileDialogOptions options, CancellationToken cancellationToken);
}
