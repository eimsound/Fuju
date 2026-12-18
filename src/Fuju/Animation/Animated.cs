using System.Numerics;

namespace Fuju.Animation;

/// <summary>
/// A value driven by animations: the explicit counterpart of implicit transitions, for motion the code controls
/// frame by frame (following a gesture, an interruptible spring, a sequence of keyframes).
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// <para>
/// <see cref="Value"/> is tracked state: bind a modifier to it, <c>.Opacity(() =&gt; fade.Value)</c>, and the
/// binding runs once per frame while the value moves. A paint property (colour, opacity, translation) only
/// repaints; a layout property (<c>.Width(() =&gt; width.Value)</c>) lays out its relayout boundary every frame,
/// which costs more and is what one asks for when animating a size.
/// </para>
/// <para>
/// Every <c>AnimateTo</c> starts from the current value, so a new target mid-flight never jumps; a spring also keeps
/// its velocity. The task it returns completes when the animation ends: with <see langword="true"/> if it reached
/// its target, <see langword="false"/> if it was replaced, stopped, snapped or cancelled first. Like any task
/// awaited in a component it resumes on the UI thread, and not at all once the component is gone.
/// </para>
/// <para>
/// The value is advanced by the clock given to the constructor, or else by the clock of the first window that has to
/// do with it: the window being built when it is created, else the window of the first binding that reads
/// <see cref="Value"/>, else the window whose code starts an animation. A value created in a field initializer, before
/// its component has a window, therefore takes its clock when its binding first runs. A value no window has read or
/// animated jumps to its end, since nothing shows it. Under reduced motion
/// (<see cref="AnimationClock.ReducesMotion"/>) animations end at the next frame.
/// </para>
/// </remarks>
public sealed class Animated<T> : Observable, ISlottedAnimator
{
    private readonly AnimationConverter<T> _converter;
    private AnimationClock? _clock;
    private T _value;
    private T _target;
    private Track _track;
    private TaskCompletionSource<bool>? _completion;
    private CancellationTokenRegistration _cancellation;
    private int _slot = -1;

    /// <summary>Creates an animated value.</summary>
    /// <param name="initial">The starting value.</param>
    /// <param name="converter">How to animate values of the type; see <see cref="AnimationConverters"/>.</param>
    /// <param name="clock">The clock that advances it; by default that of the window being built.</param>
    public Animated(T initial, AnimationConverter<T> converter, AnimationClock? clock = null)
    {
        ArgumentNullException.ThrowIfNull(converter);
        _converter = converter;
        _value = initial;
        _target = initial;
        _clock = clock ?? Scope.CurrentScope?.Host?.Clock;
    }

    /// <summary>The current value. Reading it is tracked. To jump to a value, use <see cref="SnapTo"/>.</summary>
    public T Value
    {
        get
        {
            // A read from a binding (which runs with its scope current) adopts the binding's window clock.
            _clock ??= Scope.CurrentScope?.Host?.Clock;
            return Get(ref _value);
        }
    }

    /// <summary>Where the value is heading: the last target, or the value itself when nothing runs.</summary>
    public T Target => _target;

    /// <summary>Whether an animation is running.</summary>
    public bool IsRunning => _track.Active;

    /// <summary>The current velocity in units per second, matching the vector layout of <see cref="AnimationConverter{T}"/>.</summary>
    public Vector4 Velocity => _track.Velocity;

    /// <summary>The clock that advances this value, if any.</summary>
    public AnimationClock? Clock => _clock;

    int ISlottedAnimator.ClockSlot
    {
        get => _slot;
        set => _slot = value;
    }

    /// <summary>Animates to a target along a duration and curve.</summary>
    public Task<bool> AnimateTo(T target, Motion motion, CancellationToken cancellationToken = default)
    {
        Vector4 from = _converter.ToVector(_value);
        _track.StartTween(from, _converter.ToVector(target), motion);
        return Begin(target, cancellationToken);
    }

    /// <summary>Animates to a target on a spring, keeping the current velocity.</summary>
    public Task<bool> AnimateTo(T target, Spring spring, CancellationToken cancellationToken = default)
    {
        Vector4 from = _converter.ToVector(_value);
        _track.StartSpring(from, _converter.ToVector(target), spring);
        return Begin(target, cancellationToken);
    }

    /// <summary>
    /// Animates to a target on a spring that starts with <paramref name="initialVelocity"/> instead of the current
    /// velocity: a gesture's velocity when the spring takes over from a drag or a fling. It runs even from the target
    /// itself while the velocity is not zero.
    /// </summary>
    /// <param name="target">Where the spring settles.</param>
    /// <param name="spring">The spring.</param>
    /// <param name="initialVelocity">Units per second, in the vector layout of <see cref="Velocity"/>.</param>
    /// <param name="cancellationToken">Stops the animation where it is.</param>
    public Task<bool> AnimateTo(T target, Spring spring, Vector4 initialVelocity, CancellationToken cancellationToken = default)
    {
        Vector4 from = _converter.ToVector(_value);
        _track.StartSpring(from, _converter.ToVector(target), spring, initialVelocity);
        return Begin(target, cancellationToken);
    }

    /// <summary>Plays keyframes from the current value; the target is the last keyframe's value.</summary>
    public Task<bool> Play(Keyframes<T> keyframes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keyframes);
        _track.StartKeyframes(_converter.ToVector(_value), keyframes.Convert(_converter));
        return Begin(keyframes.Last, cancellationToken);
    }

    /// <summary>
    /// Plays keyframes over and over until something stops, snaps, replaces or cancels it: the first cycle from the
    /// current value, every later one from the last keyframe's value, so a loop whose first keyframe is at 0 starts each
    /// cycle there. For motion with no end, such as an indeterminate progress indicator or a pulse.
    /// </summary>
    /// <returns>
    /// A task that completes with <see langword="false"/> when the loop is stopped, snapped, replaced or cancelled. Under
    /// reduced motion the value goes to the last keyframe at the next frame and the task completes with <see langword="true"/>.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="keyframes"/> are empty or last no time.</exception>
    public Task<bool> Repeat(Keyframes<T> keyframes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keyframes);
        if (keyframes.Count == 0 || keyframes.Duration <= TimeSpan.Zero)
            throw new ArgumentException("Repeated keyframes need at least one keyframe and a duration.", nameof(keyframes));
        _track.StartKeyframes(_converter.ToVector(_value), keyframes.Convert(_converter), repeats: true);
        return Begin(keyframes.Last, cancellationToken);
    }

    /// <summary>Stops any animation and sets the value.</summary>
    public void SnapTo(T value)
    {
        Halt();
        _target = value;
        Set(ref _value, value);
    }

    /// <summary>Stops any animation where it is.</summary>
    public void Stop()
    {
        Halt();
        _target = _value;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = _track.Advance(now, reduceMotion);
        if (running)
        {
            Set(ref _value, _converter.FromVector(_track.Value));
            return true;
        }

        // Ended: land exactly on the target, not on its round trip through floats.
        Set(ref _value, _target);
        Finish(true);
        return false;
    }

    private Task<bool> Begin(T target, CancellationToken cancellationToken)
    {
        Finish(false);
        _target = target;
        _clock ??= Scope.CurrentScope?.Host?.Clock;
        var completion = new TaskCompletionSource<bool>();
        _completion = completion;

        if (_clock is null)
        {
            _track.Stop();
            Set(ref _value, target);
            Finish(true);
            return completion.Task;
        }

        if (cancellationToken.CanBeCanceled)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                Stop();
                return completion.Task;
            }

            _cancellation = cancellationToken.Register(static state => ((Animated<T>)state!).Stop(), this);
        }

        _clock.Add(this);
        return completion.Task;
    }

    private void Halt()
    {
        _track.Stop();
        _clock?.Remove(this);
        Finish(false);
    }

    private void Finish(bool reached)
    {
        TaskCompletionSource<bool>? completion = _completion;
        if (completion is null)
            return;
        _completion = null;
        _cancellation.Dispose();
        _cancellation = default;
        completion.TrySetResult(reached);
    }
}

/// <summary>Creates <see cref="Animated{T}"/> values of the framework's types.</summary>
public static class Animated
{
    /// <summary>An animated float.</summary>
    public static Animated<float> Create(float initial, AnimationClock? clock = null) => new(initial, AnimationConverters.Float, clock);

    /// <summary>An animated colour, interpolated in premultiplied sRGB.</summary>
    public static Animated<Color> Create(Color initial, AnimationClock? clock = null) => new(initial, AnimationConverters.Color, clock);

    /// <summary>An animated point.</summary>
    public static Animated<Point> Create(Point initial, AnimationClock? clock = null) => new(initial, AnimationConverters.Point, clock);

    /// <summary>An animated size.</summary>
    public static Animated<Size> Create(Size initial, AnimationClock? clock = null) => new(initial, AnimationConverters.Size, clock);

    /// <summary>Animated direction-relative insets, such as padding: <c>.Padding(() =&gt; padding.Value)</c>.</summary>
    public static Animated<Insets> Create(Insets initial, AnimationClock? clock = null) => new(initial, AnimationConverters.Insets, clock);

    /// <summary>Animated edges.</summary>
    public static Animated<Edges> Create(Edges initial, AnimationClock? clock = null) => new(initial, AnimationConverters.Edges, clock);

    /// <summary>Animated corner radii.</summary>
    public static Animated<CornerRadii> Create(CornerRadii initial, AnimationClock? clock = null) => new(initial, AnimationConverters.CornerRadii, clock);

    /// <summary>Animated direction-relative corner radii: <c>.CornerRadius(() =&gt; radii.Value)</c>.</summary>
    public static Animated<RelativeCornerRadii> Create(RelativeCornerRadii initial, AnimationClock? clock = null) => new(initial, AnimationConverters.RelativeCornerRadii, clock);
}
