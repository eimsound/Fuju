namespace Fuju.Graphics;

// Which bitmaps a window's sink holds drawn now (Bitmap.Update asks only those windows for a frame), and whether it holds
// the last painting of a node painted again (IPaintSink.BeginNode is told the node's own commands may have changed if not).
//
// A sink holds what each node painted until the node paints again, its parent paints without it, or a full frame starts
// over; a retained node is not painted, nor anything inside it. Each node painted into a sink keeps the bitmaps it drew
// in that painting (SinkImages; nodes that draw none keep nothing), and paintings are numbered as the scene path numbers
// recordings: a node's record holds the number of its last painting (Version) and that of the painting of what enclosed
// it when it was last painted or retained (ParentVersion; for a node painted outside any node, the frame's number). The
// sink holds a node's painting as long as each link up to the frame still matches, so what the sink holds drawn is
// found when pixels change, from the nodes that drew bitmaps, without any work in a frame. While a frame is painted, the
// same links say whether the sink holds the last painting of each node begun: the node's ParentVersion is the number of
// the last painting of the node painting it (the last frame's, for a node painted outside any node), and that one was
// held. The numbers start far above
// any a scene window reaches and below those of a detached painting, so a node that moves to a scene window never
// matches there what was written here.
internal sealed partial class SinkPaintTarget
{
    /// <summary>The first painting number of a target that paints into a sink, above any a scene window's target reaches.</summary>
    internal const ulong SinkVersions = 1UL << 61;

    private Node? _sinkNode; // The innermost node being painted into the sink.
    private ulong _sinkVersion; // The number of its painting, or of the frame outside any node.
    private ulong _sinkFrameVersion; // The number of the frame being painted, or of the last.
    private bool _sinkLooseImages; // The frame drew a bitmap outside any node.
    private bool _sinkHeld; // Whether the sink holds the last painting of the node being painted (of the last frame, outside any node).
    private ulong _sinkLastVersion; // The number of that painting.
    private Node?[] _imageNodes = []; // The nodes painted into the sink that drew a bitmap (SinkImages.ListedIn is this), or null where one left.
    private int _imageNodeCount;
    private bool _imageNodesStale; // A listed node may draw none now.

    /// <summary>
    /// What encloses a node being painted into a sink: where the enclosing node starts, which painting it is, and whether
    /// the sink holds its last painting, numbered <see cref="LastVersion"/>.
    /// </summary>
    private struct SinkEnclosing
    {
        public Point Origin;
        public Node? Node;
        public ulong Version;
        public bool Held;
        public ulong LastVersion;
        public bool Transformed; // Whether the node began with its style's transform, which ends with it.
    }

    /// <summary>Numbers a frame painted into the sink; a full frame forgets every bitmap the sink held drawn.</summary>
    private void BeginSinkFrame(bool full)
    {
        _sinkHeld = !full;
        _sinkLastVersion = _sinkFrameVersion;
        _sinkFrameVersion = _sinkVersion = ++_versions;
        _sinkNode = null;
        _sinkLooseImages = false;
        if (full)
            ClearSinkImages();
    }

    /// <summary>Drops from the list the nodes that draw no bitmap now.</summary>
    private void EndSinkFrame()
    {
        if (!_imageNodesStale)
            return;
        _imageNodesStale = false;
        int kept = 0;
        for (int i = 0; i < _imageNodeCount; i++)
        {
            if (_imageNodes[i] is not { } node)
                continue; // Unmounted.
            SinkImages images = node.SinkImages!;
            if (!ReferenceEquals(images.ListedIn, this))
                continue; // Listed by another window's target since.
            if (images.Count == 0)
            {
                images.ListedIn = null;
                continue;
            }

            images.ListIndex = kept;
            _imageNodes[kept++] = node;
        }

        Array.Clear(_imageNodes, kept, _imageNodeCount - kept);
        _imageNodeCount = kept;
    }

    /// <summary>
    /// Numbers a node's painting into the sink, which replaces the bitmaps it drew before; whether the sink holds the
    /// node's last painting, which this one replaces.
    /// </summary>
    private bool BeginSinkNode(Node node, ref PaintRecord record)
    {
        System.Diagnostics.Debug.Assert(_sinkNode is null || node.Parent == _sinkNode, "A node is painted into a sink by its parent or as a root.");
        bool held = _sinkHeld && record.Version != 0 && record.ParentVersion == _sinkLastVersion;
        _sinkHeld = held;
        _sinkLastVersion = record.Version;
        record.ParentVersion = _sinkVersion;
        record.Version = _sinkVersion = ++_versions;
        _sinkNode = node;
        if (node.SinkImages is { Count: > 0 } images)
            images.Clear();
        return held;
    }

    /// <summary>Ends a node's painting into the sink: a listed node that drew no bitmap this time leaves the list.</summary>
    private void EndSinkNode()
    {
        if (_sinkNode!.SinkImages is { Count: 0, ListedIn: not null })
            _imageNodesStale = true;
    }

    /// <summary>The node being painted into the sink draws <paramref name="bitmap"/>, which must not be disposed.</summary>
    private void NoteDrawn(Bitmap bitmap)
    {
        ObjectDisposedException.ThrowIf(bitmap.IsDisposed, bitmap);
        if (_sinkHost is { } host)
            bitmap.DrawnInto(host);
        if (_sinkNode is not { } node)
        {
            _sinkLooseImages = true;
            return;
        }

        SinkImages images = node.SinkImagesData;
        images.Add(bitmap);
        if (ReferenceEquals(images.ListedIn, this))
            return;
        images.ListedIn = this;
        if (_imageNodeCount == _imageNodes.Length)
            Array.Resize(ref _imageNodes, Math.Max(4, _imageNodes.Length * 2));
        images.ListIndex = _imageNodeCount;
        _imageNodes[_imageNodeCount++] = node;
    }

    /// <summary>
    /// Whether what the sink holds now draws <paramref name="bitmap"/>: a node that drew it in its last painting is held,
    /// through every node around it, from the last frame. While a frame is painted, or after one that threw, the answer is
    /// yes.
    /// </summary>
    internal override bool Shows(Bitmap bitmap)
    {
        if (!_sinkFrameEnded || _sinkLooseImages)
            return true;
        for (int i = 0; i < _imageNodeCount; i++)
        {
            if (_imageNodes[i] is not { } node)
                continue;
            SinkImages images = node.SinkImages!;
            if (ReferenceEquals(images.ListedIn, this) && images.Contains(bitmap) && IsHeldBySink(node))
                return true;
        }

        return false;
    }

    /// <summary>Whether the sink holds the node's last painting: each painting around it, up to the last frame, holds the one inside.</summary>
    private bool IsHeldBySink(Node node)
    {
        for (Node n = node; ;)
        {
            ulong parentVersion = n.PaintRecordRef.ParentVersion;
            if (parentVersion == _sinkFrameVersion)
                return true;
            if (n.Parent is not { } parent || parent.PaintRecordRef.Version != parentVersion)
                return false;
            n = parent;
        }
    }

    /// <summary>
    /// A node unmounted from the window dropped the bitmaps it drew: it leaves the list now, so that a window that paints
    /// no frame for a while does not keep it; the list closes the gap at the end of the next frame.
    /// </summary>
    internal override void OnImagesReleased(Node node)
    {
        SinkImages images = node.SinkImages!;
        if (!ReferenceEquals(images.ListedIn, this))
            return;
        images.ListedIn = null;
        _imageNodes[images.ListIndex] = null;
        _imageNodesStale = true;
    }

    /// <summary>Forgets every bitmap the sink held drawn: a full frame starts over.</summary>
    private void ClearSinkImages()
    {
        for (int i = 0; i < _imageNodeCount; i++)
        {
            if (_imageNodes[i]?.SinkImages is { } images && ReferenceEquals(images.ListedIn, this))
                images.Clear();
        }

        _imageNodesStale |= _imageNodeCount > 0;
    }

    /// <summary>The window closed: no node is listed here any longer, and none keeps the bitmaps it drew.</summary>
    internal override void ForgetImages()
    {
        for (int i = 0; i < _imageNodeCount; i++)
        {
            if (_imageNodes[i]?.SinkImages is { } images && ReferenceEquals(images.ListedIn, this))
            {
                images.Clear();
                images.ListedIn = null;
            }
        }

        Array.Clear(_imageNodes, 0, _imageNodeCount);
        _imageNodeCount = 0;
        _imageNodesStale = false;
    }
}

/// <summary>
/// The bitmaps a node drew the last time it was painted into a sink, and the target that lists it among the nodes that
/// drew one (see <see cref="SinkPaintTarget.Shows"/>).
/// </summary>
internal sealed class SinkImages
{
    private Bitmap?[] _items = new Bitmap?[2];

    /// <summary>How many bitmaps the node drew.</summary>
    public int Count { get; private set; }

    /// <summary>The target that lists the node, if any.</summary>
    public SinkPaintTarget? ListedIn;

    /// <summary>Where that target lists the node.</summary>
    public int ListIndex;

    /// <summary>Whether the node drew <paramref name="bitmap"/>.</summary>
    public bool Contains(Bitmap bitmap)
    {
        for (int i = 0; i < Count; i++)
        {
            if (ReferenceEquals(_items[i], bitmap))
                return true;
        }

        return false;
    }

    /// <summary>Adds a bitmap the node drew, once.</summary>
    public void Add(Bitmap bitmap)
    {
        if (Contains(bitmap))
            return;
        if (Count == _items.Length)
            Array.Resize(ref _items, _items.Length * 2);
        _items[Count++] = bitmap;
    }

    /// <summary>Forgets every bitmap, so that none is kept alive by the node.</summary>
    public void Clear()
    {
        Array.Clear(_items, 0, Count);
        Count = 0;
    }
}
