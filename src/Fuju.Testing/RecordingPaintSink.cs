using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Fuju.Graphics;
using Fuju.Typography;

namespace Fuju.Testing;

/// <summary>A paint sink that keeps what each node painted, for tests of a window that paints into a sink.</summary>
/// <remarks>
/// It checks what the core promises: a node begun with <c>contentChanged</c> <see langword="false"/> is one it holds, and
/// sends its own part again unchanged (see <see cref="IPaintSink.BeginNode"/>); <see cref="BeginNode"/> or
/// <see cref="EndNode"/> throws <see cref="InvalidOperationException"/> if not.
/// </remarks>
public sealed class RecordingPaintSink : IPaintSink
{
    private readonly Dictionary<Node, NodeEntry> _entries = [];
    private readonly List<NodeEntry> _stack = [];
    private readonly NodeEntry _root = new(null!);
    private int _frameId;

    /// <summary>The largest image dimension reported to callers (<see cref="IPaintSink.MaxImageSize"/>); defaults to 8192.</summary>
    public int MaxImageSize { get; set; } = 8192;

    /// <summary>How many frames have ended on this sink.</summary>
    public int FrameCount { get; private set; }

    /// <summary>How many frames began with <see cref="PaintFrame.IsFull"/> equal to <see langword="true"/>.</summary>
    public int FullFrameCount { get; private set; }

    /// <summary>How many <see cref="BeginNode"/> calls ran in the latest frame.</summary>
    public int PaintedNodeCount { get; private set; }

    /// <summary>How many <see cref="RetainNode"/> calls kept an existing node in the latest frame.</summary>
    public int RetainedNodeCount { get; private set; }

    /// <summary>
    /// How many images held from earlier frames the latest frame found with new pixels (a changed
    /// <see cref="Bitmap.Version"/>), which a sink shows again without the node that drew them being sent.
    /// </summary>
    public int RefreshedImageCount { get; private set; }

    /// <summary>Metadata of the latest frame.</summary>
    public PaintFrame LastFrame { get; private set; }

    /// <summary>Whether the sink currently holds retained content for <paramref name="node"/>.</summary>
    public bool Holds(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _entries.TryGetValue(node, out NodeEntry? entry) && entry.Alive;
    }

    /// <summary>
    /// The <c>contentChanged</c> the node was last begun with (<see cref="IPaintSink.BeginNode"/>): <see langword="false"/>
    /// if it was last painted only because something inside it changed.
    /// </summary>
    public bool ContentChanged(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!_entries.TryGetValue(node, out NodeEntry? entry) || !entry.Alive)
            throw new InvalidOperationException("The sink does not hold this node.");
        return entry.ContentChanged;
    }

    /// <summary>Returns a canonical indented text dump of all held nodes and commands in paint order.</summary>
    public string Describe()
    {
        var sb = new StringBuilder();
        sb.Append("Frame ")
          .Append(FormatSize(LastFrame.Size))
          .Append(" scale=").Append(Fmt(LastFrame.Scale))
          .Append(" clear=").Append(FormatColor(LastFrame.Clear))
          .Append('\n');
        WriteCommands(sb, _root.Commands, 0);
        return sb.ToString();
    }

    /// <summary>Returns a canonical indented text dump of <paramref name="node"/> and its held subtree.</summary>
    public string Describe(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!_entries.TryGetValue(node, out NodeEntry? entry) || !entry.Alive)
            throw new InvalidOperationException("The sink does not hold this node.");
        var sb = new StringBuilder();
        WriteEntry(sb, entry, 0);
        return sb.ToString();
    }

    /// <summary>Returns the <see cref="PaintGlyphRun.Text"/> strings of each glyph run painted directly by <paramref name="node"/>.</summary>
    public IReadOnlyList<string> TextOf(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!_entries.TryGetValue(node, out NodeEntry? entry) || !entry.Alive)
            throw new InvalidOperationException("The sink does not hold this node.");
        var result = new List<string>();
        for (int i = 0; i < entry.Commands.Count; i++)
        {
            Command cmd = entry.Commands[i];
            if (cmd.Kind == CommandKind.DrawGlyphs)
                result.Add(cmd.Text ?? string.Empty);
        }

        return result;
    }

    /// <inheritdoc/>
    public void BeginFrame(in PaintFrame frame)
    {
        _frameId++;
        PaintedNodeCount = 0;
        RetainedNodeCount = 0;
        LastFrame = frame;
        if (frame.IsFull)
        {
            FullFrameCount++;
            foreach (NodeEntry entry in _entries.Values)
            {
                entry.Alive = false;
                entry.Children.Clear();
                entry.PrevChildren.Clear();
                entry.Commands.Clear();
                entry.PrevCommands.Clear();
                entry.Checked = false;
            }

            ResetRootOnFull();
        }
        else
        {
            (_root.PrevChildren, _root.Children) = (_root.Children, _root.PrevChildren);
            _root.Children.Clear();
            _root.Commands.Clear();
        }

        _stack.Clear();
    }

    private void ResetRootOnFull()
    {
        _root.Children.Clear();
        _root.PrevChildren.Clear();
        _root.Commands.Clear();
    }

    /// <inheritdoc/>
    public void EndFrame()
    {
        for (int i = 0; i < _root.PrevChildren.Count; i++)
        {
            NodeEntry prev = _root.PrevChildren[i];
            if (prev.VisitedFrame != _frameId)
                RemoveSubtree(prev);
        }

        _root.PrevChildren.Clear();
        _stack.Clear();
        RefreshedImageCount = 0;
        RefreshImages(_root.Commands);
        FrameCount++;
    }

    /// <inheritdoc/>
    public void BeginNode(Node node, Point origin, Size size, bool contentChanged)
    {
        ArgumentNullException.ThrowIfNull(node);
        PaintedNodeCount++;
        if (!_entries.TryGetValue(node, out NodeEntry? entry))
        {
            entry = new NodeEntry(node);
            _entries.Add(node, entry);
        }

        // What it held is kept until the node ends, to check against what comes now if nothing of its own changed.
        entry.Checked = !contentChanged;
        if (entry.Checked && !entry.Alive)
            throw Unchanged(node, "but the sink does not hold it: the core must send a node the sink does not hold as changed.");
        if (entry.Checked && size != entry.Size)
            throw Unchanged(node, $"at {FormatSize(size)}, but the sink holds it at {FormatSize(entry.Size)}." + ReadsHint);
        entry.ContentChanged = contentChanged;
        entry.Alive = true;
        entry.VisitedFrame = _frameId;
        entry.Origin = origin;
        entry.Size = size;
        (entry.PrevChildren, entry.Children) = (entry.Children, entry.PrevChildren);
        entry.Children.Clear();
        (entry.PrevCommands, entry.Commands) = (entry.Commands, entry.PrevCommands);
        entry.Commands.Clear();
        AddToCurrentParent(entry);
        _stack.Add(entry);
    }

    /// <inheritdoc/>
    public void EndNode()
    {
        if (_stack.Count == 0)
            throw new InvalidOperationException("No node is open.");
        int top = _stack.Count - 1;
        NodeEntry entry = _stack[top];
        _stack.RemoveAt(top);
        if (entry.Checked && !SameOwnCommands(entry.PrevCommands, entry.Commands))
        {
            var held = new StringBuilder();
            WriteCommands(held, entry.PrevCommands, 1, shallow: true);
            var sent = new StringBuilder();
            WriteCommands(sent, entry.Commands, 1, shallow: true);
            throw Unchanged(entry.Node, "but its own commands differ from those the sink held." + ReadsHint +
                "\nHeld:\n" + held + "Sent:\n" + sent);
        }
        entry.Checked = false;
        entry.PrevCommands.Clear();
        for (int i = 0; i < entry.PrevChildren.Count; i++)
        {
            NodeEntry prev = entry.PrevChildren[i];
            if (prev.VisitedFrame != _frameId)
                RemoveSubtree(prev);
        }

        entry.PrevChildren.Clear();
    }

    private const string ReadsHint =
        " A node whose paint reads something that is not its own state (a descendant's or another node's place, size or" +
        " state) must invalidate its own paint (InvalidatePaint) when what it reads changes.";

    /// <summary>The error for a node begun as unchanged that is not: its type and where it is in the tree.</summary>
    private static InvalidOperationException Unchanged(Node node, string why)
    {
        var path = new StringBuilder();
        for (Node? n = node; n is not null; n = n.Parent)
        {
            int index = n.Parent?.IndexOfChild(n) ?? -1;
            string step = index >= 0
                ? n.GetType().Name + "[" + index.ToString(CultureInfo.InvariantCulture) + "]"
                : n.GetType().Name;
            path.Insert(0, path.Length == 0 ? step : step + " > ");
        }

        Rect bounds = node.BoundsInWindow;
        return new InvalidOperationException(
            $"{node.GetType().Name} at {path} (bounds {Fmt(bounds.X)},{Fmt(bounds.Y)} {Fmt(bounds.Width)}x{Fmt(bounds.Height)} in the window) " +
            $"was begun with contentChanged false, {why}");
    }

    /// <inheritdoc/>
    public bool RetainNode(Node node, Point origin)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!_entries.TryGetValue(node, out NodeEntry? entry) || !entry.Alive)
            return false;

        entry.VisitedFrame = _frameId;
        entry.Origin = origin;
        AddToCurrentParent(entry);
        RetainedNodeCount++;
        return true;
    }

    /// <inheritdoc/>
    public void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.FillQuad,
            RectA = bounds,
            ColorA = background,
            ColorB = borderColor,
            Edges = borderWidths,
            Radii = cornerRadii,
        });
    }

    /// <inheritdoc/>
    public void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.DrawShadow,
            RectA = bounds,
            Radii = cornerRadii,
            Shadow = shadow,
        });
    }

    /// <inheritdoc/>
    public void DrawUnderline(Rect bounds, Color color, bool wavy)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.DrawUnderline,
            RectA = bounds,
            ColorA = color,
            Flag = wavy,
        });
    }

    /// <inheritdoc/>
    public void DrawGlyphs(in PaintGlyphRun run)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.DrawGlyphs,
            Point = run.BaselineOrigin,
            FloatA = run.FontSize,
            FloatB = run.Advance,
            FloatC = run.Opacity,
            ColorA = run.Color,
            Flag = run.IsRightToLeft,
            FlagB = run.DrawsColorGlyphs,
            IntA = run.Glyphs.Length,
            IntB = run.TextStart,
            Text = run.Text.IsEmpty ? string.Empty : new string(run.Text),
            Features = run.Features,
            Stroke = run.Stroke,
            ByteB = run.HasBrush ? (byte)((int)run.Brush.Kind + 1) : (byte)0, // 0 for none
            IntC = run.HasBrush ? run.Brush.Stops.Length : 0,
            Hash = HashGlyphs(run.Glyphs),
        });
    }

    /// <inheritdoc/>
    public void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.DrawImage,
            RectA = source,
            RectB = bounds,
            Radii = cornerRadii,
            ColorA = tint,
            Flag = nearest,
            IntA = bitmap.Width,
            IntB = bitmap.Height,
            IntC = bitmap.Version,
            Bitmap = bitmap,
        });
    }

    /// <inheritdoc/>
    public void DrawPath(in PaintPath path, in PaintBrush brush)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.DrawPath,
            Point = path.Origin,
            FloatA = path.Scale,
            FloatB = path.MirrorAxis,
            FloatC = brush.StrokeWidth,
            FloatD = brush.Opacity,
            PointB = brush.FocalPoint,
            FloatE = brush.Kind == PaintBrushKind.SweepGradient ? brush.StartAngle : brush.FocalRadius,
            FloatF = brush.EndAngle,
            ColorA = brush.Color,
            Flag = brush.IsStroke,
            FlagB = brush.IsNonScaling,
            IntA = path.Commands.Length,
            IntB = path.Coordinates.Length,
            IntC = brush.Stops.Length,
            ByteA = (byte)path.FillRule,
            ByteB = (byte)brush.Kind,
            ByteC = (byte)brush.StrokeJoin,
            ByteD = (byte)brush.StrokeCap,
            Hash = HashPath(path, brush),
            Dash = brush.Dash,
            Texture = brush.Texture.Value,
            Bitmap = brush.Bitmap,
            Blur = brush.Blur,
            RectA = brush.ImageSource,
            Matrix = brush.ImageTransform,
            Wrap = (byte)((int)brush.WrapX | ((int)brush.WrapY << 2) | (brush.Nearest ? 16 : 0) | (brush.StraightAlpha ? 32 : 0)),
        });
    }

    /// <inheritdoc/>
    public void PushClip(Rect bounds, CornerRadii cornerRadii)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.PushClip,
            RectA = bounds,
            Radii = cornerRadii,
        });
    }

    /// <inheritdoc/>
    public void PushClip(in PaintPath path)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.PushClipPath,
            Point = path.Origin,
            FloatA = path.Scale,
            FloatB = path.MirrorAxis,
            IntA = path.Commands.Length,
            IntB = path.Coordinates.Length,
            IntC = path.LayerCount,
            ByteA = (byte)path.FillRule,
            Hash = HashClipPath(in path),
        });
    }

    /// <inheritdoc/>
    public void PopClip()
    {
        CurrentEntry().Commands.Add(new Command { Kind = CommandKind.PopClip });
    }

    /// <inheritdoc/>
    public void PushLayer(in PaintLayer layer)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.PushLayer,
            Flag = layer.HasBounds,
            RectA = layer.Bounds,
            Radii = layer.CornerRadii,
            FloatA = layer.Opacity,
            IntA = layer.Passes.Length,
            IntB = layer.Parameters.Length,
            ByteA = (byte)layer.BlendMode,
            ByteB = layer.Operator is { } op ? (byte)(op + 1) : (byte)0,
            Hash = HashLayer(layer),
        });
    }

    /// <inheritdoc/>
    public void PopLayer()
    {
        CurrentEntry().Commands.Add(new Command { Kind = CommandKind.PopLayer });
    }

    /// <inheritdoc/>
    public void PushTransform(in PaintTransform transform)
    {
        CurrentEntry().Commands.Add(new Command
        {
            Kind = CommandKind.PushTransform,
            Matrix = transform.Matrix,
        });
    }

    /// <inheritdoc/>
    public void PopTransform()
    {
        CurrentEntry().Commands.Add(new Command { Kind = CommandKind.PopTransform });
    }

    /// <inheritdoc/>
    public void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds)
    {
        ArgumentNullException.ThrowIfNull(field);
        CurrentEntry().Commands.Add(new Command { Kind = CommandKind.PlaceTextField, RectA = bounds });
    }

    /// <summary>Takes the pixels of every held image whose bitmap changed since it was drawn.</summary>
    private void RefreshImages(List<Command> commands)
    {
        Span<Command> span = CollectionsMarshal.AsSpan(commands);
        for (int i = 0; i < span.Length; i++)
        {
            ref Command cmd = ref span[i];
            if (cmd.Kind == CommandKind.Child)
            {
                RefreshImages(cmd.Child!.Commands);
            }
            else if (cmd.Kind == CommandKind.DrawImage && cmd.Bitmap is { IsDisposed: false } bitmap && cmd.IntC != bitmap.Version)
            {
                cmd.IntC = bitmap.Version;
                RefreshedImageCount++;
            }
        }
    }

    private NodeEntry CurrentEntry() => _stack.Count > 0 ? _stack[^1] : _root;

    private void AddToCurrentParent(NodeEntry child)
    {
        NodeEntry parent = CurrentEntry();
        parent.Children.Add(child);
        parent.Commands.Add(new Command { Kind = CommandKind.Child, Child = child, Point = child.Origin });
    }

    /// <summary>
    /// Whether a node's own part is the same: its commands, and each child where it comes, at the same origin. An image's
    /// version is not compared: new pixels of a bitmap paint no node again.
    /// </summary>
    private static bool SameOwnCommands(List<Command> before, List<Command> now)
    {
        if (before.Count != now.Count)
            return false;
        for (int i = 0; i < now.Count; i++)
        {
            Command a = before[i];
            Command b = now[i];
            if (a.Kind == CommandKind.DrawImage)
                a.IntC = b.IntC;
            if (a.Kind != b.Kind || !ReferenceEquals(a.Child?.Node, b.Child?.Node) || !ReferenceEquals(a.Bitmap, b.Bitmap) ||
                !string.Equals(a.Text, b.Text, StringComparison.Ordinal) || a.RectA != b.RectA || a.RectB != b.RectB ||
                a.Point != b.Point || a.PointB != b.PointB || a.ColorA != b.ColorA || a.ColorB != b.ColorB ||
                a.Edges != b.Edges || a.Radii != b.Radii || !a.Shadow.Equals(b.Shadow) || a.Matrix != b.Matrix ||
                !a.FloatA.Equals(b.FloatA) || !a.FloatB.Equals(b.FloatB) || !a.FloatC.Equals(b.FloatC) || !a.FloatD.Equals(b.FloatD) ||
                !a.FloatE.Equals(b.FloatE) || !a.FloatF.Equals(b.FloatF) || !a.Blur.Equals(b.Blur) ||
                a.IntA != b.IntA || a.IntB != b.IntB || a.IntC != b.IntC || a.ByteA != b.ByteA || a.ByteB != b.ByteB ||
                a.ByteC != b.ByteC || a.ByteD != b.ByteD || a.Texture != b.Texture || a.Wrap != b.Wrap || a.Flag != b.Flag || a.FlagB != b.FlagB || a.Hash != b.Hash ||
                !Equals(a.Features, b.Features) || a.Stroke != b.Stroke || !Equals(a.Dash, b.Dash))
                return false;
        }

        return true;
    }

    private static int HashGlyphs(ReadOnlySpan<ShapedGlyph> glyphs)
    {
        var hash = new HashCode();
        foreach (ref readonly ShapedGlyph glyph in glyphs)
        {
            hash.Add(glyph.Font.Value);
            hash.Add(glyph.Glyph);
            hash.Add(glyph.X);
            hash.Add(glyph.Y);
            hash.Add(glyph.Cluster);
        }

        return hash.ToHashCode();
    }

    private static int HashPaintPath(in PaintPath path)
    {
        var hash = new HashCode();
        hash.Add(path.Source);
        hash.AddBytes(path.Commands);
        foreach (float coordinate in path.Coordinates)
            hash.Add(coordinate);
        return hash.ToHashCode();
    }

    /// <summary>The path and, when it is not one, the layers it is the union of, each with its fill rule.</summary>
    private static int HashClipPath(in PaintPath path)
    {
        int hash = HashPaintPath(in path);
        if (path.LayerCount == 1)
            return hash;
        for (int i = 0; i < path.LayerCount; i++)
        {
            PaintPath layer = path.GetLayer(i);
            hash = HashCode.Combine(hash, (int)layer.FillRule, HashPaintPath(in layer));
        }

        return hash;
    }

    private static string WrapName(int wrap) => wrap switch { 1 => "Repeat", 2 => "Mirror", _ => "Clamp" };

    private static int HashPath(in PaintPath path, in PaintBrush brush)
    {
        var hash = new HashCode();
        hash.Add(HashPaintPath(in path));
        foreach (GradientStop stop in brush.Stops)
            hash.Add(stop);
        hash.Add(brush.GradientStart);
        hash.Add(brush.GradientEnd);
        hash.Add(brush.RadialTransform);
        hash.Add(brush.FocalPoint);
        hash.Add(brush.FocalRadius);
        hash.Add(brush.StartAngle);
        hash.Add(brush.EndAngle);
        hash.Add(brush.Texture);
        hash.Add(brush.Bitmap);
        hash.Add(brush.Blur);
        hash.Add(brush.ImageSource);
        hash.Add((int)brush.WrapX | ((int)brush.WrapY << 2) | (brush.Nearest ? 16 : 0) | (brush.StraightAlpha ? 32 : 0));
        hash.Add(brush.MiterLimit);
        hash.Add(brush.Dash);
        return hash.ToHashCode();
    }

    private static int HashLayer(in PaintLayer layer)
    {
        var hash = new HashCode();
        hash.Add((int)layer.BlendMode);
        hash.Add(layer.Operator is { } layerOperator ? (int)layerOperator : -1);
        foreach (EffectPass pass in layer.Passes)
            hash.Add(pass);
        foreach (Vector4 parameter in layer.Parameters)
            hash.Add(parameter);
        return hash.ToHashCode();
    }

    private void RemoveSubtree(NodeEntry entry)
    {
        if (!entry.Alive)
            return;
        entry.Alive = false;
        for (int i = 0; i < entry.Children.Count; i++)
            RemoveSubtree(entry.Children[i]);
        entry.Children.Clear();
        entry.PrevChildren.Clear();
        entry.Commands.Clear();
        entry.PrevCommands.Clear();
    }

    private static void WriteEntry(StringBuilder sb, NodeEntry entry, int indent)
    {
        AppendIndent(sb, indent);
        sb.Append("Node ").Append(entry.Node.GetType().Name)
          .Append(" @ ").Append(FormatPoint(entry.Origin))
          .Append(" size=").Append(FormatSize(entry.Size))
          .Append('\n');
        WriteCommands(sb, entry.Commands, indent + 1);
    }

    private static void WriteCommands(StringBuilder sb, List<Command> commands, int indent, bool shallow = false)
    {
        for (int i = 0; i < commands.Count; i++)
        {
            Command cmd = commands[i];
            if (cmd.Kind == CommandKind.Child && shallow)
            {
                AppendIndent(sb, indent);
                sb.Append("Node ").Append(cmd.Child!.Node.GetType().Name).Append(" @ ").Append(FormatPoint(cmd.Point)).Append('\n');
                continue;
            }

            if (cmd.Kind == CommandKind.Child)
            {
                WriteEntry(sb, cmd.Child!, indent);
                continue;
            }

            AppendIndent(sb, indent);
            switch (cmd.Kind)
            {
                case CommandKind.FillQuad:
                    sb.Append("FillQuad ").Append(FormatRect(cmd.RectA))
                      .Append(" bg=").Append(FormatColor(cmd.ColorA));
                    if (cmd.ColorB.A > 0)
                        sb.Append(" border=").Append(FormatColor(cmd.ColorB)).Append(' ').Append(FormatEdges(cmd.Edges));
                    if (HasRadii(cmd.Radii))
                        sb.Append(" radii=").Append(FormatRadii(cmd.Radii));
                    break;
                case CommandKind.DrawShadow:
                    sb.Append("DrawShadow ").Append(FormatRect(cmd.RectA))
                      .Append(" offset=").Append(Fmt(cmd.Shadow.OffsetX)).Append(',').Append(Fmt(cmd.Shadow.OffsetY))
                      .Append(" blur=").Append(Fmt(cmd.Shadow.Blur))
                      .Append(" spread=").Append(Fmt(cmd.Shadow.Spread))
                      .Append(" color=").Append(FormatColor(cmd.Shadow.Color))
                      .Append(" inset=").Append(cmd.Shadow.Inset ? '1' : '0');
                    break;
                case CommandKind.DrawUnderline:
                    sb.Append("DrawUnderline ").Append(FormatRect(cmd.RectA))
                      .Append(" color=").Append(FormatColor(cmd.ColorA))
                      .Append(" wavy=").Append(cmd.Flag ? '1' : '0');
                    break;
                case CommandKind.DrawGlyphs:
                    sb.Append("DrawGlyphs ").Append(FormatPoint(cmd.Point))
                      .Append(" size=").Append(Fmt(cmd.FloatA))
                      .Append(" glyphs=").Append(cmd.IntA)
                      .Append(" color=").Append(FormatColor(cmd.ColorA))
                      .Append(" opacity=").Append(Fmt(cmd.FloatC))
                      .Append(" rtl=").Append(cmd.Flag ? '1' : '0')
                      .Append(" colorGlyphs=").Append(cmd.FlagB ? '1' : '0')
                      .Append(cmd.ByteB switch
                      {
                          0 => "",
                          1 => " brush=Solid",
                          2 => " brush=LinearGradient stops=" + cmd.IntC,
                          3 => " brush=RadialGradient stops=" + cmd.IntC,
                          4 => " brush=FocalRadialGradient stops=" + cmd.IntC,
                          _ => " brush=SweepGradient stops=" + cmd.IntC,
                      })
                      .Append(" text=\"").Append(cmd.Text).Append('"');
                    if (cmd.Features is { IsEmpty: false } features)
                    {
                        sb.Append(" features=");
                        ReadOnlySpan<FontFeature> settings = features.Settings;
                        for (int f = 0; f < settings.Length; f++)
                            sb.Append(f == 0 ? "" : ",").Append(settings[f].TagName).Append('=').Append(settings[f].Value);
                    }

                    if (cmd.Stroke.IsVisible)
                    {
                        sb.Append(" stroke=").Append(FormatColor(cmd.Stroke.Color))
                          .Append(',').Append(Fmt(cmd.Stroke.Width))
                          .Append(cmd.Stroke.OverFill ? ",over" : ",under")
                          .Append(cmd.Stroke.Join switch { StrokeJoin.Miter => ",miter", StrokeJoin.Round => ",round", _ => ",bevel" });
                        if (cmd.Stroke.Blur > 0)
                            sb.Append(",blur=").Append(Fmt(cmd.Stroke.Blur));
                    }

                    break;
                case CommandKind.DrawImage:
                    sb.Append("DrawImage ").Append(cmd.IntA).Append('x').Append(cmd.IntB)
                      .Append(" v").Append(cmd.IntC)
                      .Append(" src=").Append(FormatRect(cmd.RectA))
                      .Append(" dst=").Append(FormatRect(cmd.RectB))
                      .Append(" tint=").Append(FormatColor(cmd.ColorA))
                      .Append(" nearest=").Append(cmd.Flag ? '1' : '0');
                    break;
                case CommandKind.DrawPath:
                    sb.Append("DrawPath ").Append(FormatPoint(cmd.Point))
                      .Append(" scale=").Append(Fmt(cmd.FloatA))
                      .Append(" cmds=").Append(cmd.IntA)
                      .Append(" coords=").Append(cmd.IntB)
                      .Append(" rule=").Append((FillRule)cmd.ByteA == FillRule.EvenOdd ? "EvenOdd" : "NonZero")
                      .Append(" brush=").Append((PaintBrushKind)cmd.ByteB switch
                      {
                          PaintBrushKind.LinearGradient => "LinearGradient",
                          PaintBrushKind.RadialGradient => "RadialGradient",
                          PaintBrushKind.FocalRadialGradient => "FocalRadialGradient focus=" + FormatPoint(cmd.PointB) + " focusRadius=" + Fmt(cmd.FloatE),
                          PaintBrushKind.SweepGradient => "SweepGradient from=" + Fmt(cmd.FloatE) + " to=" + Fmt(cmd.FloatF),
                          PaintBrushKind.Image => "Image " + (cmd.Bitmap is { } bitmap ? "bitmap=" + bitmap.Width + "x" + bitmap.Height : "texture=" + cmd.Texture) + " source=" + FormatRect(cmd.RectA) + " map=(" +
                              Fmt(cmd.Matrix.M11) + "," + Fmt(cmd.Matrix.M12) + "," + Fmt(cmd.Matrix.M21) + "," + Fmt(cmd.Matrix.M22) + "," +
                              Fmt(cmd.Matrix.OffsetX) + "," + Fmt(cmd.Matrix.OffsetY) + ") wrap=" + WrapName(cmd.Wrap & 3) + "," + WrapName((cmd.Wrap >> 2) & 3) +
                              " nearest=" + ((cmd.Wrap & 16) != 0 ? '1' : '0') + " straight=" + ((cmd.Wrap & 32) != 0 ? '1' : '0'),
                          _ => "Solid",
                      })
                      .Append(cmd.Blur > 0 ? " blur=" + Fmt(cmd.Blur) : "")
                      .Append(" stroke=").Append(cmd.Flag ? Fmt(cmd.FloatC) : "0")
                      .Append(cmd.Flag && cmd.FlagB ? " nonScaling=1" : "")
                      .Append(cmd.Dash is { } dash ? " dash=" + string.Join(',', dash.Intervals.ToArray().Select(Fmt)) + "@" + Fmt(dash.Offset) : "")
                      .Append(" color=").Append(FormatColor(cmd.ColorA))
                      .Append(" opacity=").Append(Fmt(cmd.FloatD));
                    break;
                case CommandKind.PushClip:
                    sb.Append("PushClip ").Append(FormatRect(cmd.RectA));
                    if (HasRadii(cmd.Radii))
                        sb.Append(" radii=").Append(FormatRadii(cmd.Radii));
                    break;
                case CommandKind.PushClipPath:
                    sb.Append("PushClipPath ").Append(FormatPoint(cmd.Point))
                      .Append(" scale=").Append(Fmt(cmd.FloatA))
                      .Append(" cmds=").Append(cmd.IntA)
                      .Append(" coords=").Append(cmd.IntB)
                      .Append(" rule=").Append((FillRule)cmd.ByteA == FillRule.EvenOdd ? "EvenOdd" : "NonZero");
                    if (cmd.IntC != 1)
                        sb.Append(" layers=").Append(cmd.IntC);
                    break;
                case CommandKind.PopClip:
                    sb.Append("PopClip");
                    break;
                case CommandKind.PushLayer:
                    sb.Append("PushLayer opacity=").Append(Fmt(cmd.FloatA));
                    if (cmd.Flag)
                        sb.Append(" bounds=").Append(FormatRect(cmd.RectA));
                    if (HasRadii(cmd.Radii))
                        sb.Append(" radii=").Append(FormatRadii(cmd.Radii));
                    if ((BlendMode)cmd.ByteA != BlendMode.Normal)
                        sb.Append(" blend=").Append((int)cmd.ByteA);
                    if (cmd.ByteB != 0)
                        sb.Append(" operator=").Append(cmd.ByteB - 1);
                    if (cmd.IntA > 0)
                        sb.Append(" passes=").Append(cmd.IntA).Append(" params=").Append(cmd.IntB);
                    break;
                case CommandKind.PopLayer:
                    sb.Append("PopLayer");
                    break;
                case CommandKind.PushTransform:
                    sb.Append("PushTransform m=(").Append(Fmt(cmd.Matrix.M11)).Append(',').Append(Fmt(cmd.Matrix.M12)).Append(',')
                      .Append(Fmt(cmd.Matrix.M21)).Append(',').Append(Fmt(cmd.Matrix.M22)).Append(',')
                      .Append(Fmt(cmd.Matrix.OffsetX)).Append(',').Append(Fmt(cmd.Matrix.OffsetY)).Append(')');
                    break;
                case CommandKind.PopTransform:
                    sb.Append("PopTransform");
                    break;
                case CommandKind.PlaceTextField:
                    sb.Append("PlaceTextField ").Append(FormatRect(cmd.RectA));
                    break;
            }

            sb.Append('\n');
        }
    }

    private static void AppendIndent(StringBuilder sb, int indent) => sb.Append(' ', indent * 2);
    private static string Fmt(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static string FormatPoint(Point p) => $"({Fmt(p.X)},{Fmt(p.Y)})";
    private static string FormatSize(Size s) => $"({Fmt(s.Width)}x{Fmt(s.Height)})";
    private static string FormatRect(Rect r) => $"[{Fmt(r.X)},{Fmt(r.Y)},{Fmt(r.Width)},{Fmt(r.Height)}]";
    private static string FormatColor(Color c) => $"rgba({Fmt(c.R)},{Fmt(c.G)},{Fmt(c.B)},{Fmt(c.A)})";
    private static string FormatEdges(Edges e) => $"({Fmt(e.Left)},{Fmt(e.Top)},{Fmt(e.Right)},{Fmt(e.Bottom)})";
    private static string FormatRadii(CornerRadii r) => $"({Fmt(r.TopLeft)},{Fmt(r.TopRight)},{Fmt(r.BottomRight)},{Fmt(r.BottomLeft)})";
    private static bool HasRadii(in CornerRadii r) => r.TopLeft != 0 || r.TopRight != 0 || r.BottomRight != 0 || r.BottomLeft != 0;

    private enum CommandKind : byte
    {
        Child,
        FillQuad,
        DrawShadow,
        DrawUnderline,
        DrawGlyphs,
        DrawImage,
        DrawPath,
        PushClip,
        PushClipPath,
        PopClip,
        PushLayer,
        PopLayer,
        PushTransform,
        PopTransform,
        PlaceTextField,
    }

    private struct Command
    {
        public CommandKind Kind;
        public NodeEntry? Child;
        public Rect RectA;
        public Rect RectB;
        public Point Point;
        public Point PointB;
        public Color ColorA;
        public Color ColorB;
        public Edges Edges;
        public CornerRadii Radii;
        public BoxShadow Shadow;
        public AffineTransform Matrix;
        public float FloatA;
        public float FloatB;
        public float FloatC;
        public float FloatD;
        public float FloatE;
        public float FloatF;
        public float Blur;
        public int IntA;
        public int IntB;
        public int IntC;
        public byte ByteA;
        public byte ByteB;
        public byte ByteC;
        public byte ByteD;
        public bool Flag;
        public bool FlagB;
        public uint Texture;
        public byte Wrap;
        public string? Text;
        public FontFeatures? Features;
        public TextStroke Stroke;
        public Bitmap? Bitmap;
        public DashPattern? Dash;
        public int Hash; // Of what is recorded only by its length: glyphs, path geometry, gradient stops, layer passes.
    }

    private sealed class NodeEntry(Node node)
    {
        public Node Node { get; } = node;
        public bool Alive;
        public int VisitedFrame;
        public Point Origin;
        public Size Size;
        public List<NodeEntry> Children = [];
        public List<NodeEntry> PrevChildren = [];
        public List<Command> Commands = [];
        public List<Command> PrevCommands = []; // While the node is painted again, what it held.
        public bool ContentChanged = true;
        public bool Checked; // Begun as unchanged over what it held: checked when it ends.
    }
}
