# `Fuju.Animation`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`Animated`](#animated) | Creates `Animation.Animated` values of the framework's types. |
| [`Animated<T>`](#animatedt) | A value driven by animations: the explicit counterpart of implicit transitions, for motion the code controls frame by frame (following a gesture, an interruptible spring, a sequence of keyframes). |
| [`AnimationClock`](#animationclock) | Advances the animations of one window from its frame timestamps: each window has one (`WindowHost.Clock`). A clock with nothing running costs nothing and asks for no frame; while something runs, the window asks for a frame after every frame. |
| [`AnimationConverter<T>`](#animationconvertert) | Turns values of a type into up to four floats and back, which is all an animation needs: tweens interpolate the floats linearly, springs move each one on its own. |
| [`AnimationConverters`](#animationconverters) | The converters of the framework's value types. |
| [`Easing`](#easing) | Maps the elapsed fraction of an animation (0 to 1) to the fraction of the way from its start to its target: linear, or a CSS-style cubic Bézier curve through (0, 0), (X1, Y1), (X2, Y2) and (1, 1). |
| [`IAnimator`](#ianimator) | Something a window's clock advances once per frame while it runs: a node that animates its own drawing (a progress ring) or a behaviour that waits for a moment. Start it with `AnimationClock.Add` on the clock of the node's window (`node.WindowHost.Clock`); the clock asks the window for frames while anything runs. |
| [`Keyframes<T>`](#keyframest) | Keyframes: a sequence of values to pass through over a total duration, each reached at a fraction of it along its own curve. The animation starts from wherever the value is when it is played. |
| [`Motion`](#motion) | A duration with an easing curve: how a tween animates. |
| [`Spring`](#spring) | A damped spring: an animation without a fixed duration that keeps its velocity when it is retargeted, for gestures and interruptible motion. |
| [`Track`](#track) | One running animation of up to four floats: what `Animation.Animated` and a node's transitions are made of, and what a node that animates its own drawing keeps, advanced by its frame callback (`Animation.IAnimator`) with nothing allocated. A value of another type is animated as up to four floats (`Animation.AnimationConverter`). |

## Animated

`static class Animated`

Creates `Animation.Animated` values of the framework's types.

**Methods**

- `static Animated<Color> Create(Color initial, AnimationClock? clock = null)`: An animated colour, interpolated in premultiplied sRGB.
- `static Animated<CornerRadii> Create(CornerRadii initial, AnimationClock? clock = null)`: Animated corner radii.
- `static Animated<Edges> Create(Edges initial, AnimationClock? clock = null)`: Animated edges.
- `static Animated<Insets> Create(Insets initial, AnimationClock? clock = null)`: Animated direction-relative insets, such as padding: `.Padding(() => padding.Value)`.
- `static Animated<Point> Create(Point initial, AnimationClock? clock = null)`: An animated point.
- `static Animated<RelativeCornerRadii> Create(RelativeCornerRadii initial, AnimationClock? clock = null)`: Animated direction-relative corner radii: `.CornerRadius(() => radii.Value)`.
- `static Animated<Size> Create(Size initial, AnimationClock? clock = null)`: An animated size.
- `static Animated<float> Create(float initial, AnimationClock? clock = null)`: An animated float.


## Animated<T>

`sealed class Animated<T> : Observable, IAnimator`

A value driven by animations: the explicit counterpart of implicit transitions, for motion the code controls frame by frame (following a gesture, an interruptible spring, a sequence of keyframes).

**Constructors**

- `Animated(T initial, AnimationConverter<T> converter, AnimationClock? clock = null)`: Creates an animated value.

**Properties**

- `AnimationClock? Clock { get; }`: The clock that advances this value, if any.
- `T Target { get; }`: Where the value is heading: the last target, or the value itself when nothing runs.
- `T Value { get; }`: The current value. Reading it is tracked. To jump to a value, use `Animated`.
- `Vector4 Velocity { get; }`: The current velocity in units per second, matching the vector layout of `Animation.AnimationConverter`.
- `bool IsRunning { get; }`: Whether an animation is running.

**Methods**

- `Task<bool> AnimateTo(T target, Motion motion, CancellationToken cancellationToken = default)`: Animates to a target along a duration and curve.
- `Task<bool> AnimateTo(T target, Spring spring, CancellationToken cancellationToken = default)`: Animates to a target on a spring, keeping the current velocity.
- `Task<bool> AnimateTo(T target, Spring spring, Vector4 initialVelocity, CancellationToken cancellationToken = default)`: Animates to a target on a spring that starts with `initialVelocity` instead of the current velocity: a gesture's velocity when the spring takes over from a drag or a fling. It runs even from the target itself while the velocity is not zero.
- `Task<bool> Play(Keyframes<T> keyframes, CancellationToken cancellationToken = default)`: Plays keyframes from the current value; the target is the last keyframe's value.
- `Task<bool> Repeat(Keyframes<T> keyframes, CancellationToken cancellationToken = default)`: Plays keyframes over and over until something stops, snaps, replaces or cancels it: the first cycle from the current value, every later one from the last keyframe's value, so a loop whose first keyframe is at 0 starts each cycle there. For motion with no end, such as an indeterminate progress indicator or a pulse.
- `void SnapTo(T value)`: Stops any animation and sets the value.
- `void Stop()`: Stops any animation where it is.


## AnimationClock

`sealed class AnimationClock`

Advances the animations of one window from its frame timestamps: each window has one (`WindowHost.Clock`). A clock with nothing running costs nothing and asks for no frame; while something runs, the window asks for a frame after every frame.

**Constructors**

- `AnimationClock()`: Creates a clock that is advanced by hand.

**Properties**

- `TimeSpan Now { get; }`: The timestamp of the last frame.
- `bool IsRunning { get; }`: Whether any animation is running.
- `bool ReducesMotion { get; set; }`: Whether animations jump to their end: what the system's reduced-motion setting asks for. A window's clock follows `AppTheme.ReducesMotion` and the system setting.
- `int RunningCount { get; }`: The number of animations running.

**Methods**

- `bool IsAnimating(IAnimator animator)`: Whether an animator is running on this clock.
- `void Add(IAnimator animator)`: Starts advancing an animator, if it is not already; the window asks for a frame if nothing was running.
- `void Advance(TimeSpan now)`: Advances every running animation to a frame's time.
- `void Remove(IAnimator animator)`: Stops advancing an animator, if it was running.


## AnimationConverter<T>

`sealed class AnimationConverter<T>`

Turns values of a type into up to four floats and back, which is all an animation needs: tweens interpolate the floats linearly, springs move each one on its own.

**Constructors**

- `AnimationConverter(Func<T, Vector4> toVector, Func<Vector4, T> fromVector)`: Creates a converter from two functions, which should be static lambdas.

**Methods**

- `T FromVector(Vector4 vector)`: The value the floats stand for.
- `Vector4 ToVector(T value)`: The value as floats.


## AnimationConverters

`static class AnimationConverters`

The converters of the framework's value types.

**Properties**

- `static AnimationConverter<Color> Color { get; }`: A colour, in premultiplied sRGB (see `Animation.AnimationConverter`).
- `static AnimationConverter<CornerRadii> CornerRadii { get; }`: Physical corner radii: top-left, top-right, bottom-right and bottom-left.
- `static AnimationConverter<Edges> Edges { get; }`: Physical edges: left, top, right and bottom.
- `static AnimationConverter<Insets> Insets { get; }`: Direction-relative insets (padding, border widths): start, top, end and bottom.
- `static AnimationConverter<Point> Point { get; }`: A point.
- `static AnimationConverter<RelativeCornerRadii> RelativeCornerRadii { get; }`: Direction-relative corner radii: top-start, top-end, bottom-end and bottom-start.
- `static AnimationConverter<Size> Size { get; }`: A size.
- `static AnimationConverter<float> Float { get; }`: A single float.


## Easing

`readonly struct Easing : IEquatable<Easing>`

Maps the elapsed fraction of an animation (0 to 1) to the fraction of the way from its start to its target: linear, or a CSS-style cubic Bézier curve through (0, 0), (X1, Y1), (X2, Y2) and (1, 1).

**Properties**

- `bool IsLinear { get; }`: Whether this is the linear curve.
- `static Easing FastOutSlowIn { get; }`: Fluent's "fast out, slow in", `cubic-bezier(0, 0, 0, 1)`: entrances and direct exits.
- `static Easing Linear { get; }`: Constant speed. Also `default(Easing)`.
- `static Easing PointToPoint { get; }`: Fluent's point-to-point curve for elements that move, `cubic-bezier(0.55, 0.55, 0, 1)`.
- `static Easing SlowOutFastIn { get; }`: Fluent's "slow out, fast in", `cubic-bezier(1, 0, 1, 1)`: gentle exits.

**Methods**

- `bool Equals(Easing other)`: (Inherited documentation.)
- `float Evaluate(float fraction)`: Evaluates the curve at an elapsed fraction, which is clamped to 0 to 1.
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Easing CubicBezier(float x1, float y1, float x2, float y2)`: A cubic Bézier curve, as CSS's `cubic-bezier(x1, y1, x2, y2)`.

**Operators**

- `static bool operator !=(Easing left, Easing right)`: Whether two curves differ.
- `static bool operator ==(Easing left, Easing right)`: Whether two curves are equal.


## IAnimator

`interface IAnimator`

Something a window's clock advances once per frame while it runs: a node that animates its own drawing (a progress ring) or a behaviour that waits for a moment. Start it with `AnimationClock.Add` on the clock of the node's window (`node.WindowHost.Clock`); the clock asks the window for frames while anything runs.

**Methods**

- `bool Tick(TimeSpan now, bool reduceMotion)`: Advances to a frame's time. Returns whether it still runs; the clock drops it when it returns false.


## Keyframes<T>

`sealed class Keyframes<T>`

Keyframes: a sequence of values to pass through over a total duration, each reached at a fraction of it along its own curve. The animation starts from wherever the value is when it is played.

**Constructors**

- `Keyframes(TimeSpan duration)`: Creates an empty sequence lasting a duration.

**Properties**

- `TimeSpan Duration { get; }`: The total duration.
- `int Count { get; }`: The number of keyframes.

**Methods**

- `Keyframes<T> At(float at, T value, Easing easing = default)`: Adds a keyframe. Keyframes must be added in order of `at`.


## Motion

`readonly struct Motion : IEquatable<Motion>`

A duration with an easing curve: how a tween animates.

**Constructors**

- `Motion(TimeSpan Duration)`: A linear motion of a duration.
- `Motion(TimeSpan Duration, Easing Easing)`: Creates a motion.

**Properties**

- `Easing Easing { get; init; }`: The curve it follows.
- `TimeSpan Duration { get; init; }`: How long the animation takes.

**Methods**

- `bool Equals(Motion other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)
- `static Motion Milliseconds(double milliseconds, Easing easing = default)`: A motion of a number of milliseconds.

**Operators**

- `static bool operator !=(Motion left, Motion right)`: Whether two motions differ.
- `static bool operator ==(Motion left, Motion right)`: Whether two motions are equal.


## Spring

`readonly struct Spring : IEquatable<Spring>`

A damped spring: an animation without a fixed duration that keeps its velocity when it is retargeted, for gestures and interruptible motion.

**Constructors**

- `Spring(float Stiffness = 380f, float DampingRatio = 1f, float Threshold = 0.001f)`: Creates a spring.

**Properties**

- `float DampingRatio { get; init; }`: The damping ratio. Must be positive.
- `float Stiffness { get; init; }`: The spring constant per unit mass. Must be positive.
- `float Threshold { get; init; }`: How close to the target counts as there. Must be positive.
- `static Spring Bouncy { get; }`: A spring that overshoots a little before settling.
- `static Spring Default { get; }`: A critically damped spring (stiffness 380, damping ratio 1): no overshoot, about 99 % of the way to its target after a third of a second.

**Methods**

- `bool Equals(Spring other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)

**Operators**

- `static bool operator !=(Spring left, Spring right)`: Whether two springs differ.
- `static bool operator ==(Spring left, Spring right)`: Whether two springs are equal.


## Track

`struct Track`

One running animation of up to four floats: what `Animation.Animated` and a node's transitions are made of, and what a node that animates its own drawing keeps, advanced by its frame callback (`Animation.IAnimator`) with nothing allocated. A value of another type is animated as up to four floats (`Animation.AnimationConverter`).

**Fields**

- `Vector4 Value`: The current value; set it to jump there while nothing runs.

**Properties**

- `Vector4 Target { get; }`: Where the running animation ends; the last target when nothing runs.
- `Vector4 Velocity { get; }`: The current velocity in units per second; zero when idle or outside a spring.
- `bool IsActive { get; }`: Whether an animation is running.

**Methods**

- `bool Advance(TimeSpan now, bool reduceMotion)`: Advances to a time. Returns whether it is still running; when it stops, `Track.Value` is exactly the target.
- `void SnapTo(Vector4 value)`: Stops any animation and jumps to a value, which becomes the target too.
- `void StartAt(TimeSpan now)`: Makes the animation start at a time rather than at the next frame: for animations started while a frame paints, which already shows the starting value.
- `void StartSpring(Vector4 from, Vector4 to, Spring spring)`: Starts a spring from `from` to `to`, keeping the velocity of a spring still running.
- `void StartSpring(Vector4 from, Vector4 to, Spring spring, Vector4 velocity)`: Starts a spring from `from` to `to` with `velocity` (units per second) in place of any velocity it has: a gesture's velocity when a spring takes over from a drag or a fling. It runs even when `from` is `to`, until the velocity dies down.
- `void StartTween(Vector4 from, Vector4 to, Motion motion)`: Starts a tween from `from` (usually `Track.Value`) to `to`, at the next `Track.Advance`.
- `void Stop()`: Stops where it is.
