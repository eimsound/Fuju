using Fuju.Platform;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.EndToEnd;

/// <summary>
/// The offscreen window's drag and drop: a real <see cref="OleDropTarget"/> without a window (positions in screen pixels
/// are the window's logical pixels), and drags recorded instead of started, since <c>DoDragDrop</c> needs a person.
/// </summary>
internal sealed unsafe partial class OffscreenWindow : IPlatformDragDrop
{
    public float DragThreshold => 4;

    /// <summary>The OLE drop target the core's first drop target created, which tests call as OLE would.</summary>
    public OleDropTarget? OleTarget { get; private set; }

    public IPlatformDragSource? StartedDrag { get; private set; }

    public DragImage StartedImage { get; private set; }

    public void EnableDrop(IDropEvents events)
    {
        OleThread.EnsureInitialized();
        OleTarget = OleDropTarget.Create(null, null, events);
    }

    public void BeginDrag(IPlatformDragSource source, in DragImage image)
    {
        StartedDrag = source;
        StartedImage = image;
    }

    /// <summary>Gives back the drop target's reference, as revoking it would.</summary>
    public void ReleaseDropTarget()
    {
        if (OleTarget is { } target)
        {
            OleTarget = null;
            Fuju.Windows.Interop.Com.Release(target.Native);
        }
    }
}
