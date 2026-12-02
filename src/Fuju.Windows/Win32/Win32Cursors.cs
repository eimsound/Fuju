using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>The system cursor of each <see cref="CursorShape"/>, loaded once per process.</summary>
/// <remarks>
/// System cursors are shared by every process and never destroyed, so the handles are kept for the
/// process's lifetime. Windows has no system cursor for vertical text, grab, grabbing, copy, link, context
/// menu or zooming; those shapes show the arrow, as the contract asks. Column and row dividers use the
/// left-right and up-down resize cursors, the closest Windows has. <see cref="CursorShape.Hidden"/> is no
/// cursor (a null handle).
/// </remarks>
internal static class Win32Cursors
{
    private static readonly nint[] s_cursors = new nint[(int)CursorShape.Hidden + 1];

    /// <summary>The <c>IDC_*</c> resource of a shape, or zero for <see cref="CursorShape.Hidden"/>.</summary>
    internal static nint Resource(CursorShape shape) => shape switch
    {
        CursorShape.PointingHand => User32.IDC_HAND,
        CursorShape.Text => User32.IDC_IBEAM,
        CursorShape.Crosshair => User32.IDC_CROSS,
        CursorShape.NotAllowed => User32.IDC_NO,
        CursorShape.Help => User32.IDC_HELP,
        CursorShape.Wait => User32.IDC_WAIT,
        CursorShape.Progress => User32.IDC_APPSTARTING,
        CursorShape.Move => User32.IDC_SIZEALL,
        CursorShape.ResizeLeftRight or CursorShape.ResizeColumn => User32.IDC_SIZEWE,
        CursorShape.ResizeUpDown or CursorShape.ResizeRow => User32.IDC_SIZENS,
        CursorShape.ResizeTopLeftBottomRight => User32.IDC_SIZENWSE,
        CursorShape.ResizeTopRightBottomLeft => User32.IDC_SIZENESW,
        CursorShape.Hidden => 0,
        _ => User32.IDC_ARROW,
    };

    /// <summary>The cursor handle of a shape; zero for <see cref="CursorShape.Hidden"/>.</summary>
    internal static nint Get(CursorShape shape)
    {
        int index = (int)shape;
        if ((uint)index >= (uint)s_cursors.Length)
            index = (int)CursorShape.Arrow;
        nint cursor = s_cursors[index];
        if (cursor == 0 && shape != CursorShape.Hidden)
        {
            cursor = User32.LoadCursorW(0, Resource((CursorShape)index));
            s_cursors[index] = cursor;
        }

        return cursor;
    }
}
