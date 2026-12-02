using Fuju.Platform;

namespace Fuju.iOS.Input;

/// <summary>
/// Counts taps in quick succession on iOS where <see cref="UIKit.UITouch.TapCount"/> tracks single-finger taps
/// across taps and pointer/touch events unify into <see cref="PointerEvent.ClickCount"/>.
/// </summary>
internal struct ClickCounter
{
    /// <summary>The longest pause between presses of one series.</summary>
    // Source: iOS standard double-tap interval (350 ms).
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(350);

    /// <summary>How far, in logical points, a press may land from the previous one and still continue its series.</summary>
    // Source: iOS standard tap slop (10 pt).
    public const float Slop = 10;

    private TimeSpan _time;
    private Point _position;
    private PointerType _type;
    private PointerButton _button;
    private int _count;

    /// <summary>The count of a press at <paramref name="time"/>.</summary>
    public int Press(TimeSpan time, Point position, PointerType type, PointerButton button)
    {
        bool continues = _count > 0 && type == _type && button == _button && time - _time <= Interval &&
                         MathF.Abs(position.X - _position.X) <= Slop && MathF.Abs(position.Y - _position.Y) <= Slop;
        _count = continues ? _count + 1 : 1;
        _time = time;
        _position = position;
        _type = type;
        _button = button;
        return _count;
    }

    /// <summary>The count of the press a release ends; one when no active series matches.</summary>
    public readonly int Release(PointerType type, PointerButton button) =>
        _count > 0 && type == _type && button == _button ? _count : 1;
}
