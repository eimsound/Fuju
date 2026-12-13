using Fuju.Input;

namespace Fuju.Platform;

/// <summary>
/// A trackpad's pinch, as the system recognises it (macOS' magnify gesture, a pinch on an iPad's trackpad, Wayland's
/// pointer gestures, Safari's gesture events). A touch screen's fingers are not reported this way: they arrive as
/// pointer events, and the core recognises their pinch itself.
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
    public PinchEvent(PinchPhase Phase, Point Position, float Scale)
    {
        this.Phase = Phase;
        this.Position = Position;
        this.Scale = Scale;
    }

    /// <summary>Where the pinch is.</summary>
    public PinchPhase Phase { get; init; }

    /// <summary>The pointer, in logical pixels relative to the top-left of the window's content.</summary>
    public Point Position { get; init; }

    /// <summary>The magnification since the pinch began: 1 at the start, above 1 as the fingers spread.</summary>
    public float Scale { get; init; }

    /// <inheritdoc/>
    public bool Equals(PinchEvent other) => Phase == other.Phase && Position.Equals(other.Position) && Scale.Equals(other.Scale);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PinchEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Phase, Position, Scale);

    /// <summary>Whether two events are equal.</summary>
    public static bool operator ==(PinchEvent left, PinchEvent right) => left.Equals(right);

    /// <summary>Whether two events differ.</summary>
    public static bool operator !=(PinchEvent left, PinchEvent right) => !left.Equals(right);
}
