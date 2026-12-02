using Fuju.Linux.Portal;

namespace Fuju.Linux.X11;

/// <summary>The window's identifier for the portal's file dialogs.</summary>
internal sealed partial class X11Window
{
    /// <summary><c>x11:</c> and the window's XID in lower-case hex, at once.</summary>
    internal override IDisposable? ExportForPortal(PortalFileDialog dialog)
    {
        dialog.OnParentKnown(IsClosed ? "" : "x11:" + Id.ToString("x", System.Globalization.CultureInfo.InvariantCulture));
        return null;
    }
}
