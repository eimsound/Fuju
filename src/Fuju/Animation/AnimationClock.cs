using Fuju.Platform;

namespace Fuju.Animation;

/// <summary>
/// Something a window's clock advances once per frame while it runs: a node that animates its own drawing (a progress
/// ring) or a behaviour that waits for a moment. Start it with <see cref="AnimationClock.Add"/> on the clock of the node's
/// window (<c>node.WindowHost.Clock</c>); the clock asks the window for frames while anything runs.
/// </summary>
public interface IAnimator
{
    /// <summary>Advances to a frame's time. Returns whether it still runs; the clock drops it when it returns false.</summary>
    /// <param name="now">The frame's timestamp, monotonic.</param>
    /// <param name="reduceMotion">Whether animations should jump to their end (<see cref="AnimationClock.ReducesMotion"/>).</param>
    bool Tick(TimeSpan now, bool reduceMotion);
}

/// <summary>
/// An animator that says what frame rate it needs (<see cref="FrameRateCategory"/>); one that does not is an ordinary
/// animation (<see cref="FrameRateCategory.Normal"/>).
/// </summary>
internal interface IFrameRateHint
{
    /// <summary>What it needs.</summary>
    FrameRateCategory FrameRateCategory { get; }

    /// <summary>For <see cref="FrameRateCategory.Content"/>, the content's frames a second.</summary>
    float FramesPerSecond { get; }
}

/// <summary>An animator that keeps its position in its clock's list, so that adding and removing it take constant time.</summary>
internal interface ISlottedAnimator : IAnimator
{
    /// <summary>The animator's position in its clock's list, or -1 when it is not running; kept by the clock.</summary>
    int ClockSlot { get; set; }
}

/// <summary>
/// Advances the animations of one window from its frame timestamps: each window has one
/// (<see cref="WindowHost.Clock"/>). A clock with nothing running costs nothing and asks for no frame; while
/// something runs, the window asks for a frame after every frame.
/// </summary>
/// <remarks>
/// <para>
/// An animation starts at the first frame after it was started, at that frame's timestamp, and shows its starting
/// value in that frame. It ends exactly on its target in the first frame at or after its end.
/// </para>
/// <para>
/// A clock made with the public constructor belongs to no window; tests and tools advance it by hand with
/// <see cref="Advance"/>.
/// </para>
/// </remarks>
public sealed class AnimationClock
{
    private IAnimator[] _animators = new IAnimator[8];
    private int _count;
    private bool _advancing;

    /// <summary>Creates a clock that is advanced by hand.</summary>
    public AnimationClock()
    {
    }

    /// <summary>The timestamp of the last frame.</summary>
    public TimeSpan Now { get; private set; }

    /// <summary>Whether any animation is running.</summary>
    public bool IsRunning => _count > 0;

    /// <summary>The number of animations running.</summary>
    public int RunningCount => _count;

    /// <summary>
    /// Whether animations jump to their end: what the system's reduced-motion setting asks for. A window's clock
    /// follows <see cref="Theming.AppTheme.ReducesMotion"/> and the system setting.
    /// </summary>
    public bool ReducesMotion { get; set; }

    /// <summary>Called when an animation starts while nothing was running; a window asks for a frame.</summary>
    internal Action? FrameNeeded { get; set; }

    /// <summary>Advances every running animation to a frame's time.</summary>
    /// <param name="now">The frame's timestamp: monotonic, as <see cref="Platform.IWindowEvents.OnFrame"/> gives it.</param>
    public void Advance(TimeSpan now)
    {
        Now = now;
        if (_count == 0)
            return;
        _advancing = true;
        try
        {
            bool reduce = ReducesMotion;
            int i = 0;
            while (i < _count)
            {
                IAnimator animator = _animators[i];
                if (animator.Tick(now, reduce))
                {
                    i++;
                    continue;
                }

                // It may have been removed (and the list changed) by what its completion ran.
                if (i < _count && ReferenceEquals(_animators[i], animator))
                    RemoveAt(i);
            }
        }
        finally
        {
            _advancing = false;
        }
    }

    /// <summary>Starts advancing an animator, if it is not already; the window asks for a frame if nothing was running.</summary>
    public void Add(IAnimator animator)
    {
        ArgumentNullException.ThrowIfNull(animator);
        if (animator is ISlottedAnimator slotted ? slotted.ClockSlot >= 0 : IndexOf(animator) >= 0)
            return;
        bool wasIdle = _count == 0;
        if (_count == _animators.Length)
            Array.Resize(ref _animators, _count * 2);
        if (animator is ISlottedAnimator s)
            s.ClockSlot = _count;
        _animators[_count++] = animator;
        if (wasIdle && !_advancing)
            FrameNeeded?.Invoke();
    }

    /// <summary>The frames a second of an ordinary animation (<see cref="FrameRateCategory.Normal"/>).</summary>
    internal const float NormalFramesPerSecond = 60; // Source: Android's adaptive refresh rate guide, whose "Normal" rate "is often set to 60 Hz".

    /// <summary>
    /// What the running animators need together: the highest category among them, where content of a fixed rate
    /// faster than an ordinary animation's (a 120 fps video) wins over it. <paramref name="framesPerSecond"/> is the
    /// content's rate for <see cref="FrameRateCategory.Content"/>, else 0.
    /// </summary>
    internal FrameRateCategory NeededFrameRate(out float framesPerSecond)
    {
        framesPerSecond = 0;
        bool normal = false;
        for (int i = 0; i < _count; i++)
        {
            FrameRateCategory category = _animators[i] is IFrameRateHint hint ? hint.FrameRateCategory : FrameRateCategory.Normal;
            if (category == FrameRateCategory.High)
            {
                framesPerSecond = 0;
                return FrameRateCategory.High;
            }

            if (category == FrameRateCategory.Content)
                framesPerSecond = Math.Max(framesPerSecond, ((IFrameRateHint)_animators[i]).FramesPerSecond);
            else if (category == FrameRateCategory.Normal)
                normal = true;
        }

        if (normal && framesPerSecond <= NormalFramesPerSecond)
        {
            framesPerSecond = 0;
            return FrameRateCategory.Normal;
        }

        return framesPerSecond > 0 ? FrameRateCategory.Content : FrameRateCategory.None;
    }

    /// <summary>Stops advancing an animator, if it was running.</summary>
    public void Remove(IAnimator animator)
    {
        ArgumentNullException.ThrowIfNull(animator);
        int slot = IndexOf(animator);
        if (slot >= 0)
            RemoveAt(slot);
    }

    /// <summary>Whether an animator is running on this clock.</summary>
    public bool IsAnimating(IAnimator animator) => animator is not null && IndexOf(animator) >= 0;

    private int IndexOf(IAnimator animator)
    {
        if (animator is ISlottedAnimator slotted)
        {
            int slot = slotted.ClockSlot;
            return slot >= 0 && slot < _count && ReferenceEquals(_animators[slot], animator) ? slot : -1;
        }

        for (int i = 0; i < _count; i++)
        {
            if (ReferenceEquals(_animators[i], animator))
                return i;
        }

        return -1;
    }

    private void RemoveAt(int index)
    {
        if (_animators[index] is ISlottedAnimator removed)
            removed.ClockSlot = -1;
        int last = --_count;
        if (index != last)
        {
            _animators[index] = _animators[last];
            if (_animators[index] is ISlottedAnimator moved)
                moved.ClockSlot = index;
        }

        _animators[last] = null!;
    }
}
