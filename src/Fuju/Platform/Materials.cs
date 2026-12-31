namespace Fuju.Platform;

/// <summary>How much of a material a platform draws; what the core paints over it depends on it.</summary>
public enum MaterialSupport : byte
{
    /// <summary>Nothing: the core paints the solid colour (for a popup, its content's own background).</summary>
    None,

    /// <summary>
    /// A blur of what is behind the surface only, without a tint (a compositor's blur behind a region). The core paints
    /// the tint over it: <see cref="MaterialTint.TintColor"/> at <see cref="MaterialTint.LuminosityOpacity"/>.
    /// </summary>
    Blur,

    /// <summary>The whole material, as the system's own surfaces show it: the core paints nothing behind the content.</summary>
    Full,
}

/// <summary>
/// What the core asks a popup's surface to show behind its content: a backdrop, behind a rounded rectangle, at an
/// opacity. It describes the shape in the surface's own logical pixels, never as a platform mechanism.
/// </summary>
/// <remarks>
/// A popup asks for its content's shape, not its whole surface: the surface includes the margin where the core draws
/// the shadow. The core sends a new request whenever any part changes, every frame while the content slides and fades
/// in, before the frame is presented, so that the material moves and fades with it. Outside the surface the material
/// is cut off, as the content is. A request whose <see cref="Backdrop"/> is solid takes the material away.
/// </remarks>
public readonly struct MaterialRequest : IEquatable<MaterialRequest>
{
    /// <summary>Creates a request.</summary>
    /// <param name="Backdrop">The backdrop, of which the platform reads its own system's part.</param>
    /// <param name="Bounds">The rectangle, in logical pixels of the surface.</param>
    /// <param name="Radii">The corner radii of the rectangle, in logical pixels, by physical corner.</param>
    public MaterialRequest(Backdrop Backdrop, Rect Bounds, CornerRadii Radii)
    {
        this.Backdrop = Backdrop;
        this.Bounds = Bounds;
        this.Radii = Radii;
        Opacity = 1;
    }

    /// <summary>The backdrop; solid takes the material away.</summary>
    public Backdrop Backdrop { get; init; }

    /// <summary>Whether the request shows a material (its backdrop is not solid).</summary>
    public bool ShowsMaterial => !Backdrop.IsSolid && !Backdrop.IsTransparent;

    /// <summary>
    /// The rectangle, in logical pixels from the top-left corner of the surface (for a popup, of its whole surface,
    /// margin included): the content's shape, not the surface.
    /// </summary>
    public Rect Bounds { get; init; }

    /// <summary>
    /// The corner radii of the rectangle, in logical pixels, by physical corner (the core has resolved start and end).
    /// A platform whose material can only cover rectangles (a compositor region) approximates the corners with
    /// rectangles a unit high, so that the material does not show outside the content's corners.
    /// </summary>
    public CornerRadii Radii { get; init; }

    /// <summary>The material's opacity, from 0 to 1: the content's own while it fades. One by default.</summary>
    public float Opacity { get; init; }

    /// <summary>Whether the content is in a dark theme: the material's appearance follows it, not the system's.</summary>
    public bool IsDark { get; init; }

    /// <summary>
    /// The acrylic tint for a platform that composes acrylic itself: <see cref="WindowsBackdrop.AcrylicTint"/> if
    /// stated, else Fluent's for the theme in effect.
    /// </summary>
    public MaterialTint Tint { get; init; }

    /// <summary>
    /// The solid colour the content paints where there is no material: its own background. A platform whose system needs a
    /// moment to prepare a material shows it in the same shape until the material is there. Transparent when the content
    /// has no background.
    /// </summary>
    public Color Fallback { get; init; }

    /// <inheritdoc/>
    public bool Equals(MaterialRequest other) =>
        Backdrop == other.Backdrop && Bounds == other.Bounds && Radii == other.Radii && Opacity.Equals(other.Opacity) &&
        IsDark == other.IsDark && Tint == other.Tint && Fallback == other.Fallback;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MaterialRequest other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Backdrop, Bounds, Radii, Opacity, IsDark, Tint, Fallback);

    /// <summary>Whether two requests are equal.</summary>
    public static bool operator ==(MaterialRequest left, MaterialRequest right) => left.Equals(right);

    /// <summary>Whether two requests differ.</summary>
    public static bool operator !=(MaterialRequest left, MaterialRequest right) => !left.Equals(right);
}
