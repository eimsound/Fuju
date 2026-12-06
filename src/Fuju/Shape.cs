using Fuju.Graphics;

namespace Fuju;

/// <summary>The kind of geometry held by a resolved <see cref="ShapeOutline"/>.</summary>
public enum ShapeOutlineKind : byte
{
    /// <summary>An empty shape that covers no area.</summary>
    Empty,

    /// <summary>An axis-aligned rectangle with optional rounded corners, handled on the fast analytic path.</summary>
    RoundedRect,

    /// <summary>An immutable <see cref="Fuju.VectorPath"/> placed in local coordinates.</summary>
    VectorPath,

    /// <summary>Contours written into the caller-supplied <see cref="T:Fuju.PathBuilder"/> passed to <see cref="IShape.Outline"/>.</summary>
    PathBuilder,
}

/// <summary>
/// The resolved geometry produced by an <see cref="IShape"/> for a layout box: either an analytic rounded rectangle,
/// an immutable <see cref="Fuju.VectorPath"/>, or contours written into a caller-supplied <see cref="PathBuilder"/>.
/// </summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
public readonly struct ShapeOutline : IEquatable<ShapeOutline>
{
    private ShapeOutline(ShapeOutlineKind kind, Rect bounds, CornerRadii cornerRadii, VectorPath? path, Point origin, float scale, float mirrorAxis)
    {
        Kind = kind;
        Bounds = bounds;
        CornerRadii = cornerRadii;
        Path = path;
        Origin = origin;
        Scale = scale;
        MirrorAxis = mirrorAxis;
    }

    /// <summary>What kind of geometry describes this outline.</summary>
    public ShapeOutlineKind Kind { get; }

    /// <summary>For <see cref="ShapeOutlineKind.RoundedRect"/>, the rectangle in local logical coordinates.</summary>
    public Rect Bounds { get; }

    /// <summary>For <see cref="ShapeOutlineKind.RoundedRect"/>, the physical corner radii.</summary>
    public CornerRadii CornerRadii { get; }

    /// <summary>For <see cref="ShapeOutlineKind.VectorPath"/>, the path.</summary>
    public VectorPath? Path { get; }

    /// <summary>Where the path's origin <c>(0, 0)</c> maps in local logical coordinates.</summary>
    public Point Origin { get; }

    /// <summary>Logical pixels per path unit.</summary>
    public float Scale { get; }

    /// <summary>The vertical line in path units about which x is mirrored, or <see cref="float.NaN"/> when unmirrored.</summary>
    public float MirrorAxis { get; }

    /// <summary>An empty outline that covers no area.</summary>
    public static ShapeOutline Empty => default;

    /// <summary>A plain rectangular outline with sharp corners.</summary>
    public static ShapeOutline Rectangle(Rect bounds) => RoundedRect(bounds, default);

    /// <summary>An analytic rounded-rectangle outline.</summary>
    public static ShapeOutline RoundedRect(Rect bounds, CornerRadii cornerRadii) =>
        bounds.IsEmpty ? Empty : new ShapeOutline(ShapeOutlineKind.RoundedRect, bounds, cornerRadii, null, default, 1, float.NaN);

    /// <summary>An outline backed by an immutable <see cref="Fuju.VectorPath"/>.</summary>
    /// <param name="path">The vector path.</param>
    /// <param name="origin">Where the path's point <c>(0, 0)</c> goes in local logical coordinates.</param>
    /// <param name="scale">Logical pixels per path unit; values that are not positive or finite yield <see cref="Empty"/>.</param>
    /// <param name="mirrorAxis">Vertical line in path units about which x is mirrored, or <see cref="float.NaN"/> for none.</param>
    public static ShapeOutline FromPath(VectorPath path, Point origin = default, float scale = 1, float mirrorAxis = float.NaN)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.IsEmpty || !(scale > 0) || !float.IsFinite(scale))
            return Empty;
        return new ShapeOutline(ShapeOutlineKind.VectorPath, default, default, path, origin, scale, mirrorAxis);
    }

    /// <summary>An outline backed by the contours written into the <see cref="PathBuilder"/> passed to <see cref="IShape.Outline"/>.</summary>
    /// <param name="origin">Where the builder's point <c>(0, 0)</c> goes in local logical coordinates.</param>
    /// <param name="scale">Logical pixels per path unit; values that are not positive or finite yield <see cref="Empty"/>.</param>
    public static ShapeOutline FromBuilder(Point origin = default, float scale = 1)
    {
        if (!(scale > 0) || !float.IsFinite(scale))
            return Empty;
        return new ShapeOutline(ShapeOutlineKind.PathBuilder, default, default, null, origin, scale, float.NaN);
    }

    /// <summary>Whether a point in the outline's local coordinates lies inside the resolved geometry.</summary>
    internal bool Contains(Point point, PathBuilder? builder)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
            return false;

        switch (Kind)
        {
            case ShapeOutlineKind.RoundedRect:
                return PathHitTest.ContainsRoundedRect(Bounds, CornerRadii, point.X, point.Y);

            case ShapeOutlineKind.VectorPath:
            {
                VectorPath? path = Path;
                if (path is null || path.IsEmpty || !(Scale > 0) || !float.IsFinite(Scale))
                    return false;
                float px = (point.X - Origin.X) / Scale;
                if (!float.IsNaN(MirrorAxis))
                    px = (2 * MirrorAxis) - px;
                float py = (point.Y - Origin.Y) / Scale;
                return path.Contains(new Point(px, py), Math.Clamp(0.25f / Scale, 1e-5f, 0.25f));
            }

            case ShapeOutlineKind.PathBuilder:
            {
                if (builder is null || builder.Commands.IsEmpty || !(Scale > 0) || !float.IsFinite(Scale))
                    return false;
                float px = (point.X - Origin.X) / Scale;
                float py = (point.Y - Origin.Y) / Scale;
                return PathHitTest.Contains(builder.Commands, builder.Coordinates, builder.FillRule, px, py, Math.Clamp(0.25f / Scale, 1e-5f, 0.25f));
            }

            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public bool Equals(ShapeOutline other) =>
        Kind == other.Kind && Bounds == other.Bounds && CornerRadii == other.CornerRadii &&
        Equals(Path, other.Path) && Origin == other.Origin && Scale.Equals(other.Scale) && MirrorAxis.Equals(other.MirrorAxis);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ShapeOutline other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, Bounds, CornerRadii, Path, Origin, Scale, MirrorAxis);

    /// <summary>Whether two shape outlines are equal.</summary>
    public static bool operator ==(ShapeOutline left, ShapeOutline right) => left.Equals(right);

    /// <summary>Whether two shape outlines differ.</summary>
    public static bool operator !=(ShapeOutline left, ShapeOutline right) => !left.Equals(right);
}

/// <summary>
/// A zero-allocation geometric shape description that resolves into a <see cref="ShapeOutline"/> for a bounding size
/// and layout direction.
/// </summary>
public interface IShape
{
    /// <summary>Resolves the shape for a box of <paramref name="size"/>.</summary>
    /// <param name="size">The target box size in logical pixels.</param>
    /// <param name="rightToLeft">Whether the node lays out right to left.</param>
    /// <param name="path">
    /// A cleared reusable <see cref="PathBuilder"/> owned by the caller for dynamic contours; return
    /// <see cref="ShapeOutline.FromBuilder"/> to use what was written into it.
    /// </param>
    ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path);
}

/// <summary>Built-in <see cref="IShape"/> implementations for rectangles, circles, capsules and vector paths.</summary>
public static class Shapes
{
    /// <summary>The full bounding rectangle with square corners.</summary>
    public static IShape Rectangle { get; } = new RectangleShape();

    /// <summary>The largest circle centred within the bounding rectangle.</summary>
    public static IShape Circle { get; } = new CircleShape();

    /// <summary>A pill / stadium shape covering the bounding rectangle with fully rounded ends.</summary>
    public static IShape Capsule { get; } = new CapsuleShape();

    /// <summary>A rectangle with every corner rounded by <paramref name="radius"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative or not finite.</exception>
    public static IShape RoundedRect(float radius)
    {
        if (!float.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius), "A corner radius must be finite and non-negative.");
        return new RoundedRectShape(new CornerRadii(radius));
    }

    /// <summary>A rectangle with physical per-corner radii.</summary>
    public static IShape RoundedRect(CornerRadii radii) => new RoundedRectShape(radii);

    /// <summary>A rectangle with direction-relative corners that mirror in right-to-left layout.</summary>
    public static IShape RoundedRect(RelativeCornerRadii radii) => new RelativeRoundedRectShape(radii);

    /// <summary>
    /// A fixed <see cref="VectorPath"/> placed in logical coordinates (<c>1</c> path unit = <c>1</c> logical pixel
    /// by default).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="scale"/> is not positive and finite, or <paramref name="origin"/> is not finite.
    /// </exception>
    public static IShape Path(VectorPath path, Point origin = default, float scale = 1)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!(scale > 0) || !float.IsFinite(scale))
            throw new ArgumentOutOfRangeException(nameof(scale), "A path's scale must be positive and finite.");
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            throw new ArgumentOutOfRangeException(nameof(origin), "A path's origin must be finite.");
        return new VectorPathShape(path, origin, scale);
    }

    /// <summary>
    /// A <see cref="VectorPath"/> whose <see cref="VectorPath.ViewBox"/> scales uniformly and centres inside the node,
    /// mirroring horizontally in right-to-left layout when <see cref="VectorPath.MirroredWhenRightToLeft"/> is set.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    public static IShape FittedPath(VectorPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return new FittedPathShape(path);
    }

    /// <summary>A shape whose contours are built into a reused <see cref="PathBuilder"/> for the box size.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
    public static IShape Custom(Action<PathBuilder, Size> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        return new CustomShape(build);
    }

    /// <summary>
    /// A shape whose contours are built into a reused <see cref="PathBuilder"/> for the box size and layout direction.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
    public static IShape Custom(Action<PathBuilder, Size, bool> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        return new DirectionalCustomShape(build);
    }

    private sealed class RectangleShape : IShape
    {
        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path) =>
            ShapeOutline.Rectangle(new Rect(0, 0, size.Width, size.Height));
    }

    private sealed class CircleShape : IShape
    {
        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path)
        {
            float d = MathF.Min(size.Width, size.Height);
            if (!(d > 0))
                return ShapeOutline.Empty;
            var bounds = new Rect((size.Width - d) * 0.5f, (size.Height - d) * 0.5f, d, d);
            return ShapeOutline.RoundedRect(bounds, new CornerRadii(d * 0.5f));
        }
    }

    private sealed class CapsuleShape : IShape
    {
        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path)
        {
            float d = MathF.Min(size.Width, size.Height);
            return d > 0
                ? ShapeOutline.RoundedRect(new Rect(0, 0, size.Width, size.Height), new CornerRadii(d * 0.5f))
                : ShapeOutline.Empty;
        }
    }

    private sealed class RoundedRectShape(CornerRadii radii) : IShape, IEquatable<RoundedRectShape>
    {
        private readonly CornerRadii _radii = radii;

        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path) =>
            ShapeOutline.RoundedRect(new Rect(0, 0, size.Width, size.Height), _radii);

        public bool Equals(RoundedRectShape? other) => other is not null && _radii == other._radii;
        public override bool Equals(object? obj) => obj is RoundedRectShape other && Equals(other);
        public override int GetHashCode() => _radii.GetHashCode();
    }

    private sealed class RelativeRoundedRectShape(RelativeCornerRadii radii) : IShape, IEquatable<RelativeRoundedRectShape>
    {
        private readonly RelativeCornerRadii _radii = radii;

        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path) =>
            ShapeOutline.RoundedRect(new Rect(0, 0, size.Width, size.Height), _radii.Resolve(rightToLeft));

        public bool Equals(RelativeRoundedRectShape? other) => other is not null && _radii == other._radii;
        public override bool Equals(object? obj) => obj is RelativeRoundedRectShape other && Equals(other);
        public override int GetHashCode() => _radii.GetHashCode();
    }

    private sealed class VectorPathShape(VectorPath vectorPath, Point origin, float scale) : IShape, IEquatable<VectorPathShape>
    {
        private readonly VectorPath _path = vectorPath;
        private readonly Point _origin = origin;
        private readonly float _scale = scale;

        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path) =>
            ShapeOutline.FromPath(_path, _origin, _scale);

        public bool Equals(VectorPathShape? other) =>
            other is not null && _path.Equals(other._path) && _origin == other._origin && _scale.Equals(other._scale);
        public override bool Equals(object? obj) => obj is VectorPathShape other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_path, _origin, _scale);
    }

    private sealed class FittedPathShape(VectorPath vectorPath) : IShape, IEquatable<FittedPathShape>
    {
        private readonly VectorPath _path = vectorPath;

        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path)
        {
            if (!(size.Width > 0 && size.Height > 0) || _path.IsEmpty)
                return ShapeOutline.Empty;
            Rect box = _path.ViewBox;
            float scale = MathF.Min(size.Width / box.Width, size.Height / box.Height);
            var origin = new Point(
                ((size.Width - (box.Width * scale)) * 0.5f) - (box.X * scale),
                ((size.Height - (box.Height * scale)) * 0.5f) - (box.Y * scale));
            float mirrorAxis = rightToLeft && _path.MirroredWhenRightToLeft ? box.X + (box.Width * 0.5f) : float.NaN;
            return ShapeOutline.FromPath(_path, origin, scale, mirrorAxis);
        }

        public bool Equals(FittedPathShape? other) => other is not null && _path.Equals(other._path);
        public override bool Equals(object? obj) => obj is FittedPathShape other && Equals(other);
        public override int GetHashCode() => _path.GetHashCode();
    }

    private sealed class CustomShape(Action<PathBuilder, Size> build) : IShape, IEquatable<CustomShape>
    {
        private readonly Action<PathBuilder, Size> _build = build;

        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path)
        {
            _build(path, size);
            return path.Commands.IsEmpty ? ShapeOutline.Empty : ShapeOutline.FromBuilder();
        }

        public bool Equals(CustomShape? other) => other is not null && Equals(_build, other._build);
        public override bool Equals(object? obj) => obj is CustomShape other && Equals(other);
        public override int GetHashCode() => _build.GetHashCode();
    }

    private sealed class DirectionalCustomShape(Action<PathBuilder, Size, bool> build) : IShape, IEquatable<DirectionalCustomShape>
    {
        private readonly Action<PathBuilder, Size, bool> _build = build;

        public ShapeOutline Outline(Size size, bool rightToLeft, PathBuilder path)
        {
            _build(path, size, rightToLeft);
            return path.Commands.IsEmpty ? ShapeOutline.Empty : ShapeOutline.FromBuilder();
        }

        public bool Equals(DirectionalCustomShape? other) => other is not null && Equals(_build, other._build);
        public override bool Equals(object? obj) => obj is DirectionalCustomShape other && Equals(other);
        public override int GetHashCode() => _build.GetHashCode();
    }
}
