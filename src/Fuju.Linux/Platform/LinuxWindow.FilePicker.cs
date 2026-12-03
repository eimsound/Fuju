using Fuju.Linux.Portal;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>File pickers through the XDG desktop portal's FileChooser, owned by the window.</summary>
internal abstract partial class LinuxWindow : IPlatformFilePicker
{
    /// <inheritdoc />
    /// <remarks>
    /// True when the session bus has the portal's FileChooser (version 3 or later for folders), which the first call
    /// asks, waiting at most <see cref="DesktopPortal.ProbeTimeout"/> ms.
    /// </remarks>
    public bool SupportsFilePicker(FilePickerKind kind) =>
        Platform.FilePickerPortal is { } portal && portal.HasFileChooser(kind == FilePickerKind.Folder);

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The picker is the desktop's own, shown by its portal back end (GTK, GNOME, KDE, ...) in another process, through
    /// <c>org.freedesktop.portal.FileChooser</c> on the session bus (<see cref="DesktopPortal"/>,
    /// <see cref="PortalFileDialog"/>): <c>OpenFile</c> for files (<c>multiple</c>) and folders (<c>directory</c>),
    /// <c>SaveFile</c> with <c>current_name</c>; <c>current_folder</c>, <c>filters</c> (the first one also as
    /// <c>current_filter</c>) and <c>modal</c>. Its <c>parent_window</c> is <c>x11:</c> and the window's XID in hex on
    /// X11, and on Wayland <c>wayland:</c> and a handle from xdg-foreign v2's <c>export_toplevel</c>, or empty where the
    /// compositor has no <c>zxdg_exporter_v2</c>; a popup's picker goes to the window at the root of its chain. The
    /// call returns at once; the window's frames and the event loop go on while the picker is up.
    /// </para>
    /// <para>
    /// The portal's back ends ask before replacing a file. An empty title lets the back end show what it shows for one.
    /// The paths may be under the document portal's <c>/run/user/…/doc</c> inside a sandbox. A portal that refuses a
    /// request, or a bus that goes away while a picker is up, fails the task with an <see cref="IOException"/>.
    /// </para>
    /// </remarks>
    public Task<StorageItem[]?> PickAsync(FilePickerRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Platform.RequireUiThread();
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<StorageItem[]?>(cancellationToken);
        LinuxWindow owner = this;
        while (owner.PopupOwner is { } parent)
            owner = parent;
        if (owner.IsClosed)
            return Task.FromCanceled<StorageItem[]?>(new CancellationToken(canceled: true));
        if (Platform.FilePickerPortal is not { } portal || !portal.HasFileChooser(request.Kind == FilePickerKind.Folder))
            return Task.FromResult<StorageItem[]?>(null);
        var dialog = new PortalFileDialog(portal, Platform, request, cancellationToken);
        dialog.Start(owner);
        return dialog.Task;
    }

    /// <summary>
    /// Finds this window's identifier for a portal request's <c>parent_window</c> (a file dialog, opening a URI) and
    /// passes it to <see cref="PortalRequest.OnParentKnown"/>, before returning or later from the event loop; an empty
    /// one where there is none. Returns what to release when the request ends (an export), or null.
    /// </summary>
    internal abstract IDisposable? ExportForPortal(PortalRequest request);
}
