using System.Numerics;
using Fuju.Styling;
using Fuju.Typography;
using TransformState = Fuju.Graphics.PaintContext.TransformState;

namespace Fuju.Graphics;

/// <summary>
/// The paint target of a window that paints into an <see cref="IPaintSink"/>: sends each command on as it is, in logical pixels of
/// the node being painted, grouped by node, and keeps count of what the sink holds (SinkPaintTarget.Images.cs).
/// </summary>
internal sealed partial class SinkPaintTarget : PaintTarget
{
    private readonly IPaintSink _sink;
    private readonly WindowHost? _sinkHost;

    private Point _entered; // Where the node entered last is in its parent, until it is retained or begun.
    private ulong _versions = SinkVersions;
    private float _lastScale;
    private bool _lastReducesTransparency;
    private bool _sinkReuse;
    private bool _sinkFrameEnded;
    private SinkEnclosing[] _nodeOrigins = new SinkEnclosing[16]; // What encloses each node being painted into the sink.
    private int _nodeOriginDepth;
    private TransformPair _nodeTransform; // The style transform of the node entered last, sent when it begins; meaningful with _nodeTransforms.
    private bool _nodeTransforms;

    internal SinkPaintTarget(IPaintSink sink, WindowHost? sinkHost = null)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
        _sinkHost = sinkHost;
        ReadsAnew = true;
    }

    internal override bool Supports(EffectShader shader) => _sink.SupportsEffect(shader);

    internal override bool ReadsText => true;

    internal override bool PlacesTextFields => true;

    /// <summary>Paints a tree into the sink. A window's overlays, if any, are painted after the tree, as its last siblings.</summary>
    internal void Paint(PaintContext context, Node root, WindowLayers? layers, Size size, float scale, Color clear, bool reuse)
    {
        Scale = scale;
        context.BeginFrame();
        _x = _y = 0;
        _clipDepth = 0;
        _layerDepth = 0;
        _nodeOriginDepth = 0;
        PaintedNodes = ReplayedNodes = 0;

        bool reducesTransparency = context.ReducesTransparency;
        // A frame that did not end (painting threw) left the sink with part of a frame, and the nodes it reached with
        // their dirty flags cleared: the next frame paints everything.
        bool effectiveReuse = reuse && _sinkFrameEnded && scale == _lastScale && reducesTransparency == _lastReducesTransparency;
        _sinkReuse = effectiveReuse;
        _sinkFrameEnded = false;
        BeginSinkFrame(full: !effectiveReuse);
        _sink.BeginFrame(new PaintFrame(size, scale, clear, !effectiveReuse));
        try
        {
            root.PaintTree(context);
            layers?.Paint(context);
            _sinkHost?.OnAfterSinkPaint();
            _sink.EndFrame();
            _sinkFrameEnded = true;
            EndSinkFrame();
        }
        finally
        {
            _sinkReuse = false;
            Array.Clear(_nodeOrigins, 0, _nodeOriginDepth);
            _sinkNode = null;
            _nodeOriginDepth = 0;
            _clipDepth = 0;
            _layerDepth = 0;
        }

        _lastScale = scale;
        _lastReducesTransparency = reducesTransparency;
    }

    // ---- Nodes ----

    internal override NodeEntry EnterNode(Node node, Point position)
    {
        var entry = new NodeEntry { Outside = CurrentTransform() };
        _nodeTransforms = false;
        _x += position.X;
        _y += position.Y;
        _entered = position;
        return entry;
    }

    /// <summary>
    /// The transform is part of the node's own commands, the first of them (<see cref="BeginNode"/>), so that a retained
    /// node keeps it and its parent's commands do not change with it.
    /// </summary>
    internal override void TransformNode(ref NodeEntry entry, in TransformPair transform)
    {
        _nodeTransform = transform;
        _nodeTransforms = true;
    }

    internal override bool RetainNode(Node node)
    {
        if (!_sinkReuse)
            return false;
        ref PaintRecord record = ref node.PaintRecordRef;
        if (!_sink.RetainNode(node, _entered))
        {
            record.Version = 0; // Not held: it is begun next as new to the sink, and so is everything inside it.
            return false;
        }

        record.ParentVersion = _sinkVersion; // Held by what encloses it now, with everything it held.
        ReplayedNodes++;
        return true;
    }

    internal override void BeginNode(Node node, bool anew)
    {
        if (_nodeOriginDepth == _nodeOrigins.Length)
            Array.Resize(ref _nodeOrigins, _nodeOrigins.Length * 2);
        ref SinkEnclosing outer = ref _nodeOrigins[_nodeOriginDepth++];
        outer = new SinkEnclosing
        {
            Node = _sinkNode, Version = _sinkVersion, Held = _sinkHeld, LastVersion = _sinkLastVersion,
        };
        bool held = BeginSinkNode(node, ref node.PaintRecordRef);
        _sink.BeginNode(node, _entered, node.Size, anew || !held);
        PaintedNodes++;
        if (_nodeTransforms && TryMap(in _nodeTransform, out PaintTransform shown))
        {
            outer.Transformed = true;
            _sink.PushTransform(in shown);
        }
    }

    internal override void EndNode()
    {
        ref SinkEnclosing outer = ref _nodeOrigins[--_nodeOriginDepth];
        if (outer.Transformed)
            _sink.PopTransform();
        EndSinkNode();
        _sinkNode = outer.Node;
        _sinkVersion = outer.Version;
        _sinkHeld = outer.Held;
        _sinkLastVersion = outer.LastVersion;
        outer = default;
        _sink.EndNode();
    }

    internal override void LeaveNode(in NodeEntry entry) => PopTransform(in entry.Outside);

    // ---- Transforms ----

    /// <summary>Where the node is. Nothing is painted at another scale, so the rest of the state stays as it starts.</summary>
    internal override TransformState CurrentTransform() => new(_x, _y, 1, 0, 0);

    internal override TransformState PushTransform(in TransformPair transform)
    {
        TransformState saved = CurrentTransform();
        if (!TryMap(in transform, out PaintTransform shown))
            return saved;
        _sink.PushTransform(in shown);
        return saved.With(default, default);
    }

    /// <summary>What a transform shows, as a map of the node's coordinates; false for one that changes nothing, or cannot be shown.</summary>
    private bool TryMap(in TransformPair transform, out PaintTransform map)
    {
        AffineTransform shown = transform.Shown;
        map = default;
        if (transform.IsScaleTranslate)
        {
            float scale = shown.M11;
            if (shown.OffsetX == 0 && shown.OffsetY == 0 && scale == 1 || !transform.IsSettled && !(float.IsFinite(scale) && scale > 0))
                return false;
            map = new PaintTransform(new Point(shown.OffsetX, shown.OffsetY), scale, transform.Pivot);
            return true;
        }

        if (shown.IsIdentity || !shown.IsInvertible)
            return false;
        Point pivot = transform.Pivot;
        map = new PaintTransform(new AffineTransform(shown.M11, shown.M12, shown.M21, shown.M22,
            pivot.X + shown.OffsetX - (shown.M11 * pivot.X) - (shown.M21 * pivot.Y),
            pivot.Y + shown.OffsetY - (shown.M12 * pivot.X) - (shown.M22 * pivot.Y)));
        return true;
    }

    internal override void PopTransform(in TransformState saved)
    {
        _x = saved.X;
        _y = saved.Y;
        if (saved.Pushed)
            _sink.PopTransform();
    }

    // ---- Drawing ----

    internal override void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii) =>
        _sink.FillQuad(bounds, background, borderColor, borderWidths, cornerRadii);

    internal override void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow) =>
        _sink.DrawShadow(bounds, cornerRadii, in shadow);

    internal override void DrawUnderline(Rect bounds, Color color, bool wavy) =>
        _sink.DrawUnderline(bounds, color, wavy);

    internal override void DrawGlyphs(in PaintGlyphRun run) => _sink.DrawGlyphs(in run);

    internal override bool TryDrawGradientGlyphs(in PaintGlyphRun run)
    {
        _sink.DrawGlyphs(in run);
        return true;
    }

    internal override void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest)
    {
        ObjectDisposedException.ThrowIf(bitmap.IsDisposed, bitmap);
        Rect clippedSource = source.Intersect(new Rect(0, 0, bitmap.Width, bitmap.Height));
        if (clippedSource.IsEmpty)
            return;
        NoteDrawn(bitmap);
        _sink.DrawImage(bitmap, clippedSource, bounds, cornerRadii, tint, nearest);
    }

    internal override void DrawPath(in PaintPath path, in PaintBrush brush) => _sink.DrawPath(in path, in brush);

    internal override void DrawPaintedPath(in PaintPath path, in PaintBrush brush)
    {
        if (brush.Bitmap is { } bitmap)
            NoteDrawn(bitmap);
        DrawPath(in path, in brush);
    }

    internal override void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds) =>
        _sink.PlaceTextField(field, bounds);

    // ---- Clips and layers ----

    internal override bool PushClip(Rect bounds, CornerRadii cornerRadii)
    {
        if (bounds.IsEmpty)
            return false;
        _sink.PushClip(bounds, cornerRadii);
        _clipDepth++;
        return true;
    }

    internal override bool PushClip(in PaintPath path)
    {
        _sink.PushClip(in path);
        _clipDepth++;
        return true;
    }

    internal override void PopClip()
    {
        _clipDepth--;
        _sink.PopClip();
    }

    internal override void PushLayer(in PaintLayer layer)
    {
        _sink.PushLayer(in layer);
        _layerDepth++;
    }

    internal override bool TryPushBlendLayer(in PaintLayer layer)
    {
        PushLayer(in layer);
        return true;
    }

    internal override bool TryPushOperatorLayer(in PaintLayer layer)
    {
        PushLayer(in layer);
        return true;
    }

    internal override void PopLayer()
    {
        _layerDepth--;
        _sink.PopLayer();
    }
}
