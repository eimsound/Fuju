namespace Fuju.Platform;

/// <summary>Where a scroll event falls in a gesture, for devices that report gestures.</summary>
public enum ScrollPhase : byte
{
    /// <summary>
    /// Not part of a gesture: a mouse wheel notch, or a device or platform that reports no phases.
    /// </summary>
    None,

    /// <summary>Fingers touched the surface; a gesture may follow. Scrollers stop any animation in progress.</summary>
    MayBegin,

    /// <summary>The gesture (or its momentum) started.</summary>
    Began,

    /// <summary>The gesture (or its momentum) continues.</summary>
    Changed,

    /// <summary>The gesture (or its momentum) ended.</summary>
    Ended,

    /// <summary>The gesture was cancelled, or fingers that touched without moving were lifted.</summary>
    Cancelled,
}

/// <summary>A wheel or trackpad scroll delivered to a window.</summary>
/// <remarks>
/// <para>
/// The delta is how far the content should scroll, in logical pixels, with the sign convention of the
/// W3C <c>WheelEvent</c>: positive <see cref="DeltaY"/> scrolls towards the end of the content (the
/// content moves up), positive <see cref="DeltaX"/> scrolls to the right. The system's direction
/// preference ("natural" scrolling) is already applied.
/// </para>
/// <para>
/// A precise delta comes from a device that reports continuous movement (a trackpad, a free-spinning
/// wheel); scrollers apply it directly. An imprecise delta comes from a wheel that moves in notches; the
/// platform has converted the notches to pixels with its own line height, and scrollers may animate the
/// change instead of jumping.
/// </para>
/// <para>
/// A trackpad gesture reports <see cref="ScrollPhase.Began"/>, then <see cref="ScrollPhase.Changed"/>,
/// then <see cref="ScrollPhase.Ended"/>; if the system adds momentum afterwards, the momentum events
/// follow with <see cref="IsMomentum"/> set and their own <c>Began</c>, <c>Changed</c> and <c>Ended</c>.
/// </para>
/// </remarks>
public readonly struct ScrollEvent : IEquatable<ScrollEvent>
{
    /// <summary>Creates a scroll event.</summary>
    /// <param name="Position">The pointer position, in logical pixels relative to the top-left of the window's content.</param>
    /// <param name="DeltaX">How far to scroll horizontally, in logical pixels; positive scrolls right.</param>
    /// <param name="DeltaY">How far to scroll vertically, in logical pixels; positive scrolls down.</param>
    public ScrollEvent(Point Position, float DeltaX, float DeltaY)
    {
        this.Position = Position;
        this.DeltaX = DeltaX;
        this.DeltaY = DeltaY;
    }

    /// <summary>The pointer position, in logical pixels relative to the top-left of the window's content.</summary>
    public Point Position { get; init; }

    /// <summary>How far to scroll horizontally, in logical pixels; positive scrolls right.</summary>
    public float DeltaX { get; init; }

    /// <summary>How far to scroll vertically, in logical pixels; positive scrolls down.</summary>
    public float DeltaY { get; init; }

    /// <summary>Whether the delta is continuous (trackpad) rather than converted from wheel notches.</summary>
    public bool IsPrecise { get; init; }

    /// <summary>Where this event falls in a gesture; <see cref="ScrollPhase.None"/> outside gestures.</summary>
    public ScrollPhase Phase { get; init; }

    /// <summary>Whether the system generated this event as momentum after the fingers left the surface.</summary>
    public bool IsMomentum { get; init; }

    /// <summary>The modifiers held.</summary>
    public KeyModifiers Modifiers { get; init; }

    /// <summary>
    /// When the system says the event happened, on the clock of the timestamps <see cref="IWindowEvents.OnFrame"/> gives,
    /// or zero where the platform does not say (<see cref="PointerEvent.Time"/>).
    /// </summary>
    public TimeSpan Time
    {
        get => new(_timeTicks);
        init => _timeTicks = value.Ticks;
    }

    private readonly long _timeTicks;

    /// <inheritdoc/>
    public bool Equals(ScrollEvent other) =>
        Position.Equals(other.Position) && DeltaX.Equals(other.DeltaX) && DeltaY.Equals(other.DeltaY) &&
        IsPrecise == other.IsPrecise && Phase == other.Phase && IsMomentum == other.IsMomentum && Modifiers == other.Modifiers &&
        _timeTicks == other._timeTicks;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ScrollEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Position, DeltaX, DeltaY, IsPrecise, (int)Phase, IsMomentum, (int)Modifiers, _timeTicks);

    /// <summary>Whether two events are equal.</summary>
    public static bool operator ==(ScrollEvent left, ScrollEvent right) => left.Equals(right);

    /// <summary>Whether two events differ.</summary>
    public static bool operator !=(ScrollEvent left, ScrollEvent right) => !left.Equals(right);
}

/// <summary>
/// Parameters that shape the smooth glide of discrete mouse-wheel notches on a platform: base and minimum
/// durations (shorter on fast repeated flicks via inverse-delta scaling), launch slope of the monotonic cubic
/// Hermite easing (0 to 3, where 3 is cubic ease-out), and the minimum slope kept when continuing in the same
/// direction.
/// </summary>
public readonly struct ScrollProfile : IEquatable<ScrollProfile>
{
    /// <summary>Creates a wheel scroll profile.</summary>
    /// <param name="BaseDurationMs">Duration in milliseconds for a single notch (100 px reference).</param>
    /// <param name="MinDurationMs">Minimum duration in milliseconds when rapid notches accumulate to <paramref name="FastDistance"/>.</param>
    /// <param name="FastDistance">Remaining distance in logical pixels at which the duration reaches <paramref name="MinDurationMs"/>.</param>
    /// <param name="LaunchSlope">Initial normalized slope (0 to 3; 3 is cubic ease-out) when launching from rest.</param>
    /// <param name="MinContinuationSlope">Minimum normalized slope (0 to 3) kept when extending an active glide in the same direction.</param>
    public ScrollProfile(float BaseDurationMs, float MinDurationMs, float FastDistance, float LaunchSlope, float MinContinuationSlope)
    {
        this.BaseDurationMs = BaseDurationMs;
        this.MinDurationMs = MinDurationMs;
        this.FastDistance = FastDistance;
        this.LaunchSlope = LaunchSlope;
        this.MinContinuationSlope = MinContinuationSlope;
    }

    /// <summary>Duration in milliseconds for a single notch (up to 100 logical pixels).</summary>
    public float BaseDurationMs { get; init; }

    /// <summary>Minimum duration in milliseconds under rapid repeated wheel notches.</summary>
    public float MinDurationMs { get; init; }

    /// <summary>Remaining distance in logical pixels at which the duration reaches <see cref="MinDurationMs"/>.</summary>
    public float FastDistance { get; init; }

    /// <summary>Normalized initial slope (0 to 3; 3 is cubic ease-out) when launching from rest.</summary>
    public float LaunchSlope { get; init; }

    /// <summary>Minimum normalized slope (0 to 3) kept when retargeting an active glide in the same direction.</summary>
    public float MinContinuationSlope { get; init; }

    // Source: Chromium cc/animation/scroll_offset_animation_curve.cc kImpulse/kInverseDelta personality contributed by Microsoft Edge for Windows wheel feel.
    /// <summary>Windows mouse-wheel feel (impulse ease-out, 220 ms scaling down to 150 ms under rapid flicks).</summary>
    public static ScrollProfile Windows => new(220f, 150f, 600f, 2.4f, 0.75f);

    // Ours: AppKit NSScrollView discrete mouse-wheel smoothing constants are undocumented; kept short and crisp while trackpads stream native momentum.
    /// <summary>macOS discrete mouse-wheel feel (crisp 120 ms scaling down to 85 ms).</summary>
    public static ScrollProfile MacOS => new(120f, 85f, 400f, 2.8f, 0.85f);

    // Source: GTK4 GtkScrolledWindow ease-out-cubic (1 - (1 - u)^3) wheel deceleration combined with Chromium kInverseDelta duration scaling.
    /// <summary>Linux mouse-wheel feel (cubic ease-out, 180 ms scaling down to 125 ms under rapid flicks).</summary>
    public static ScrollProfile Linux => new(180f, 125f, 500f, 3.0f, 0.75f);

    /// <summary>The default wheel profile when a platform specifies none (<see cref="Windows"/>).</summary>
    public static ScrollProfile Default => Windows;

    /// <summary>Inverse-delta duration in seconds for a glide covering <paramref name="distance"/> logical pixels.</summary>
    internal float DurationSeconds(float distance)
    {
        float t = Math.Clamp((MathF.Abs(distance) - 100f) / MathF.Max(1f, FastDistance - 100f), 0f, 1f);
        float ms = MathF.Max(1f, BaseDurationMs + ((MinDurationMs - BaseDurationMs) * t));
        return ms * 0.001f;
    }

    /// <inheritdoc/>
    public bool Equals(ScrollProfile other) =>
        BaseDurationMs.Equals(other.BaseDurationMs) &&
        MinDurationMs.Equals(other.MinDurationMs) &&
        FastDistance.Equals(other.FastDistance) &&
        LaunchSlope.Equals(other.LaunchSlope) &&
        MinContinuationSlope.Equals(other.MinContinuationSlope);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ScrollProfile other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(BaseDurationMs, MinDurationMs, FastDistance, LaunchSlope, MinContinuationSlope);

    /// <summary>Whether two profiles are equal.</summary>
    public static bool operator ==(ScrollProfile left, ScrollProfile right) => left.Equals(right);

    /// <summary>Whether two profiles differ.</summary>
    public static bool operator !=(ScrollProfile left, ScrollProfile right) => !left.Equals(right);
}

/// <summary>What a scrolling container shows when a finger drags or flings its content past an edge.</summary>
public enum TouchOverscroll : byte
{
    /// <summary>Nothing: the content stops at the edge. The default, and the desktop systems'.</summary>
    None,

    /// <summary>
    /// The content follows the finger past the edge, ever more slowly, and springs back when the finger lifts; a fling
    /// that reaches the edge carries on past it and springs back. As on iOS.
    /// </summary>
    Bounce,

    /// <summary>
    /// The content stretches along the drag from the edge it is pulled past, more slowly the further the finger goes,
    /// and springs back when the finger lifts; a fling that reaches the edge stretches it and springs back. As on
    /// Android 12 and later.
    /// </summary>
    Stretch,
}
