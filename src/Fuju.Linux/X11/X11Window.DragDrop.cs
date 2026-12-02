using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>
/// XDND for the window (and a popup, which is a window too); see <see cref="X11DragDrop"/>. Nothing of it exists before
/// the window's first drop target, drag or threshold query.
/// </summary>
internal sealed unsafe partial class X11Window : IPlatformDragDrop
{
    /// <summary>The core's drop events, once drops are enabled.</summary>
    internal IDropEvents? DropEvents { get; private set; }

    /// <inheritdoc />
    /// <remarks>XSETTINGS' <c>Net/DndDragThreshold</c>, else <see cref="LinuxDragThreshold.Default"/>.</remarks>
    public float DragThreshold => X11DragDrop.For(_display)?.DragThreshold ?? LinuxDragThreshold.Default;

    /// <inheritdoc />
    public void EnableDrop(IDropEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (DropEvents is not null || IsClosed || _id == 0)
            return;
        DropEvents = events;
        X11DragDrop.For(_display)?.MakeAware(_id);
    }

    /// <inheritdoc />
    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!IsClosed && X11DragDrop.For(_display) is { } dragDrop)
            dragDrop.StartDrag(this, source, image);
        else
            source.Ended(DragEffects.None);
    }
}
