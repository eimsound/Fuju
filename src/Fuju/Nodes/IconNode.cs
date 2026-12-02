using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>A vector icon: a <see cref="VectorPath"/> filled with one colour or its own embedded colours and gradients. Created with <c>UI.Icon</c>.</summary>
/// <remarks>
/// <para>
/// The node is <see cref="DefaultSize"/> logical pixels square unless sized with the layout modifiers
/// (<c>.Width</c>, <c>.Height</c>, <c>.Size</c>). The path's <see cref="VectorPath.ViewBox"/> is scaled uniformly to fit
/// the node inside its padding and centred there, and its origin is put on a whole device pixel, so that an icon
/// drawn on a pixel grid (as <see cref="Glyphs"/> are) stays sharp. In a right-to-left layout a path whose
/// <see cref="VectorPath.MirroredWhenRightToLeft"/> is set is mirrored about the middle of its view box.
/// </para>
/// <para>
/// For a monochrome path (<see cref="VectorPath.IsColor"/> is <see langword="false"/>), the colour is the node's own
/// if <c>.Color(...)</c> sets one, else the foreground inherited from the nearest ancestor that sets one
/// (<c>.Foreground(...)</c>, a state style), else the theme's <see cref="ThemeColors.Foreground"/>, as for
/// text. A multi-colour path (<see cref="VectorPath.IsColor"/> is <see langword="true"/>) keeps its own embedded colours
/// and gradients at full opacity (node-level opacity is controlled with <c>.Opacity(...)</c>). A change of path or
/// colour only repaints.
/// </para>
/// </remarks>
public sealed partial class IconNode : Node
{
    /// <summary>The side of an icon that is not sized otherwise, in logical pixels: Fluent's small icon size.</summary>
    public const float DefaultSize = 16;

    private static readonly VectorPath Empty = new PathBuilder().ToPath();

    private VectorPath _path = Empty;
    private ColorValue _color;
    private bool _hasColor;

    /// <summary>Creates an icon with an empty path.</summary>
    public IconNode()
    {
    }

    /// <summary>The path drawn.</summary>
    public VectorPath IconPath
    {
        get => _path;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(value, _path) || value.Equals(_path))
                return;
            _path = value;
            InvalidatePaint();
        }
    }

    /// <summary>The node's own colour, or transparent when it inherits its colour (or uses a token).</summary>
    public Color IconColor
    {
        get => _hasColor && _color.Token == 0 ? _color.Color : default;
        set => SetColor(ColorValue.Of(value));
    }

    /// <summary>Sets the node's own colour, as a value or a token.</summary>
    internal void SetColor(ColorValue value)
    {
        if (_hasColor && _color.Equals(value))
            return;
        _color = value;
        _hasColor = true;
        if (StyleDataOrNull is { } style)
        {
            style.Local.SetForeground(value);
            style.Touch();
        }
        else
        {
            InvalidatePaint();
        }
    }

    private protected override NodeStyle CreateStyle()
    {
        var style = new NodeStyle(this);
        if (_hasColor)
            style.Local.SetForeground(_color);
        return style;
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        constraints.Constrain(new Size(DefaultSize, DefaultSize));

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        VectorPath path = _path;
        if (path.IsEmpty)
            return;
        Edges padding = ResolvedPadding;
        float width = Size.Width - padding.Left - padding.Right;
        float height = Size.Height - padding.Top - padding.Bottom;
        Rect box = path.ViewBox;
        if (!(width > 0 && height > 0))
            return;
        float scale = MathF.Min(width / box.Width, height / box.Height);
        var origin = new Point(
            padding.Left + (width - box.Width * scale) / 2 - box.X * scale,
            padding.Top + (height - box.Height * scale) / 2 - box.Y * scale);

        PaintEnvironment environment = Host!.PaintEnvironment;
        Color color;
        if (path.IsColor)
        {
            color = Color.White;
        }
        else
        {
            color = _hasColor && StyleDataOrNull is null ? _color.Resolve(environment.Theme)
                : environment.HasForeground ? environment.Foreground
                : environment.Theme.Get(ThemeColors.Foreground);
        }

        float mirrorAxis = IsRightToLeft && path.MirroredWhenRightToLeft ? box.X + box.Width / 2 : float.NaN;
        context.DrawPath(path, origin, scale, color, default, mirrorAxis, snap: true);
    }
}
