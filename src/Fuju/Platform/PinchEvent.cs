using Fuju.Input;

namespace Fuju.Platform;

/// <summary>
/// A trackpad's pinch or rotation, as the system recognises it (macOS' magnify and rotate gestures, a pinch or rotation
/// on an iPad's trackpad, Wayland's pointer gestures, Safari's gesture events). A touch screen's fingers are not reported
/// this way: they arrive as pointer events, and the core recognises their pinch itself. A system that recognises the
/// pinch and the rotation as two gestures reports them as one: it starts with the first and ends with the last.
/// </summary>
public readonly struct PinchEvent : IEquatable<PinchEvent>
{
    /// <summary>Creates a pinch event.</summary>
    /// <param name="Phase">Where the pinch is; a system that does not report its end ends it with the next other event.</param>
    /// <param name="Position">The pointer, in logical pixels relative to the top-left of the window's content.</param>
    /// <param name="Scale">
    /// The magnification since the pinch began: 1 at the start, above 1 as the fingers spread. A system that reports
    /// steps (macOS' <c>magnification</c>) adds them up.
    /// </param>
    /// <param name="Rotation">
    /// How far the fingers have turned since the pinch began, in radians, clockwise on the screen: 0 at the start. A system
    /// that reports steps (macOS' <c>rotation</c>, Wayland's) adds them up.
    /// </param>
    public PinchEvent(PinchPhase Phase, Point Position, float Scale, float Rotation = 0)
    {
        this.Phase = Phase;
        this.Position = Position;
        this.Scale = Scale;
        this.Rotation = Rotation;
    }

    /// <summary>Where the pinch is.</summary>
    public PinchPhase Phase { get; init; }

    /// <summary>The pointer, in logical pixels relative to the top-left of the window's content.</summary>
    public Point Position { get; init; }

    /// <summary>The magnification since the pinch began: 1 at the start, above 1 as the fingers spread.</summary>
    public float Scale { get; init; }

    /// <summary>How far the fingers have turned since the pinch began, in radians, clockwise on the screen.</summary>
    public float Rotation { get; init; }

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
    public bool Equals(PinchEvent other) =>
        Phase == other.Phase && Position.Equals(other.Position) && Scale.Equals(other.Scale) && Rotation.Equals(other.Rotation) &&
        _timeTicks == other._timeTicks;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PinchEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Phase, Position, Scale, Rotation, _timeTicks);

    /// <summary>Whether two events are equal.</summary>
    public static bool operator ==(PinchEvent left, PinchEvent right) => left.Equals(right);

    /// <summary>Whether two events differ.</summary>
    public static bool operator !=(PinchEvent left, PinchEvent right) => !left.Equals(right);
}
