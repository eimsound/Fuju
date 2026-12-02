using Fuju.Linux.Portal;

namespace Fuju.Linux;

/// <summary>The desktop portal connection that file dialogs use.</summary>
public sealed partial class LinuxPlatform
{
    // Typed as IDisposable so that Dispose, which every application calls, keeps none of the portal's code.
    private IDisposable? _portal;

    /// <summary>The bus file dialogs reach the portal on instead of the session bus, for tests; set before the first dialog.</summary>
    internal string? PortalBusAddress { get; set; }

    /// <summary>The portal connection, opened by the first dialog and again after the bus went away.</summary>
    /// <exception cref="NotSupportedException">There is no session bus, or it cannot be reached.</exception>
    internal DesktopPortal FileDialogPortal
    {
        get
        {
            if (_portal is DesktopPortal { IsOpen: true } open)
                return open;
            _portal?.Dispose();
            _portal = null;
            DesktopPortal portal = DesktopPortal.Open(this, PortalBusAddress);
            _portal = portal;
            return portal;
        }
    }
}
