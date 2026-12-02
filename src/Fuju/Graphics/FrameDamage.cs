namespace Fuju.Graphics;

/// <summary>
/// What a frame changes on a window's surface, which the window works out and hands to
/// <see cref="IRenderer.Render(Scene, Color, FrameDamage)"/>: nothing, everything, or some rectangles; and what changed
/// since any of the last few frames, for a renderer that draws into one of several buffers in turn.
/// </summary>
/// <remarks>
/// <para>
/// Frames that change something are numbered from one (<see cref="Frame"/>); a frame that changes nothing keeps the number
/// of the last and is not presented. A renderer remembers, for whatever it draws into (a texture it keeps, each of a swap
/// chain's buffers, each drawable it has seen), the number of the frame that holds, and asks <see cref="TryGetSince"/>
/// what to draw again there: the rectangles that changed since, or nothing to know, and then everything. Asking by number
/// keeps a renderer right whatever frames it dropped.
/// </para>
/// <para>
/// The rectangles are disjoint, within the surface and never empty, and hold everything a primitive drawn in them reads:
/// a backdrop blur on the surface that any of them draws lies wholly in that one. Drawing every primitive confined to them,
/// over a buffer that holds the frame asked about, must give the pixels of drawing the whole frame.
/// </para>
/// <para>A value is valid only during the call it is passed to; the spans it returns, until its next call.</para>
/// </remarks>
public readonly ref struct FrameDamage
{
    private readonly DamageTracker? _tracker;

    internal FrameDamage(DamageTracker tracker) => _tracker = tracker;

    /// <summary>The number of this frame, or of the last that changed something if this one changes nothing; zero when unknown.</summary>
    public long Frame => _tracker?.Frame ?? 0;

    /// <summary>Whether the frame draws exactly what the last one did: nothing is to be drawn or presented.</summary>
    public bool IsUnchanged => _tracker is { LastKind: DamageKind.None };

    /// <summary>Whether every pixel may have changed (the first frame, a resize, a new theme): everything is drawn.</summary>
    public bool IsWhole => _tracker is null || _tracker.LastKind == DamageKind.Full;

    /// <summary>What changed since the last frame that changed something; empty if the frame is unchanged or whole.</summary>
    public ReadOnlySpan<PixelRect> Rects => _tracker is { LastKind: DamageKind.Partial } tracker ? tracker.Rects : default;

    /// <summary>
    /// What changed since the frame numbered <paramref name="frame"/>: true with the rectangles (none if it is this frame),
    /// or false if that frame is not known any more (too old, or before a whole frame), or the change covers most of the
    /// surface: then everything is drawn.
    /// </summary>
    /// <param name="frame">The number of the frame the buffer to draw into holds.</param>
    /// <param name="rects">The rectangles to draw again there.</param>
    public bool TryGetSince(long frame, out ReadOnlySpan<PixelRect> rects)
    {
        if (_tracker is null)
        {
            rects = default;
            return false;
        }

        return _tracker.TryGetSince(frame, out rects);
    }
}
