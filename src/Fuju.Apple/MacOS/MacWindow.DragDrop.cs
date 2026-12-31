using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// AppKit drag and drop for the window: the content view becomes an <c>NSDraggingDestination</c> when the core's first
/// drop target mounts, and drags start as dragging sessions of the view. Nothing of it is set up before then.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dropping.</b> <see cref="EnableDrop"/> adds the dragging destination methods to the view class (once per process)
/// and registers the view for files, promised files, URLs, text and the type every Fuju drag carries; <see cref="AddDropFormats"/>
/// registers custom formats as targets that accept them mount. AppKit masks the source's operations with the
/// modifier keys before the view sees them; generic and move both count as move. The pointer position is
/// <c>draggingLocation</c> in the flipped view's points. A drag started by this process is recognised by its dragging
/// source, a <c>FujuDragSource</c>.
/// </para>
/// <para>
/// <b>Dragging.</b> <see cref="BeginDrag"/> starts <c>beginDraggingSessionWithItems:event:source:</c> from the mouse
/// event being handled, which is the move that took the press past the threshold; the session runs AppKit's own
/// tracking, so the call returns at once and the end arrives later through
/// <c>draggingSession:endedAtPoint:operation:</c>. The image is the rendered node as an <c>NSImage</c>, placed so that the
/// pointer stays where it pressed.
/// </para>
/// <para>
/// macOS has no setting for the drag threshold; the platform uses 4 points, Windows' default <c>SM_CXDRAG</c> at 96 DPI.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow : IPlatformDragDrop
{
    private IDropEvents? _dropEvents;
    private nuint _dragOffered;
    private MacDragData? _dragData;

    /// <inheritdoc />
    public float DragThreshold => 4;

    /// <summary>Whether the window takes drops, for tests.</summary>
    internal bool AcceptsDrops => _dropEvents is not null;

    /// <inheritdoc />
    public void EnableDrop(IDropEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_dropEvents is not null || _closed)
            return;
        MacDesktop.ExtendViewForDrops();
        _dropEvents = events;
        RegisterTypes([MacDesktop.TypeFileUrl, MacDesktop.TypeUrl, MacDesktop.TypeText, MacDesktop.TypeFujuDrag]);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        Msg.Void(_view, MacDesktop.DragSel.RegisterForDraggedTypes, Msg.Id(ObjC.Class("NSFilePromiseReceiver"u8), MacDesktop.DragSel.ReadableDraggedTypes));
    }

    /// <summary>Registers the view for custom formats as targets that accept them appear; registering adds to what is registered.</summary>
    public void AddDropFormats(ReadOnlySpan<DataFormat> formats)
    {
        if (_dropEvents is null || _closed)
            return;
        var types = new string[formats.Length];
        int count = 0;
        foreach (DataFormat format in formats)
        {
            if (format.Kind == DataFormatKind.Custom)
                types[count++] = format.Name!;
        }

        if (count > 0)
            RegisterTypes(types.AsSpan(0, count));
    }

    private void RegisterTypes(ReadOnlySpan<string> types)
    {
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint array = MacDesktop.NewStringArray(types);
        Msg.Void(_view, MacDesktop.DragSel.RegisterForDraggedTypes, array);
        ObjC.Release(array);
    }

    // ---- NSDraggingDestination, called by MacDesktop's view methods ----

    internal nuint OnDraggingEntered(nint info)
    {
        if (_dropEvents is not { } events || _closed)
            return MacDesktop.DragOperationNone;
        nint pasteboard = Msg.Id(info, MacDesktop.DragSel.DraggingPasteboard);
        IPlatformDragSource? local = MacDesktop.SessionOf(Msg.Id(info, MacDesktop.DragSel.DraggingSource))?.Source;
        var data = _dragData = new MacDragData(pasteboard, local);
        _dragOffered = Msg.UInt(info, MacDesktop.DragSel.DraggingSourceOperationMask);
        DragEffects effect = events.DragEnter(data, DragPosition(info), MacDesktop.ToEffects(_dragOffered), CurrentModifiers());
        return MacDesktop.ToOperation(effect, _dragOffered);
    }

    internal nuint OnDraggingUpdated(nint info)
    {
        if (_dropEvents is not { } events || _closed)
            return MacDesktop.DragOperationNone;
        _dragOffered = Msg.UInt(info, MacDesktop.DragSel.DraggingSourceOperationMask);
        return MacDesktop.ToOperation(events.DragOver(DragPosition(info), MacDesktop.ToEffects(_dragOffered), CurrentModifiers()), _dragOffered);
    }

    internal void OnDraggingExited()
    {
        _dragData = null;
        if (_dropEvents is { } events && !_closed)
            events.DragLeave();
    }

    internal bool OnPerformDragOperation(nint info)
    {
        if (_dropEvents is not { } events || _closed)
            return false;
        _dragOffered = Msg.UInt(info, MacDesktop.DragSel.DraggingSourceOperationMask);
        MacDragData? data = _dragData;
        _dragData = null;
        data?.BeginDrop();
        try
        {
            return events.Drop(DragPosition(info), MacDesktop.ToEffects(_dragOffered), CurrentModifiers()) != DragEffects.None;
        }
        finally
        {
            data?.EndDrop();
        }
    }

    private Point DragPosition(nint info)
    {
        CGPoint inWindow = Msg.Point(info, MacDesktop.DragSel.DraggingLocation);
        CGPoint inView = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, inWindow, 0);
        return new Point((float)inView.X, (float)inView.Y);
    }

    private static KeyModifiers CurrentModifiers() => MacKeys.Modifiers(Msg.UInt(ObjC.Class("NSEvent"u8), MacDesktop.DragSel.ModifierFlags));

    // ---- NSDraggingSource ----

    /// <inheritdoc />
    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        ArgumentNullException.ThrowIfNull(source);
        var session = new MacDragSession(source);
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        nint app = Msg.Id(ObjC.Class("NSApplication"u8), AppKit.Sel.SharedApplication);
        nint ev = Msg.Id(app, MacDesktop.DragSel.CurrentEvent);
        if (ev == 0 || _closed)
        {
            session.Abandon();
            return;
        }

        nint[] writers = session.CreateItems();
        nint items = Msg.Id(Msg.Id(ObjC.Class("NSMutableArray"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        nint picture = image.IsEmpty ? 0 : DragPicture(image);
        CGPoint pointer = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, Msg.Point(ev, AppKit.Sel.LocationInWindow), 0);
        for (int i = 0; i < writers.Length; i++)
        {
            nint item = Msg.Id(Msg.Id(ObjC.Class("NSDraggingItem"u8), Foundation.Sel.Alloc), MacDesktop.DragSel.InitWithPasteboardWriter, writers[i]);
            CGRect frame = picture != 0
                ? new CGRect(pointer.X - image.Hotspot.X, pointer.Y - image.Hotspot.Y, image.Size.Width / image.Scale, image.Size.Height / image.Scale)
                : new CGRect(pointer.X, pointer.Y, 1, 1);
            // Only the first item shows the picture; the others (more files) follow it.
            Msg.Void(item, MacDesktop.DragSel.SetDraggingFrameContents, frame, i == 0 ? picture : 0);
            Msg.Void(items, MacDesktop.Sel.AddObject, item);
            ObjC.Release(item);
        }

        nint started = Msg.Id(_view, MacDesktop.DragSel.BeginDraggingSession, items, ev, session.Native);
        ObjC.Release(items);
        ObjC.Release(picture);
        if (started == 0)
            session.Abandon();
    }

    /// <summary>An <c>NSImage</c> of the drag image's pixels (premultiplied RGBA), sized in points; the caller releases it.</summary>
    private static nint DragPicture(in DragImage image)
    {
        nint cgImage = MacImages.CreateImage(image.Pixels, image.Size.Width, image.Size.Height);
        if (cgImage == 0)
            return 0;
        try
        {
            var size = new CGSize(image.Size.Width / image.Scale, image.Size.Height / image.Scale);
            return Msg.Id(Msg.Id(ObjC.Class("NSImage"u8), Foundation.Sel.Alloc), MacDesktop.DragSel.InitWithCGImageSize, cgImage, size);
        }
        finally
        {
            MacImages.CGImageRelease(cgImage);
        }
    }
}
