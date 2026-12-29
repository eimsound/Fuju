using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Imaging;

namespace Fuju;

/// <summary>
/// The timeline of an animated image node: which frame shows, and a wait in its window for the next change, started
/// only from a paint that drew the image, so that an image nobody sees asks for no frames. The frames are shown
/// through one bitmap of the node's own (<see cref="Bitmap"/>), whose pixels become each decoded frame's in turn
/// (<see cref="Bitmap.Show"/>): one texture per node and window, written again at each change, instead of one per frame.
/// </summary>
/// <remarks>
/// The timeline runs from the first paint on the window's frame clock (the timestamps of its frames, as every other
/// animation). A paint picks the frame for the frame's time, and sleeps in the window's <see cref="WindowDelays"/> until
/// the moment that frame ends: the window asks its platform for a frame then, and that frame marks the node for paint
/// before it paints, so a frame change lines up with the display's frames and needs no timer thread. A paint that finds
/// the image clipped away, a hidden node (not painted at all), an unmounted node or a finished animation waits for
/// nothing; the next paint that shows the image waits again, at the timeline's current position.
/// </remarks>
internal sealed class ImageAnimation : ISlottedAnimator
{
    private readonly ImageNode _node;
    private readonly Bitmap[] _frames;
    private readonly Bitmap _shown;
    private readonly int[] _durations;
    private readonly long _total;
    private readonly int _loops;
    private long _start = -1;
    private long _heldAt = -1; // When it was held (ImageNode.IsPlaying), or -1 while it plays.
    private WindowDelays? _delays;
    private long _dueAt = -1;
    private bool _stopped;
    private bool _armed;

    public ImageAnimation(ImageNode node, ImageRendition rendition)
    {
        _node = node;
        _frames = rendition.Frames;
        _shown = Bitmap.SharingPixelsOf(_frames[0]);
        _durations = rendition.Durations;
        foreach (int d in _durations)
            _total += Math.Max(1, d);
        _loops = rendition.LoopCount;
    }

    /// <summary>The frame shown by the last paint.</summary>
    public int Frame { get; private set; }

    /// <summary>The bitmap the node draws: the pixels of the frame <see cref="Current"/> picked last.</summary>
    public Bitmap Bitmap => _shown;

    /// <summary>Whether it waits for the next frame change.</summary>
    public bool IsScheduled => _armed;

    /// <inheritdoc/>
    public int ClockSlot { get; set; } = -1;

    /// <summary>
    /// Picks the frame to draw now and shows its pixels in <see cref="Bitmap"/>; arms the timer for the next change
    /// unless the animation has ended.
    /// </summary>
    public int Current(bool reduceMotion)
    {
        int frame = Pick(reduceMotion);
        _shown.Show(_frames[frame].PixelArray);
        return frame;
    }

    private int Pick(bool reduceMotion)
    {
        if (_stopped || reduceMotion)
        {
            Cancel();
            Frame = 0;
            return 0;
        }

        if (_node.Host is not { } host)
        {
            Cancel();
            Frame = 0;
            return 0;
        }

        _delays = host.Delays;
        long now = _delays.Now;
        if (_start < 0)
            _start = now;
        bool playing = _node.IsPlaying;
        if (!playing)
        {
            if (_heldAt < 0)
                _heldAt = now;
            now = _heldAt;
        }
        else if (_heldAt >= 0)
        {
            _start += now - _heldAt; // On from the frame it was held at.
            _heldAt = -1;
        }

        long elapsed = (now - _start) / TimeSpan.TicksPerMillisecond;
        long cycle = elapsed / _total;
        if (_loops > 0 && cycle >= _loops)
        {
            Cancel();
            Frame = _durations.Length - 1; // Finished: the last frame stays.
            return Frame;
        }

        long into = elapsed % _total;
        int frame = 0;
        long end = Math.Max(1, _durations[0]);
        while (into >= end && frame < _durations.Length - 1)
            end += Math.Max(1, _durations[++frame]);
        Frame = frame;
        if (playing)
            Arm(cycle * _total + end);
        else
            Cancel();
        return frame;
    }

    /// <summary>The image was clipped away: no frames until a paint shows it.</summary>
    public void Pause() => Cancel();

    /// <summary>The node left its window or shows another image.</summary>
    public void Stop()
    {
        Cancel();
        _shown.Dispose();
        _stopped = true;
    }

    /// <summary>Waits for the end of the frame showing, <paramref name="due"/> milliseconds into the timeline.</summary>
    private void Arm(long due)
    {
        if (_armed && _dueAt == due)
            return;
        _dueAt = due;
        _armed = true;
        _delays!.WakeAt(this, _start + (due * TimeSpan.TicksPerMillisecond));
    }

    private void Cancel()
    {
        if (_armed)
            _delays?.Cancel(this);
        _armed = false;
        _dueAt = -1;
    }

    /// <summary>The frame at the end of the frame showing: marks the node, which this frame paints.</summary>
    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!_stopped && _armed)
        {
            _armed = false;
            _dueAt = -1;
            _node.OnFrameDue();
        }

        return false;
    }
}
