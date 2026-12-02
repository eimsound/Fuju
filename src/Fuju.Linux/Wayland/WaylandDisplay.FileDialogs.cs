using Fuju.Linux.Wayland.Protocols;

namespace Fuju.Linux.Wayland;

/// <summary>xdg-foreign v2's exporter, for the parents of the portal's file dialogs.</summary>
internal sealed unsafe partial class WaylandDisplay
{
    // The highest version of zxdg_exporter_v2 this code handles.
    private const uint ExporterVersion = 1;

    private uint _exporterName;
    private uint _exporterOffered;
    private nint _exporter;

    /// <summary>The <c>zxdg_exporter_v2</c>, bound on first use; 0 where the compositor offers none.</summary>
    internal nint Exporter
    {
        get
        {
            if (_exporter == 0 && _exporterName != 0 && !_disposed)
                Bind(_exporterName, ZxdgExporterV2.Interface, _exporterOffered, ExporterVersion, out _exporter);
            return _exporter;
        }
    }
}
