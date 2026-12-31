using System.Numerics;
using Fuju.Styling;
using Fuju.Typography;
using TransformState = Fuju.Graphics.PaintContext.TransformState;

namespace Fuju.Graphics;

/// <summary>
/// The paint target of a window that paints into an <see cref="IPaintSink"/>: sends what nodes paint as the sink's
/// commands, grouped by node, in logical pixels relative to the node being painted and with nothing snapped, and keeps
/// count of what the sink holds (SinkPaintTarget.Images.cs).
/// </summary>
internal sealed partial class SinkPaintTarget : PaintTarget
{
    private readonly IPaintSink _sink;
    private readonly WindowHost? _sinkHost;

    // The origin in logical pixels relative to the node being painted into the sink, summed from the positions below that
    // node only, so that a node sends the same coordinates wherever it is in the window.
    private float _ix;
    private float _iy;
    private ulong _versions = SinkVersions;
    private float _lastScale;
    private bool _lastReducesTransparency;
    private bool _sinkReuse;
    private bool _sinkFrameEnded;
    private SinkEnclosing[] _nodeOrigins = new SinkEnclosing[16]; // What encloses each node being painted into the sink.
    private int _nodeOriginDepth;
    private TransformPair _nodeTransform; // The style transform of the node entered last, sent when it begins; meaningful with _nodeTransforms.
    private bool _nodeTransforms;
    private BorderDasher? _borderDasher;
    private PathBuilder? _borderPath;

    internal SinkPaintTarget(IPaintSink sink, WindowHost? sinkHost = null)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
        _sinkHost = sinkHost;
    }

    internal override bool Supports(EffectShader shader) => _sink.SupportsEffect(shader);

    internal override bool ReadsText => true;

    /// <summary>Paints a tree into the sink. A window's overlays, if any, are painted after the tree, as its last siblings.</summary>
    internal void Paint(Node root, WindowLayers? layers, Size size, float scale, Color clear, bool reuse)
    {
        PaintContext context = Context;
        Scale = scale;
        _x = _y = 0;
        _ix = _iy = 0;
        _clipDepth = 0;
        _layerDepth = 0;
        _nodeOriginDepth = 0;
        PaintedNodes = ReplayedNodes = ReplayedOps = DroppedNodes = PatchedNodes = 0;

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
        var entry = new NodeEntry { Outside = State() };
        _nodeTransforms = false;
        Translate(position.X, position.Y);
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
        var origin = new Point(_ix, _iy);
        if (!_sink.RetainNode(node, origin))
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
        var origin = new Point(_ix, _iy);
        if (_nodeOriginDepth == _nodeOrigins.Length)
            Array.Resize(ref _nodeOrigins, _nodeOrigins.Length * 2);
        ref SinkEnclosing outer = ref _nodeOrigins[_nodeOriginDepth++];
        outer = new SinkEnclosing
        {
            Origin = origin, Node = _sinkNode, Version = _sinkVersion, Held = _sinkHeld, LastVersion = _sinkLastVersion,
        };
        _ix = _iy = 0;
        bool held = BeginSinkNode(node, ref node.PaintRecordRef);
        _sink.BeginNode(node, origin, node.Size, anew || !held);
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
        _ix = outer.Origin.X;
        _iy = outer.Origin.Y;
        _sinkNode = outer.Node;
        _sinkVersion = outer.Version;
        _sinkHeld = outer.Held;
        _sinkLastVersion = outer.LastVersion;
        outer = default;
        _sink.EndNode();
    }

    internal override void LeaveNode(in NodeEntry entry) => PopTransform(in entry.Outside);

    // ---- The origin and transforms ----

    /// <summary>The origin now. Nothing is painted at another scale or snapped, so the rest of the state stays as it starts.</summary>
    private TransformState State() => new(_x, _y, 1, _ix, 0, _iy, 0, false);

    internal override void Translate(float dx, float dy)
    {
        _x += dx;
        _y += dy;
        _ix += dx;
        _iy += dy;
    }

    internal override TransformState PushTransform(in TransformPair transform)
    {
        TransformState saved = State();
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
            map = new PaintTransform(new Point(shown.OffsetX, shown.OffsetY), scale, new Point(transform.Pivot.X + _ix, transform.Pivot.Y + _iy));
            return true;
        }

        if (shown.IsIdentity || !shown.IsInvertible)
            return false;
        map = new PaintTransform(new AffineTransform(shown.M11, shown.M12, shown.M21, shown.M22,
            _ix + shown.OffsetX - (shown.M11 * _ix) - (shown.M21 * _iy),
            _iy + shown.OffsetY - (shown.M12 * _ix) - (shown.M22 * _iy)));
        return true;
    }

    internal override void PopTransform(in TransformState saved)
    {
        _x = saved.X;
        _y = saved.Y;
        _ix = saved.Ix;
        _iy = saved.Iy;
        if (saved.Pushed)
            _sink.PopTransform();
    }

    internal override TransformState PushAlignedVerticalCenter(float logicalHeight, bool subpixel) => State();

    // ---- Drawing ----

    internal override void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii) =>
        _sink.FillQuad(bounds.Offset(_ix, _iy), background, borderColor, borderWidths, cornerRadii);

    internal override void DrawBorder(Rect bounds, Color color, Edges widths, CornerRadii cornerRadii, BorderStyle style)
    {
        BorderDasher dasher = _borderDasher ??= new BorderDasher();
        PathBuilder path = (_borderPath ??= new PathBuilder()).Clear();
        CornerRadii radii = cornerRadii.Clamp(bounds.Width, bounds.Height);
        if (!dasher.Append(path, new Size(bounds.Width, bounds.Height), widths, radii, style, 1, Scale))
        {
            Context.FillQuad(bounds, default, color, widths, cornerRadii);
            return;
        }

        if (path.Commands.IsEmpty)
            return;
        var paintPath = new PaintPath(null, path.Commands, path.Coordinates, FillRule.NonZero, new Point(bounds.X + _ix, bounds.Y + _iy), 1, float.NaN);
        PaintBrush brush = PaintBrush.SolidFill(color);
        _sink.DrawPath(in paintPath, in brush);
    }

    internal override void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow) =>
        _sink.DrawShadow(bounds.Offset(_ix, _iy), cornerRadii, in shadow);

    internal override void DrawUnderline(float x, float y, float width, float thickness, Color color, bool wavy) =>
        _sink.DrawUnderline(new Rect(x + _ix, y + _iy, width, thickness), color, wavy);

    internal override void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, bool colorGlyphs, float opacity,
        ReadOnlySpan<char> text, int textStart, float advance, bool isRightToLeft, FontFeatures? features, in TextStroke stroke, bool stroked)
    {
        if (glyphs.IsEmpty)
            return;
        var run = new PaintGlyphRun(
            glyphs,
            text,
            textStart,
            new Point(baselineOrigin.X + _ix, baselineOrigin.Y + _iy),
            fontSize,
            advance,
            color,
            opacity,
            isRightToLeft,
            colorGlyphs,
            features,
            stroked ? stroke : default);
        _sink.DrawGlyphs(in run);
    }

    internal override void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, in PaintBrush brush, Color first)
    {
        var run = new PaintGlyphRun(glyphs, default, 0, new Point(baselineOrigin.X + _ix, baselineOrigin.Y + _iy), fontSize,
            float.NaN, first, 1, isRightToLeft: false, drawsColorGlyphs: true, brush: brush, hasBrush: true);
        _sink.DrawGlyphs(in run);
    }

    /// <summary>One glyph run per glyph, between a push and a pop of that glyph's transform.</summary>
    internal override void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, ReadOnlySpan<AffineTransform> transforms, float fontSize, Color color)
    {
        PaintContext context = Context;
        for (int i = 0; i < glyphs.Length; i++)
        {
            AffineTransform t = transforms[i];
            if (!float.IsFinite(t.M11 + t.M12 + t.M21 + t.M22 + t.OffsetX + t.OffsetY))
                continue;
            context.DrawGlyphUnderOwnTransform(in glyphs[i], t, fontSize, color);
        }
    }

    internal override void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest)
    {
        if (tint.A <= 0)
            return;
        ObjectDisposedException.ThrowIf(bitmap.IsDisposed, bitmap);
        Rect clippedSource = source.Intersect(new Rect(0, 0, bitmap.Width, bitmap.Height));
        if (clippedSource.IsEmpty)
            return;
        if (_sinkHost is { } host)
            bitmap.DrawnInto(host);
        NoteSinkImage(bitmap);
        _sink.DrawImage(bitmap, clippedSource, bounds.Offset(_ix, _iy), cornerRadii, tint, nearest);
    }

    internal override void DrawPath(PathBuilder path, Point origin, float scale, Color color, in StrokeStyle stroke, bool snap, Rect extent)
    {
        var paintPath = new PaintPath(
            null,
            path.Commands,
            path.Coordinates,
            stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
            new Point(origin.X + _ix, origin.Y + _iy),
            scale,
            float.NaN);
        PaintBrush brush = stroke.Width > 0
            ? PaintBrush.SolidStroke(color, stroke.Width, stroke.Join, stroke.Cap, stroke.MiterLimit, stroke.Dash, stroke.NonScaling)
            : PaintBrush.SolidFill(color);
        _sink.DrawPath(in paintPath, in brush);
    }

    internal override void DrawPath(PathBuilder path, Point origin, float scale, in PaintBrush brush, in StrokeStyle stroke)
    {
        var paintPath = new PaintPath(null, path.Commands, path.Coordinates, stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
            new Point(origin.X + _ix, origin.Y + _iy), scale, float.NaN);
        if (brush.Bitmap is { } bitmap)
        {
            ObjectDisposedException.ThrowIf(bitmap.IsDisposed, bitmap);
            if (_sinkHost is { } host)
                bitmap.DrawnInto(host);
            NoteSinkImage(bitmap);
        }

        _sink.DrawPath(in paintPath, in brush);
    }

    internal override void DrawBlurredPath(PathBuilder path, Point origin, float scale, Color color, float blur, in StrokeStyle stroke)
    {
        var paintPath = new PaintPath(null, path.Commands, path.Coordinates, stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
            new Point(origin.X + _ix, origin.Y + _iy), scale, float.NaN);
        PaintBrush sunk = (stroke.Width > 0
            ? PaintBrush.SolidStroke(color, stroke.Width, stroke.Join, stroke.Cap, stroke.MiterLimit, stroke.Dash, stroke.NonScaling)
            : PaintBrush.SolidFill(color)).Blurred(blur);
        _sink.DrawPath(in paintPath, in sunk);
    }

    internal override void DrawPath(VectorPath path, Point origin, float scale, Color color, in StrokeStyle stroke, float mirrorAxis, bool snap)
    {
        var paintPathOrigin = new Point(origin.X + _ix, origin.Y + _iy);
        if (stroke.Width <= 0 && path.HasLayers)
        {
            for (int i = 0; i < path.LayerCount; i++)
            {
                path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha);
                if (verbs.IsEmpty)
                    continue;
                var layerPath = new PaintPath(null, verbs, coordinates, path.FillRule, paintPathOrigin, scale, mirrorAxis);
                var layerBrush = PaintBrush.SolidFill(color, alpha / 255f);
                _sink.DrawPath(in layerPath, in layerBrush);
            }

            return;
        }

        var paintPath = new PaintPath(
            path,
            path.Commands,
            path.Coordinates,
            stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
            paintPathOrigin,
            scale,
            mirrorAxis);
        PaintBrush brush = stroke.Width > 0
            ? PaintBrush.SolidStroke(color, stroke.Width, stroke.Join, stroke.Cap, stroke.MiterLimit, stroke.Dash, stroke.NonScaling)
            : PaintBrush.SolidFill(color);
        _sink.DrawPath(in paintPath, in brush);
    }

    internal override void DrawColorPath(VectorPath path, ColorPath colors, Point origin, float scale, float alpha, float mirrorAxis, bool snap)
    {
        var paintPathOrigin = new Point(origin.X + _ix, origin.Y + _iy);
        for (int i = 0; i < colors.Shapes.Length; i++)
        {
            ColorPath.ColorShape shape = colors.Shapes[i];
            colors.GetShape(path, i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);
            if (verbs.IsEmpty)
                continue;
            var paintPath = new PaintPath(null, verbs, coordinates, shape.FillRule, paintPathOrigin, scale, mirrorAxis);
            foreach (VectorPaint paint in shape.Paints)
            {
                PaintBrush brush = paint.Kind switch
                {
                    VectorPaint.KindSolid => PaintBrush.SolidFill(paint.SolidColor, paint.Opacity * alpha),
                    VectorPaint.KindLinearGradient => new PaintBrush(
                        PaintBrushKind.LinearGradient, default, paint.Opacity * alpha, paint.Stops,
                        new Point(paint.P0, paint.P1), new Point(paint.P2, paint.P3),
                        default, isStroke: false, 0, default, default, 0),
                    _ => new PaintBrush(
                        PaintBrushKind.RadialGradient, default, paint.Opacity * alpha, paint.Stops,
                        default, default,
                        new AffineTransform(paint.P0, paint.P1, paint.P2, paint.P3, paint.P4, paint.P5),
                        isStroke: false, 0, default, default, 0),
                };
                _sink.DrawPath(in paintPath, in brush);
            }
        }
    }

    /// <summary>Runs the recording's delegate under the transform: the sink receives its commands.</summary>
    internal override void DrawRecording(PaintRecording recording, in AffineTransform transform)
    {
        PaintContext context = Context;
        TransformState saved = context.PushTransform(in transform);
        recording.Paint(context);
        context.PopTransform(in saved);
    }

    internal override void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds) =>
        _sink.PlaceTextField(field, bounds.Offset(_ix, _iy));

    // ---- Clips and layers ----

    internal override bool PushClip(Rect bounds, CornerRadii cornerRadii)
    {
        if (bounds.IsEmpty)
            return false;
        _sink.PushClip(bounds.Offset(_ix, _iy), cornerRadii);
        _clipDepth++;
        return true;
    }

    internal override bool PushClipPath(VectorPath path, Point origin, float scale, float mirrorAxis, bool snap)
    {
        bool layered = path.HasLayers || path.IsColor;
        if (layered && PaintPath.CountLayers(path) == 0)
            return false;
        var paintPath = new PaintPath(
            layered ? null : path,
            path.Commands,
            path.Coordinates,
            path.FillRule,
            new Point(origin.X + _ix, origin.Y + _iy),
            scale,
            mirrorAxis,
            layered ? path : null);
        _sink.PushClip(in paintPath);
        _clipDepth++;
        return true;
    }

    internal override bool PushClipPath(PathBuilder path, Point origin, float scale, bool snap)
    {
        var paintPath = new PaintPath(
            null,
            path.Commands,
            path.Coordinates,
            path.FillRule,
            new Point(origin.X + _ix, origin.Y + _iy),
            scale,
            float.NaN);
        _sink.PushClip(in paintPath);
        _clipDepth++;
        return true;
    }

    internal override bool MarkClipVanished() => false;

    internal override void PopClip()
    {
        _clipDepth--;
        _sink.PopClip();
    }

    internal override void PushLayer(float opacity)
    {
        var layer = new PaintLayer(hasBounds: false, default, default, opacity, default, default);
        _sink.PushLayer(in layer);
        _layerDepth++;
    }

    internal override void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity)
    {
        var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, default, default);
        _sink.PushLayer(in layer);
        _layerDepth++;
    }

    internal override void PushBlendLayer(Rect bounds, CornerRadii cornerRadii, BlendMode mode, float opacity)
    {
        var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, default, default, mode);
        _sink.PushLayer(in layer);
        _layerDepth++;
    }

    internal override void PushOperatorLayer(Rect bounds, CornerRadii cornerRadii, LayerOperator op, float opacity)
    {
        var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, default, default,
            BlendMode.Normal, op);
        _sink.PushLayer(in layer);
        _layerDepth++;
    }

    internal override void PushEffectLayer(Rect bounds, CornerRadii cornerRadii, ReadOnlySpan<EffectPass> passes,
        ReadOnlySpan<Vector4> parameters, float opacity)
    {
        if (passes.IsEmpty || passes.Length > EffectPass.MaxPasses)
            throw new ArgumentException("Effect chains require between 1 and EffectPass.MaxPasses passes.", nameof(passes));
        EffectPass.ValidateChain(passes, parameters);
        var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, passes, parameters);
        _sink.PushLayer(in layer);
        _layerDepth++;
    }

    internal override void PopLayer()
    {
        _layerDepth--;
        _sink.PopLayer();
    }
}
