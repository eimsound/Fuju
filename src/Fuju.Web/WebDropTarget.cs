using Fuju.Input;
using Fuju.Platform;

namespace Fuju.Web;

/// <summary>
/// The page can see the Files type during a drag, but only gets File objects in the drop handler. Each drag
/// keeps its own data so a second drag cannot change the files an asynchronous handler is still reading.
/// </summary>
internal sealed class WebDropTarget(IDropEvents events)
{
    private FileDrag? _drag;

    internal DragEffects Deliver(int phase, Point position, DragEffects allowed, KeyModifiers modifiers, StorageItem[]? files)
    {
        if (phase == 0)
            return events.DragEnter(_drag = new FileDrag(), position, allowed, modifiers);
        if (_drag is not { } drag)
            return DragEffects.None;
        if (phase == 1)
            return events.DragOver(position, allowed, modifiers);

        _drag = null;
        if (phase == 3 && files is { Length: > 0 })
        {
            drag.Files = files;
            return events.Drop(position, allowed, modifiers);
        }

        events.DragLeave();
        return DragEffects.None;
    }

    private sealed class FileDrag : IPlatformDragData
    {
        public StorageItem[]? Files { get; set; }

        public DataFormat[] Formats { get; } = [DataFormat.Files];

        public IPlatformDragSource? LocalSource => null;

        public ValueTask<object?> ReadAsync(DataFormat format, CancellationToken cancellationToken) =>
            cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled<object?>(cancellationToken)
                : ValueTask.FromResult<object?>(format == DataFormat.Files ? Files : null);

        public void Dispose() => Files = null;
    }
}
