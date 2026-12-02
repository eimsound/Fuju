using Fuju.Platform;

namespace Fuju.Web.Input;

/// <summary>
/// Counts presses in quick succession for touch and pen, where the browser does not: pointer events carry no
/// click count, and only mouse events have one (<c>UIEvent.detail</c>, which follows the system's double-click
/// rules and which <c>fuju_web.lib.js</c> passes on for the mouse).
/// </summary>
/// <remarks>
/// A press continues a series when it comes from the same kind of device with the same button, within
/// <see cref="Interval"/> of the previous press and within <see cref="Slop"/> logical pixels of it. Pages cannot
/// read the system's double-tap interval; 500 ms is the value Windows and the browsers' own defaults use.
/// </remarks>
internal struct ClickCounter
{
    /// <summary>The longest pause between presses of one series.</summary>
    // Source: Windows default double-click time (GetDoubleClickTime, 500 ms); browsers expose no system double-tap interval to pages.
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    /// <summary>How far, in logical pixels, a press may land from the previous one and still continue its series.</summary>
    public const float Slop = 8;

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

    /// <summary>The count of the press a release ends; zero when no press is known.</summary>
    public readonly int Release(PointerType type, PointerButton button) =>
        _count > 0 && type == _type && button == _button ? _count : 0;
}

/// <summary>Maps a browser <c>wheel</c> event onto <see cref="ScrollEvent"/>.</summary>
internal static class WheelMapping
{
    /// <summary>The height of a line, in logical pixels, for wheels that report lines (Firefox on Windows and Linux).</summary>
    public const float LineHeight = 16;

    /// <summary>
    /// The scroll event of a wheel event: deltas converted to logical pixels (lines by <see cref="LineHeight"/>,
    /// pages by the window's height), precise unless the browser reported notches.
    /// </summary>
    /// <param name="position">The pointer position, in logical pixels.</param>
    /// <param name="deltaX">The event's <c>deltaX</c>.</param>
    /// <param name="deltaY">The event's <c>deltaY</c>.</param>
    /// <param name="deltaMode">The event's <c>deltaMode</c>: 0 pixels, 1 lines, 2 pages.</param>
    /// <param name="notched">Whether the wheel moved in notches (line or page mode, or a legacy <c>wheelDelta</c> in multiples of 120).</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <param name="windowHeight">The window's height in logical pixels, for page mode.</param>
    /// <remarks>
    /// Browsers report neither gesture phases nor momentum, so <see cref="ScrollEvent.Phase"/> is always
    /// <see cref="ScrollPhase.None"/>. CSS pixels are the contract's logical pixels and the W3C sign convention is
    /// the contract's; the system's "natural" direction is already applied by the browser.
    /// </remarks>
    public static ScrollEvent Map(Point position, double deltaX, double deltaY, int deltaMode, bool notched, KeyModifiers modifiers, float windowHeight)
    {
        float factor = deltaMode switch
        {
            1 => LineHeight,
            2 => windowHeight > 0 ? windowHeight : LineHeight * 20,
            _ => 1,
        };
        return new ScrollEvent(position, (float)deltaX * factor, (float)deltaY * factor)
        {
            IsPrecise = !notched,
            Phase = ScrollPhase.None,
            Modifiers = modifiers,
        };
    }
}
