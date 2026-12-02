using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>
/// Drag and drop for the window (and a popup, which is a window too) through the seat's data device; see
/// <see cref="WaylandDragDrop"/>. Nothing of it exists before the window's first drop target or drag.
/// </summary>
/// <remarks>
/// Wayland has no drag threshold of its own: the desktop's is read through the settings portal (GNOME's mouse
/// <c>drag-threshold</c>, KDE's <c>StartDragDist</c>), else the platform uses <see cref="LinuxDragThreshold.Default"/>.
/// </remarks>
internal sealed unsafe partial class WaylandWindow : IPlatformDragDrop
{
    /// <summary>The core's drop events, once drops are enabled.</summary>
    internal IDropEvents? DropEvents { get; private set; }

    /// <inheritdoc />
    public float DragThreshold => Platform.DesktopDragThreshold ?? LinuxDragThreshold.Default;

    /// <inheritdoc />
    public void EnableDrop(IDropEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (DropEvents is not null || IsClosed)
            return;
        DropEvents = events;
        WaylandDragDrop.For(_display);
    }

    /// <inheritdoc />
    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!IsClosed && WaylandDragDrop.For(_display) is { } dragDrop)
            dragDrop.StartDrag(this, source, image);
        else
            source.Ended(DragEffects.None);
    }
}
