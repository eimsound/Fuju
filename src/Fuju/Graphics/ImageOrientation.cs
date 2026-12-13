namespace Fuju.Graphics;

/// <summary>
/// How a picture as stored is turned or mirrored to be shown upright: the eight orientations of EXIF's orientation tag,
/// which are also a camera's quarter turns, with or without a front camera's mirror. A sprite's
/// <see cref="PolySprite.Orientation"/>; <see cref="ImageOrientations"/> converts and combines them.
/// </summary>
/// <remarks>
/// The value's bits say how a point of what is shown finds its place in what is stored, with both normalised to 0..1:
/// 4 swaps the two axes, then 1 mirrors across and 2 mirrors down. Renderers read them that way.
/// </remarks>
public enum ImageOrientation : uint
{
    /// <summary>Shown as stored (EXIF 1).</summary>
    Normal = 0,

    /// <summary>Mirrored left to right (EXIF 2).</summary>
    FlipHorizontal = 1,

    /// <summary>Mirrored top to bottom (EXIF 4).</summary>
    FlipVertical = 2,

    /// <summary>Turned half a turn (EXIF 3).</summary>
    Rotate180 = 3,

    /// <summary>Mirrored across the diagonal from the top-left corner: rows become columns (EXIF 5).</summary>
    Transpose = 4,

    /// <summary>Turned a quarter turn anticlockwise (EXIF 8).</summary>
    Rotate270 = 5,

    /// <summary>Turned a quarter turn clockwise (EXIF 6).</summary>
    Rotate90 = 6,

    /// <summary>Mirrored across the diagonal from the top-right corner (EXIF 7).</summary>
    Transverse = 7,
}

/// <summary>Converts and combines <see cref="ImageOrientation"/>s, and places a turned picture in a box.</summary>
public static class ImageOrientations
{
    /// <summary>The orientation an EXIF orientation tag names; <see cref="ImageOrientation.Normal"/> for a value outside 1 to 8.</summary>
    /// <param name="value">The tag's value.</param>
    public static ImageOrientation FromExif(int value) => value switch
    {
        2 => ImageOrientation.FlipHorizontal,
        3 => ImageOrientation.Rotate180,
        4 => ImageOrientation.FlipVertical,
        5 => ImageOrientation.Transpose,
        6 => ImageOrientation.Rotate90,
        7 => ImageOrientation.Transverse,
        8 => ImageOrientation.Rotate270,
        _ => ImageOrientation.Normal,
    };

    /// <summary>The EXIF orientation tag's value for an orientation, 1 to 8.</summary>
    /// <param name="orientation">The orientation.</param>
    public static int ToExif(this ImageOrientation orientation) => (ImageOrientation)((uint)orientation & 7) switch
    {
        ImageOrientation.FlipHorizontal => 2,
        ImageOrientation.Rotate180 => 3,
        ImageOrientation.FlipVertical => 4,
        ImageOrientation.Transpose => 5,
        ImageOrientation.Rotate90 => 6,
        ImageOrientation.Transverse => 7,
        ImageOrientation.Rotate270 => 8,
        _ => 1,
    };

    /// <summary>
    /// The orientation that turns a picture clockwise by a number of degrees and then, if asked, mirrors what that shows
    /// left to right: a camera frame shown upright, from the sensor's rotation and whether the camera faces the user.
    /// </summary>
    /// <param name="clockwiseDegrees">The turn, a multiple of 90; negative turns go anticlockwise.</param>
    /// <param name="mirrored">Whether the turned picture is then mirrored left to right.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="clockwiseDegrees"/> is not a multiple of 90.</exception>
    public static ImageOrientation FromRotation(int clockwiseDegrees, bool mirrored = false)
    {
        if (clockwiseDegrees % 90 != 0)
            throw new ArgumentOutOfRangeException(nameof(clockwiseDegrees), clockwiseDegrees, "The turn must be a multiple of 90 degrees.");
        ImageOrientation turn = ((((clockwiseDegrees / 90) % 4) + 4) % 4) switch
        {
            1 => ImageOrientation.Rotate90,
            2 => ImageOrientation.Rotate180,
            3 => ImageOrientation.Rotate270,
            _ => ImageOrientation.Normal,
        };
        return mirrored ? turn.Then(ImageOrientation.FlipHorizontal) : turn;
    }

    /// <summary>The orientation that applies <paramref name="first"/> and then <paramref name="second"/> to what it shows.</summary>
    /// <param name="first">The orientation applied to the picture as stored.</param>
    /// <param name="second">The orientation applied to what <paramref name="first"/> shows.</param>
    public static ImageOrientation Then(this ImageOrientation first, ImageOrientation second)
    {
        // A point shown at d is stored at first(second(d)), each the map of the value's bits from shown to stored.
        (float x, float y) a = Lookup(first, Lookup(second, (1, 0)));
        (float x, float y) b = Lookup(first, Lookup(second, (0, 1)));
        for (uint candidate = 0; candidate < 8; candidate++)
        {
            var o = (ImageOrientation)candidate;
            if (Lookup(o, (1, 0)) == a && Lookup(o, (0, 1)) == b)
                return o;
        }

        return ImageOrientation.Normal;

        // A unit point (centred: -1 to 1) of what is shown, mapped to where it is stored.
        static (float x, float y) Lookup(ImageOrientation o, (float x, float y) p)
        {
            uint bits = (uint)o;
            if ((bits & 4) != 0)
                p = (p.y, p.x);
            if ((bits & 1) != 0)
                p.x = -p.x;
            if ((bits & 2) != 0)
                p.y = -p.y;
            return p;
        }
    }

    /// <summary>The orientation that undoes this one.</summary>
    /// <param name="orientation">The orientation.</param>
    public static ImageOrientation Inverse(this ImageOrientation orientation) => (ImageOrientation)((uint)orientation & 7) switch
    {
        ImageOrientation.Rotate90 => ImageOrientation.Rotate270,
        ImageOrientation.Rotate270 => ImageOrientation.Rotate90,
        var self => self,
    };

    /// <summary>Whether the orientation swaps width and height: a quarter turn or a mirror across a diagonal.</summary>
    /// <param name="orientation">The orientation.</param>
    public static bool SwapsAxes(this ImageOrientation orientation) => ((uint)orientation & 4) != 0;

    /// <summary>The size a picture of a stored size is shown at under the orientation.</summary>
    /// <param name="orientation">The orientation.</param>
    /// <param name="stored">The picture's size as stored.</param>
    public static Size Apply(this ImageOrientation orientation, Size stored) =>
        orientation.SwapsAxes() ? new Size(stored.Height, stored.Width) : stored;

    /// <summary>
    /// Where a picture goes in a box and which part of it shows, as an image node places its image: the picture turned
    /// by <paramref name="orientation"/>, scaled by <paramref name="stretch"/> and aligned, cut to the box. Draw the
    /// result's <see cref="TextureFit.Source"/> into its <see cref="TextureFit.Bounds"/> with the same orientation.
    /// </summary>
    /// <param name="stored">The picture's size as stored, in texels (a texture's width and height).</param>
    /// <param name="orientation">How the picture is shown.</param>
    /// <param name="box">The box to fill.</param>
    /// <param name="stretch">How the picture fills the box.</param>
    /// <param name="horizontal">Where it goes across when it does not fill the box's width (<see cref="Align.Start"/> is the left).</param>
    /// <param name="vertical">Where it goes down when it does not fill the box's height.</param>
    /// <returns>An empty fit when the picture or the box is empty.</returns>
    public static TextureFit Fit(Size stored, ImageOrientation orientation, Rect box, Stretch stretch, Align horizontal = Align.Center, Align vertical = Align.Center)
    {
        if (!(stored.Width > 0) || !(stored.Height > 0) || !(box.Width > 0) || !(box.Height > 0))
            return default;
        Rect placed = ImageNode.Place(box, orientation.Apply(stored), stretch, horizontal, vertical, rightToLeft: false);
        Rect visible = placed.Intersect(box);
        if (visible.IsEmpty)
            return default;

        // The visible part as a fraction of what is shown, then the same corners where they are stored.
        float u0 = (visible.X - placed.X) / placed.Width, v0 = (visible.Y - placed.Y) / placed.Height;
        float u1 = (visible.Right - placed.X) / placed.Width, v1 = (visible.Bottom - placed.Y) / placed.Height;
        (float s0, float t0) = Stored(orientation, u0, v0);
        (float s1, float t1) = Stored(orientation, u1, v1);
        var source = new Rect(
            MathF.Min(s0, s1) * stored.Width, MathF.Min(t0, t1) * stored.Height,
            MathF.Abs(s1 - s0) * stored.Width, MathF.Abs(t1 - t0) * stored.Height);
        return new TextureFit(source, visible);

        static (float s, float t) Stored(ImageOrientation o, float u, float v)
        {
            uint bits = (uint)o;
            if ((bits & 4) != 0)
                (u, v) = (v, u);
            if ((bits & 1) != 0)
                u = 1 - u;
            if ((bits & 2) != 0)
                v = 1 - v;
            return (u, v);
        }
    }
}

/// <summary>A picture placed in a box (<see cref="ImageOrientations.Fit"/>): the part of it that shows, and where.</summary>
public readonly struct TextureFit : IEquatable<TextureFit>
{
    /// <summary>Creates a fit.</summary>
    /// <param name="source">The part of the picture that shows, in its stored texels.</param>
    /// <param name="bounds">Where that part is drawn, in the box's coordinates.</param>
    public TextureFit(Rect source, Rect bounds)
    {
        Source = source;
        Bounds = bounds;
    }

    /// <summary>The part of the picture that shows, in its stored texels.</summary>
    public Rect Source { get; }

    /// <summary>Where <see cref="Source"/> is drawn, in the box's coordinates.</summary>
    public Rect Bounds { get; }

    /// <summary>Whether nothing shows.</summary>
    public bool IsEmpty => Bounds.IsEmpty;

    /// <inheritdoc/>
    public bool Equals(TextureFit other) => Source == other.Source && Bounds == other.Bounds;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextureFit other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Source, Bounds);

    /// <summary>Checks whether two fits are equal.</summary>
    public static bool operator ==(TextureFit left, TextureFit right) => left.Equals(right);

    /// <summary>Checks whether two fits differ.</summary>
    public static bool operator !=(TextureFit left, TextureFit right) => !left.Equals(right);
}
