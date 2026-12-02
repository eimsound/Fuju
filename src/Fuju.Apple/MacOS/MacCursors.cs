using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>The system <c>NSCursor</c> for each <see cref="CursorShape"/>.</summary>
/// <remarks>
/// AppKit has no public cursor for <see cref="CursorShape.Help"/>, <see cref="CursorShape.Wait"/>,
/// <see cref="CursorShape.Progress"/> or <see cref="CursorShape.Move"/> (the system draws its own busy
/// cursor when an application stops responding); those show the arrow. Resize cursors use the macOS 15
/// frame and divider cursors rather than the deprecated <c>resizeLeftRightCursor</c> family.
/// <see cref="CursorShape.Hidden"/> has no cursor object; the window hides the cursor instead.
/// </remarks>
internal static class MacCursors
{
    private static nint s_class;

    /// <summary>The cursor object for a shape: an autoreleased or shared <c>NSCursor</c>.</summary>
    internal static nint Get(CursorShape shape)
    {
        if (s_class == 0)
            s_class = ObjC.Class("NSCursor"u8);
        nint cls = s_class;
        return shape switch
        {
            CursorShape.PointingHand => Msg.Id(cls, AppKit.Sel.PointingHandCursor),
            CursorShape.Text => Msg.Id(cls, AppKit.Sel.IBeamCursor),
            CursorShape.VerticalText => Msg.Id(cls, AppKit.Sel.IBeamCursorForVerticalLayout),
            CursorShape.Crosshair => Msg.Id(cls, AppKit.Sel.CrosshairCursor),
            CursorShape.Grab => Msg.Id(cls, AppKit.Sel.OpenHandCursor),
            CursorShape.Grabbing => Msg.Id(cls, AppKit.Sel.ClosedHandCursor),
            CursorShape.NotAllowed => Msg.Id(cls, AppKit.Sel.OperationNotAllowedCursor),
            CursorShape.Copy => Msg.Id(cls, AppKit.Sel.DragCopyCursor),
            CursorShape.Link => Msg.Id(cls, AppKit.Sel.DragLinkCursor),
            CursorShape.ContextMenu => Msg.Id(cls, AppKit.Sel.ContextualMenuCursor),
            CursorShape.ResizeLeftRight => FrameResize(AppKit.FrameResizeLeft),
            CursorShape.ResizeUpDown => FrameResize(AppKit.FrameResizeTop),
            CursorShape.ResizeTopLeftBottomRight => FrameResize(AppKit.FrameResizeTop | AppKit.FrameResizeLeft),
            CursorShape.ResizeTopRightBottomLeft => FrameResize(AppKit.FrameResizeTop | AppKit.FrameResizeRight),
            CursorShape.ResizeColumn => Msg.Id(cls, AppKit.Sel.ColumnResizeCursor),
            CursorShape.ResizeRow => Msg.Id(cls, AppKit.Sel.RowResizeCursor),
            CursorShape.ZoomIn => Msg.Id(cls, AppKit.Sel.ZoomInCursor),
            CursorShape.ZoomOut => Msg.Id(cls, AppKit.Sel.ZoomOutCursor),
            _ => Msg.Id(cls, AppKit.Sel.ArrowCursor),
        };
    }

    private static nint FrameResize(nuint position) =>
        Msg.Id(s_class, AppKit.Sel.FrameResizeCursorFromPositionInDirections, position, AppKit.FrameResizeDirectionsAll);
}
