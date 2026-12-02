using Fuju.Linux.Platform;
using Fuju.Linux.Portal;
using Fuju.Platform;

namespace Fuju.Linux;

/// <summary>Opening a URI through the desktop portal's OpenURI or, where there is none, <c>xdg-open</c>.</summary>
public sealed partial class LinuxPlatform : IPlatformUriLauncher
{
    private bool? _canOpenUris;

    /// <inheritdoc />
    /// <remarks>
    /// Whether <c>xdg-open</c> is an executable on <c>PATH</c> or, when it is not, whether the desktop portal on the
    /// session bus has OpenURI (asked once, waiting at most <see cref="DesktopPortal.ProbeTimeout"/> ms for a portal the
    /// bus starts). Decided by the first read and kept.
    /// </remarks>
    public bool CanOpenUris
    {
        get
        {
            RequireUiThread();
            return _canOpenUris ??= XdgOpen.Find() is not null || OpenDesktopPortal(out _) is { } portal && portal.HasOpenUri();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The desktop portal's <c>org.freedesktop.portal.OpenURI.OpenURI</c> on the session bus (<see cref="PortalUriRequest"/>)
    /// with the URI's <see cref="Uri.AbsoluteUri"/> and no options, which also serves a Flatpak or Snap sandbox. Its
    /// <c>parent_window</c> is that of a file dialog: <c>x11:</c> and the XID, <c>wayland:</c> and an xdg-foreign handle,
    /// or empty without an owner or an exporter; a popup's goes to the window at the root of its chain. The result is
    /// the portal's answer: true for response 0, false when the user dismissed its chooser or it found no program.
    /// </para>
    /// <para>
    /// <c>xdg-open</c> (<see cref="XdgOpen"/>) takes the URI instead when there is no session bus, when the bus has no
    /// portal or the portal no OpenURI (an error answer: no such service, interface, method or object, or the bus could
    /// not start the portal), and from then on for this connection. Its result is whether it exited with status 0, or
    /// true when it is still running after <see cref="XdgOpen.ExitWait"/> ms; false when it is not on <c>PATH</c>.
    /// </para>
    /// </remarks>
    public Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
    {
        ArgumentNullException.ThrowIfNull(uri);
        RequireUiThread();
        string text = uri.AbsoluteUri;
        LinuxWindow? window = owner as LinuxWindow;
        while (window?.PopupOwner is { } parent)
            window = parent;
        if (OpenDesktopPortal(out _) is { LacksOpenUri: false } portal)
        {
            var request = new PortalUriRequest(portal, this, text);
            request.Start(window);
            return request.Task;
        }
        TaskCompletionSource<bool> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        XdgOpen.Open(this, text, result);
        return result.Task;
    }
}
