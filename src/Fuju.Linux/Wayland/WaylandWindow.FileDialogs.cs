using System.Runtime.InteropServices;
using Fuju.Linux.Portal;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;

namespace Fuju.Linux.Wayland;

/// <summary>The window's identifier for the portal's requests (file dialogs, opening a URI): an xdg-foreign v2 export of its toplevel.</summary>
internal sealed unsafe partial class WaylandWindow
{
    /// <summary>
    /// Exports the toplevel (<c>zxdg_exporter_v2.export_toplevel</c>) and passes <c>wayland:</c> and the handle the
    /// compositor answers with; a <c>wl_display.sync</c> sent after the export bounds the wait, so a compositor that
    /// answers it without a handle gives an empty identifier. Empty at once where there is no exporter. The export lives
    /// until the request ends: the handle is valid only as long.
    /// </summary>
    internal override IDisposable? ExportForPortal(PortalRequest request)
    {
        nint exporter = _display.Exporter;
        if (exporter == 0 || ContentSurface == 0 || Toplevel == 0)
        {
            request.OnParentKnown("");
            return null;
        }
        var export = new ToplevelExport(this, request);
        export.Begin(exporter, ContentSurface, _display);
        return export;
    }

    /// <summary>One export of the window's toplevel while a request is in flight, and the sync that bounds the wait for its handle.</summary>
    private sealed class ToplevelExport(WaylandWindow window, PortalRequest request) : WaylandListener(window.Platform), IDisposable
    {
        private nint _exported;
        private nint _sync;
        private bool _answered;

        public void Begin(nint exporter, nint surface, WaylandDisplay display)
        {
            _exported = ZxdgExporterV2.ExportToplevel(exporter, surface);
            Listen(_exported);
            _sync = WlDisplay.Sync(display.Display);
            Listen(_sync);
            display.Flush();
        }

        protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
        {
            if (proxy == _exported && opcode == ZxdgExportedV2.Events.Handle)
            {
                Answer("wayland:" + Marshal.PtrToStringUTF8((nint)args[0].S));
            }
            else if (proxy == _sync && opcode == WlCallback.Events.Done)
            {
                WaylandClient.ProxyDestroy(_sync);
                _sync = 0;
                Answer("");
            }
        }

        private void Answer(string identifier)
        {
            if (_answered)
                return;
            _answered = true;
            request.OnParentKnown(identifier);
        }

        public void Dispose()
        {
            _answered = true;
            if (_sync != 0)
            {
                WaylandClient.ProxyDestroy(_sync);
                _sync = 0;
            }
            if (_exported != 0)
            {
                ZxdgExportedV2.Destroy(_exported);
                _exported = 0;
            }
            ReleaseHandle();
        }
    }
}
