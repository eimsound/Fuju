using Fuju.Platform;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>The offscreen window's drag and drop: drags are recorded instead of started, since a session follows the mouse.</summary>
internal sealed partial class OffscreenWindow : IPlatformDragDrop
{
    public float DragThreshold => 4;

    public IDropEvents? DropEvents { get; private set; }

    public IPlatformDragSource? StartedDrag { get; private set; }

    public DragImage StartedImage { get; private set; }

    public void EnableDrop(IDropEvents events) => DropEvents = events;

    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        StartedDrag = source;
        StartedImage = image;
    }
}
