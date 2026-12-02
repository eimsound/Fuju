using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// OLE drag and drop for the window: an <c>IDropTarget</c> registered when the core's first drop target mounts, and
/// <c>DoDragDrop</c> for drags the core starts. Nothing of it runs, and OLE is not initialised, before then.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dropping.</b> <see cref="EnableDrop"/> initialises OLE on the UI thread (which must be a single-threaded
/// apartment) and registers an <see cref="OleDropTarget"/>, which is revoked when the window is destroyed
/// (<c>WM_DESTROY</c>). Positions arrive in screen pixels and are passed on in the window's logical pixels. The shell's
/// drop target helper is told about every call, so the drag image of a source that set one (Explorer, this process)
/// shows over the window.
/// </para>
/// <para>
/// <b>Dragging.</b> <see cref="BeginDrag"/> builds an <see cref="OleDataObject"/>, gives the shell's drag source helper
/// the image as a 32-bit premultiplied bitmap, and posts <c>DoDragDrop</c> to the platform's message window, so that the
/// modal drag loop runs from the message loop rather than inside the pointer callback that started it. The loop pumps
/// messages, so frames, posted work and the window's own drop target keep working during the drag. When it returns,
/// the source is told the effect: the one the target chose after <c>DRAGDROP_S_DROP</c>, none after
/// <c>DRAGDROP_S_CANCEL</c>. The capture that OLE takes makes the window report a cancelled press, as it already has
/// on the core's side.
/// </para>
/// <para>
/// The drag threshold is <c>SM_CXDRAG</c> at the window's DPI (4 pixels at 96 DPI by default), in logical pixels.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window : IPlatformDragDrop
{
    private OleDropTarget? _dropTarget;
    private nint _dropWindow;

    /// <summary>Called first when the window is destroyed (<c>WM_DESTROY</c>); set by drag and drop to revoke its target.</summary>
    private Action? _beforeDestroy;

    /// <inheritdoc />
    public float DragThreshold
    {
        get
        {
            nint window = _window;
            if (window == 0)
                return 4;
            uint dpi = User32.GetDpiForWindow(window);
            int pixels = User32.GetSystemMetricsForDpi(Ole.SM_CXDRAG, dpi == 0 ? 96 : dpi);
            return Math.Max(1, pixels) / _scale;
        }
    }

    /// <summary>The registered drop target, for tests.</summary>
    internal OleDropTarget? DropTarget => _dropTarget;

    /// <inheritdoc />
    public void EnableDrop(IDropEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_dropTarget is not null || _window == 0 || _closed)
            return;
        OleThread.EnsureInitialized();
        OleDropTarget target = OleDropTarget.Create(this, events);
        int hr = Ole.RegisterDragDrop(_window, target.Native);
        if (hr < 0)
        {
            Com.Release(target.Native);
            Com.Fail(hr, "RegisterDragDrop");
        }

        // OLE holds its own reference while the window is registered; this one is given back when it is revoked.
        _dropTarget = target;
        _dropWindow = _window;
        _beforeDestroy = RevokeDropTarget;
    }

    private void RevokeDropTarget()
    {
        if (_dropTarget is not { } target)
            return;
        _dropTarget = null;
        Ole.RevokeDragDrop(_dropWindow);
        _dropWindow = 0;
        Com.Release(target.Native);
    }

    /// <inheritdoc />
    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        ArgumentNullException.ThrowIfNull(source);
        OleThread.EnsureInitialized();
        OleDataObject data = OleDataObject.Create(source, _platform);
        void* native = data.Native;
        try
        {
            if (!image.IsEmpty)
                SetDragImage(native, image);
        }
        catch
        {
            Com.Release(native);
            throw;
        }

        nint handle = (nint)native;
        _platform.Post(() => RunDrag(source, (void*)handle));
    }

    /// <summary>Runs the system's modal drag loop and reports how it ended.</summary>
    /// <remarks>
    /// The loop starts from a posted action, so the button may have been released in between (a quick flick). OLE would
    /// then drop at once wherever the pointer is, which with a move would remove the source's data for a drop the user
    /// never made; such a drag ends as cancelled instead, without entering the loop.
    /// </remarks>
    private static void RunDrag(IPlatformDragSource source, void* dataObject)
    {
        if (User32.GetKeyState(Ole.VK_LBUTTON) >= 0)
        {
            Com.Release(dataObject);
            source.Ended(DragEffects.None);
            return;
        }

        uint effect = Ole.DROPEFFECT_NONE;
        int hr;
        try
        {
            hr = Ole.DoDragDrop(dataObject, OleDropSource.Instance, OleThread.ToOle(source.AllowedEffects), &effect);
        }
        finally
        {
            Com.Release(dataObject);
        }

        source.Ended(hr == Ole.DRAGDROP_S_DROP ? OleThread.FromOle(effect) : DragEffects.None);
    }

    /// <summary>Gives the shell's drag source helper the picture, which it stores in the data object.</summary>
    internal static void SetDragImage(void* dataObject, in DragImage image)
    {
        Guid clsid = OleIids.DragDropHelper, iid = OleIids.IDragSourceHelper;
        void* helper = null;
        if (Ole.CoCreateInstance(&clsid, null, Ole.CLSCTX_INPROC_SERVER, &iid, &helper) < 0 || helper == null)
            return; // No helper: the drag works without a picture.
        nint bitmap = OleThread.Bitmap(image);
        try
        {
            if (bitmap == 0)
                return;
            var description = new SHDRAGIMAGE
            {
                Width = image.Size.Width,
                Height = image.Size.Height,
                Offset = new POINT { X = (int)MathF.Round(image.Hotspot.X * image.Scale), Y = (int)MathF.Round(image.Hotspot.Y * image.Scale) },
                Bitmap = bitmap,
                ColorKey = 0xFFFFFFFF, // CLR_NONE: the alpha channel decides.
            };
            int hr = ((delegate* unmanaged[Stdcall]<void*, SHDRAGIMAGE*, void*, int>)Com.Slot(helper, OleSlots.IDragSourceHelper_InitializeFromBitmap))(
                helper, &description, dataObject);
            if (hr >= 0)
                bitmap = 0; // The drag image manager owns it now.
        }
        finally
        {
            if (bitmap != 0)
                Ole.DeleteObject(bitmap);
            Com.Release(helper);
        }
    }
}
