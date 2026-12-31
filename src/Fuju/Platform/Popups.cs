namespace Fuju.Platform;

/// <summary>The side of its anchor a popup opens on. Physical: the core has already resolved start and end.</summary>
public enum PopupSide : byte
{
    /// <summary>Below the anchor.</summary>
    Below,

    /// <summary>Above the anchor.</summary>
    Above,

    /// <summary>To the left of the anchor.</summary>
    Left,

    /// <summary>To the right of the anchor.</summary>
    Right,
}

/// <summary>
/// How a popup lines up with its anchor along the anchor's side: for <see cref="PopupSide.Below"/> and
/// <see cref="PopupSide.Above"/>, horizontally; for <see cref="PopupSide.Left"/> and <see cref="PopupSide.Right"/>,
/// vertically. Physical, like <see cref="PopupSide"/>.
/// </summary>
public enum PopupAlignment : byte
{
    /// <summary>The popup's left (or top) edge on the anchor's left (or top) edge.</summary>
    Leading,

    /// <summary>The popup centred on the anchor.</summary>
    Center,

    /// <summary>The popup's right (or bottom) edge on the anchor's right (or bottom) edge.</summary>
    Trailing,
}

/// <summary>What a platform may do to keep a popup on screen, in this order: flip, slide, then shrink.</summary>
[Flags]
public enum PopupAdjustments : byte
{
    /// <summary>Nothing: the popup goes where it was asked to, even off screen.</summary>
    None = 0,

    /// <summary>Open on the opposite side of the anchor when the requested side has less room and the popup does not fit there.</summary>
    Flip = 1,

    /// <summary>Move along the anchor's side (and, if it still does not fit, across it) until the popup is inside the work area.</summary>
    Slide = 2,

    /// <summary>Make the popup smaller than asked when it is larger than the work area.</summary>
    Shrink = 4,

    /// <summary>All of them: what overlay controls want.</summary>
    All = Flip | Slide | Shrink,
}

/// <summary>
/// What the core asks for when it opens or moves a popup: a rectangle of the owner to anchor to, a side, an
/// alignment, a size, and what the platform may change to keep the popup on screen. It describes the popup by its
/// relation to the owner, never by screen coordinates, so that a platform without global coordinates (Wayland's
/// <c>xdg_positioner</c>) or without separate windows (the web) can honour it.
/// </summary>
public readonly struct PopupRequest : IEquatable<PopupRequest>
{
    /// <summary>Creates a request.</summary>
    /// <param name="Anchor">The rectangle to open next to, in logical pixels relative to the owner's content; it may extend past the owner.</param>
    /// <param name="Size">The size of the popup's content, in logical pixels.</param>
    /// <param name="Side">The side of the anchor to open on.</param>
    /// <param name="Alignment">How to line up with the anchor along that side.</param>
    public PopupRequest(Rect Anchor, Size Size, PopupSide Side = PopupSide.Below, PopupAlignment Alignment = PopupAlignment.Leading)
    {
        this.Anchor = Anchor;
        this.Size = Size;
        this.Side = Side;
        this.Alignment = Alignment;
        Adjustments = PopupAdjustments.All;
    }

    /// <summary>The rectangle to open next to, in logical pixels relative to the owner's content; it may extend past the owner.</summary>
    public Rect Anchor { get; init; }

    /// <summary>The size of the popup's content, in logical pixels.</summary>
    public Size Size { get; init; }

    /// <summary>The side of the anchor to open on.</summary>
    public PopupSide Side { get; init; }

    /// <summary>How to line up with the anchor along that side.</summary>
    public PopupAlignment Alignment { get; init; }

    /// <summary>The distance between the anchor and the content, in logical pixels.</summary>
    public float Gap { get; init; }

    /// <summary>
    /// A shift of the content from where <see cref="Side"/>, <see cref="Alignment"/> and <see cref="Gap"/> put it, in
    /// logical pixels, x to the right and y down (physical), applied before the platform's adjustments look at the work
    /// area; zero by default. A drop-down that opens over its anchor with its selected item on the anchor shifts itself
    /// up by that item's offset; a submenu that overlaps its parent menu shifts itself back by the parent's padding.
    /// Wayland's <c>xdg_positioner.set_offset</c> is the same thing.
    /// </summary>
    public Point Offset { get; init; }

    /// <summary>
    /// Room around the content on every side, in logical pixels, which is part of the popup's surface but not of
    /// its content: where the core draws the content's shadow. Placement and adjustments apply to the content; the
    /// surface is the content grown by this margin, and <see cref="IPlatformWindow.Size"/> is the surface's size.
    /// The platform delivers pointer input in the margin to the popup as anywhere else; the core passes it on to the
    /// owner, so that what lies under a shadow can still be hovered and pressed.
    /// </summary>
    public float Margin { get; init; }

    /// <summary>What the platform may do to keep the popup on screen. <see cref="PopupAdjustments.All"/> by default.</summary>
    public PopupAdjustments Adjustments { get; init; }

    /// <summary>
    /// Whether the surface is opaque. The default, <see langword="false"/>, gives a surface with alpha that the core
    /// clears to transparent, so that the content can have rounded corners and a shadow in <see cref="Margin"/>, and
    /// what is behind shows through elsewhere.
    /// </summary>
    public bool Opaque { get; init; }

    /// <summary>
    /// Whether the popup is light-dismissed (<see cref="PopupOptions.LightDismiss"/>): a menu, a flyout or a drop-down,
    /// which goes away on a press anywhere outside it, as opposed to a tooltip or a teaching tip, which stays until the
    /// core closes it. <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    /// A platform that sees presses outside the application only through a grab takes one for a light-dismissed popup
    /// and never for another: Wayland grabs (<c>xdg_popup.grab</c>), so that the compositor dismisses the popup
    /// (<c>popup_done</c>) on a press on another client, a panel or the desktop; X11 grabs the pointer while the popup is
    /// shown. Either reports the dismissal through <see cref="IWindowEvents.OnCloseRequested"/> as any other. A grab never
    /// takes the keyboard focus from the owner (see <see cref="IPlatformPopup"/>), and where a grab is not possible (no
    /// input event to name, or a light-dismissed popup opened from one that is not) the popup opens without one and is
    /// dismissed as before. Platforms that already see such presses without a grab (Windows, macOS, the web) ignore the
    /// flag.
    /// </remarks>
    public bool LightDismiss { get; init; }

    /// <inheritdoc/>
    public bool Equals(PopupRequest other) =>
        Anchor == other.Anchor && Size == other.Size && Side == other.Side && Alignment == other.Alignment && Gap.Equals(other.Gap) &&
        Margin.Equals(other.Margin) && Adjustments == other.Adjustments && Opaque == other.Opaque && Offset == other.Offset &&
        LightDismiss == other.LightDismiss;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PopupRequest other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(HashCode.Combine(Anchor, Size, (int)Side, (int)Alignment, Gap, Margin, (int)Adjustments, Opaque), Offset, LightDismiss);

    /// <summary>Whether two requests are equal.</summary>
    public static bool operator ==(PopupRequest left, PopupRequest right) => left.Equals(right);

    /// <summary>Whether two requests differ.</summary>
    public static bool operator !=(PopupRequest left, PopupRequest right) => !left.Equals(right);
}

/// <summary>Where a popup's content went: its bounds and the side of the anchor it ended up on.</summary>
public readonly struct PopupPlacement : IEquatable<PopupPlacement>
{
    /// <summary>Creates a placement.</summary>
    /// <param name="Bounds">The content's bounds (without the margin).</param>
    /// <param name="Side">The side it ended up on, after any flip.</param>
    public PopupPlacement(Rect Bounds, PopupSide Side)
    {
        this.Bounds = Bounds;
        this.Side = Side;
    }

    /// <summary>
    /// The content's bounds, without the margin. From <see cref="IPlatformPopup.Placement"/>, in logical pixels relative
    /// to the owner's content; from <see cref="PopupPositioner.Place"/>, in the units of its arguments.
    /// </summary>
    public Rect Bounds { get; init; }

    /// <summary>The side it ended up on, after any flip.</summary>
    public PopupSide Side { get; init; }

    /// <inheritdoc/>
    public bool Equals(PopupPlacement other) => Bounds == other.Bounds && Side == other.Side;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PopupPlacement other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Bounds, (int)Side);

    /// <summary>Whether two placements are equal.</summary>
    public static bool operator ==(PopupPlacement left, PopupPlacement right) => left.Equals(right);

    /// <summary>Whether two placements differ.</summary>
    public static bool operator !=(PopupPlacement left, PopupPlacement right) => !left.Equals(right);
}

/// <summary>
/// A popup: a surface of its own, owned by another window, that never takes keyboard focus from it. Created with
/// <see cref="IPlatformWindow.CreatePopup"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Geometry.</b> <see cref="IPlatformWindow.Size"/>, <see cref="IPlatformWindow.Scale"/> and
/// <see cref="IPlatformWindow.PixelSize"/> describe the whole surface, the content grown by
/// <see cref="PopupRequest.Margin"/>; the scale is that of the screen the popup is on, which may differ from the
/// owner's. A change of size or scale (after <see cref="Place"/>, or when an adjustment shrinks the popup) is
/// reported through <see cref="IWindowEvents.OnResize"/> as for any window.
/// </para>
/// <para>
/// <b>Showing.</b> The platform shows the popup once its first frame has been presented, so that it never appears
/// empty, and keeps it above its owner. It never activates it: the owner keeps the keyboard focus and its active
/// look, and goes on receiving key presses, text and compositions, which the core passes to the popup.
/// <see cref="IPlatformWindow.IsFocused"/> is <see langword="false"/>, and the popup receives no
/// <see cref="IWindowEvents.OnFocusChanged"/>.
/// </para>
/// <para>
/// <b>Input.</b> Pointer and scroll events over the popup arrive through its own events. The text-input state
/// (<see cref="IPlatformWindow.SetTextInput"/>) is in the popup's coordinates; since the owner has the keyboard,
/// the platform moves it into the owner's coordinates and applies it there.
/// </para>
/// <para>
/// <b>Dismissal.</b> The platform calls <see cref="IWindowEvents.OnCloseRequested"/> on the popup when the system
/// dismisses it or when something happens that the core cannot see: a press outside the owner's content (its title
/// bar, another window, another application, the desktop), the owner being moved, resized or minimised, a
/// compositor's dismissal (Wayland's <c>popup_done</c>). The core sees presses in the owner's content, Escape and
/// the owner's loss of focus itself. A popup also closes, without a request, when its owner closes; the platform
/// closes child popups before their owner. Where presses on other applications and the desktop can be seen only
/// through a grab (Wayland, X11), they dismiss only a popup whose request is <see cref="PopupRequest.LightDismiss"/>.
/// </para>
/// </remarks>
public interface IPlatformPopup : IPlatformWindow
{
    /// <summary>Where the content is now, relative to the owner's content, and the side it ended up on.</summary>
    PopupPlacement Placement { get; }

    /// <summary>
    /// Moves or resizes the popup as a new request says (the anchor moved, the content changed size). The placement
    /// is resolved again from scratch; a change of size is reported through <see cref="IWindowEvents.OnResize"/>.
    /// </summary>
    void Place(in PopupRequest request);
}

/// <summary>
/// The placement rule every platform with screen coordinates applies (Windows, macOS, X11, the fake platform, an
/// in-page popup on the web), so that a popup lands in the same place on each. Wayland gives the same request to
/// the compositor's <c>xdg_positioner</c> instead, whose anchor, gravity and constraint adjustments express it.
/// </summary>
public static class PopupPositioner
{
    /// <summary>
    /// Places a popup's content next to an anchor inside a work area. All rectangles are in one unit, the platform's
    /// screen units (device pixels on Windows, points on macOS); <paramref name="unitsPerLogicalPixel"/> converts the
    /// request's logical sizes and distances into it, at the scale of the screen the popup goes on: the screen that
    /// contains the centre of the anchor, or else the one nearest to it.
    /// </summary>
    /// <param name="request">What was asked for; its <see cref="PopupRequest.Anchor"/> is not used.</param>
    /// <param name="anchor">The anchor, in screen units.</param>
    /// <param name="workArea">The work area of the screen the popup goes on (the screen without task bars, docks and menu bars).</param>
    /// <param name="unitsPerLogicalPixel">Screen units per logical pixel on that screen.</param>
    /// <param name="stepsPerUnit">
    /// The grid the bounds are put on, in steps per screen unit: 1 for whole units (device pixels on Windows and X11,
    /// points on macOS, where AppKit keeps window frames in whole points); the screen's scale for its device pixels where
    /// the units are larger and a surface may lie between them (iOS, Android, the web).
    /// </param>
    /// <returns>
    /// The content's bounds in screen units, on that grid, and the side it ended up on. The size is rounded up to it, so
    /// that the content is never given less room than it was measured to need (a size on the grid stays as it is); the
    /// position goes to the nearest step.
    /// </returns>
    /// <remarks>
    /// The rule: the content goes on the requested side at <see cref="PopupRequest.Gap"/> from the anchor, aligned as
    /// asked. If it does not fit between the anchor and the work area's edge on that side, it flips to the opposite
    /// side when that side has more room (<see cref="PopupAdjustments.Flip"/>). If it is larger than the work area in
    /// either direction, it shrinks to the work area (<see cref="PopupAdjustments.Shrink"/>); a control that wants it
    /// no longer than the room beside the anchor (a drop-down list) asks for that size itself. Finally it slides along
    /// both axes into the work area (<see cref="PopupAdjustments.Slide"/>), which makes it cover the anchor only when it
    /// fits on neither side. <see cref="PopupRequest.Offset"/> moves the content after it is aligned and before it slides.
    /// </remarks>
    public static PopupPlacement Place(in PopupRequest request, Rect anchor, Rect workArea, float unitsPerLogicalPixel, float stepsPerUnit = 1)
    {
        float k = unitsPerLogicalPixel > 0 ? unitsPerLogicalPixel : 1;
        if (!(stepsPerUnit > 0))
            stepsPerUnit = 1;
        float width = RoundUp(Math.Max(0, request.Size.Width) * k, stepsPerUnit);
        float height = RoundUp(Math.Max(0, request.Size.Height) * k, stepsPerUnit);
        float gap = request.Gap * k;
        PopupAdjustments allowed = request.Adjustments;
        PopupSide side = request.Side;
        bool vertical = side is PopupSide.Below or PopupSide.Above;
        float length = vertical ? height : width;

        if ((allowed & PopupAdjustments.Flip) != 0)
        {
            float room = Room(side, anchor, workArea, gap);
            PopupSide opposite = Opposite(side);
            float other = Room(opposite, anchor, workArea, gap);
            if (room < length && other > room)
                side = opposite;
        }

        if ((allowed & PopupAdjustments.Shrink) != 0)
        {
            width = Math.Min(width, RoundDown(Math.Max(0, workArea.Width), stepsPerUnit));
            height = Math.Min(height, RoundDown(Math.Max(0, workArea.Height), stepsPerUnit));
        }

        float x, y;
        switch (side)
        {
            case PopupSide.Below:
                y = anchor.Bottom + gap;
                x = Align(anchor.X, anchor.Width, width, request.Alignment);
                break;
            case PopupSide.Above:
                y = anchor.Y - gap - height;
                x = Align(anchor.X, anchor.Width, width, request.Alignment);
                break;
            case PopupSide.Right:
                x = anchor.Right + gap;
                y = Align(anchor.Y, anchor.Height, height, request.Alignment);
                break;
            default:
                x = anchor.X - gap - width;
                y = Align(anchor.Y, anchor.Height, height, request.Alignment);
                break;
        }

        x += request.Offset.X * k;
        y += request.Offset.Y * k;
        if ((allowed & PopupAdjustments.Slide) != 0)
        {
            x = Clamp(x, workArea.X, workArea.Right - width);
            y = Clamp(y, workArea.Y, workArea.Bottom - height);
        }

        return new PopupPlacement(new Rect(Round(x, stepsPerUnit), Round(y, stepsPerUnit), width, height), side);
    }

    // A surface is whole steps large and lies on one. A value within float error of a step is on it.

    private static float RoundUp(float value, float stepsPerUnit) =>
        MathF.Ceiling(value * stepsPerUnit - Fit.Slack(value * stepsPerUnit)) / stepsPerUnit;

    private static float RoundDown(float value, float stepsPerUnit) =>
        MathF.Floor(value * stepsPerUnit + Fit.Slack(value * stepsPerUnit)) / stepsPerUnit;

    private static float Round(float value, float stepsPerUnit) =>
        MathF.Floor(value * stepsPerUnit + 0.5f + Fit.Slack(value * stepsPerUnit)) / stepsPerUnit;

    /// <summary>The opposite side.</summary>
    public static PopupSide Opposite(PopupSide side) => side switch
    {
        PopupSide.Below => PopupSide.Above,
        PopupSide.Above => PopupSide.Below,
        PopupSide.Left => PopupSide.Right,
        _ => PopupSide.Left,
    };

    private static float Room(PopupSide side, Rect anchor, Rect area, float gap) => side switch
    {
        PopupSide.Below => area.Bottom - anchor.Bottom - gap,
        PopupSide.Above => anchor.Y - gap - area.Y,
        PopupSide.Right => area.Right - anchor.Right - gap,
        _ => anchor.X - gap - area.X,
    };

    private static float Align(float start, float extent, float size, PopupAlignment alignment) => alignment switch
    {
        PopupAlignment.Center => start + (extent - size) / 2,
        PopupAlignment.Trailing => start + extent - size,
        _ => start,
    };

    // Prefers the start edge when the popup is larger than the area.
    private static float Clamp(float value, float min, float max) => value > max ? Math.Max(min, max) : Math.Max(value, min);
}
