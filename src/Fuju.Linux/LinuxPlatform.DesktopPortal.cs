using Fuju.Linux.Portal;

namespace Fuju.Linux;

/// <summary>The desktop portal connection that file dialogs and opening URIs use.</summary>
public sealed partial class LinuxPlatform
{
    // Typed as IDisposable so that Dispose, which every application calls, keeps none of the portal's code.
    private IDisposable? _portal;

    /// <summary>The bus the portal is reached on instead of the session bus, for tests; set before the first use.</summary>
    internal string? PortalBusAddress { get; set; }

    /// <summary>
    /// The portal connection, opened by the first use and again after the bus went away; null where there is no session
    /// bus or it cannot be reached, with <paramref name="problem"/> saying which.
    /// </summary>
    internal DesktopPortal? OpenDesktopPortal(out string? problem)
    {
        problem = null;
        if (_portal is DesktopPortal { IsOpen: true } open)
            return open;
        _portal?.Dispose();
        _portal = null;
        DesktopPortal? portal = DesktopPortal.Open(this, PortalBusAddress, out problem);
        _portal = portal;
        return portal;
    }

    /// <summary>The portal connection for a file dialog (see <see cref="OpenDesktopPortal"/>).</summary>
    /// <exception cref="NotSupportedException">There is no session bus, or it cannot be reached.</exception>
    internal DesktopPortal FileDialogPortal =>
        OpenDesktopPortal(out string? problem) ?? throw new NotSupportedException("File dialogs need the XDG desktop portal, but " + problem);
}
