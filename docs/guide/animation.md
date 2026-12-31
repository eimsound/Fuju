# Animation

This page covers the two ways to animate in Fuju: *transitions*, which animate a property whenever its value
changes, and *animated values* (`Animated<T>`), which code drives frame by frame. It also covers durations,
curves, springs and keyframes, nodes that animate in and out, reduced motion, and how to test animations. Read
[Styling and themes](styling.md) first: transitions animate style properties.

## Transitions

`.Transition(properties, motion)` makes a node animate the listed properties from their old value to their new one
whenever they change, whether a modifier's lambda changed them or the node entered a state such as hover:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/Examples.cs#transition -->
```csharp
public static Node Item(string label) =>
    Stack(Text(label))
        .Padding(12, 6)
        .Background(FluentColors.SubtleFillColorTransparent)
        .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
        .Transition(StyleProperties.Background, FluentMotion.ControlFaster)
        .TestId("item");
```
<!-- endsnippet -->

The background now fades over 83 milliseconds when the pointer comes and goes, as WinUI's controls do. The
properties are flags of `StyleProperties` and combine with `|`: `Background`, `BorderColor`, `Foreground`,
`Opacity`, `Translation`, `Scale`, `Rotation`, `Matrix`, `TransformOrigin`, `CornerRadii`, `BorderWidths`, `Ring` (the
focus visual) and `Shadow` (both of an elevation's shadows), and the groups `Colors` and `Transform`. The motion is a theme token (`FluentMotion.ControlFaster`), a `Motion`, a `Spring`, a spring the theme defines
(a `ThemeToken<Spring>`, below), or a `TimeSpan` for a linear change. A later transition for the same property
replaces an earlier one.

Transitions animate paint properties only: the frames repaint the node and lay nothing out. `BackgroundSizing` and
`BorderStyle` are switches and the text properties change layout, so they change at once; naming one in a transition is reported
(FUJU0107). A transition declared inside a state style (hover, pressed, focused, focus-visible, drag-over or disabled:
`.Hover(s => s.Background(...).Transition(...))`) times only the changes into that state, as a XAML visual state's
storyboard does, and wins over the node's own transition there.

A change that arrives while a transition is running starts from where the property is, not from its old value, so
nothing jumps. The built-in controls use these transitions with the durations WinUI gives each control.

## Animated values

For motion your code controls (a drawer that opens on a click, something following a gesture, a sequence of
steps), create an `Animated<T>` and bind a modifier to its `Value`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/Examples.cs#animated -->
```csharp
public sealed partial class Drawer : Component
{
    private const float Closed = 48, Open = 240;

    public Animated<float> DrawerWidth { get; private set; } = null!;

    protected override Node Build()
    {
        DrawerWidth = Animated.Create(Closed);
        return Row(
            Column(Button("Menu", Toggle)).Width(() => DrawerWidth.Value).TestId("drawer"),
            Text("Content")
        );
    }

    // 250 ms on Fluent's fast-out-slow-in curve: FluentMotion.ControlNormal.
    private void Toggle() =>
        DrawerWidth.AnimateTo(DrawerWidth.Target == Closed ? Open : Closed, Motion.Milliseconds(250, Easing.FastOutSlowIn));
}
```
<!-- endsnippet -->

`Value` is tracked state. While the value moves, the lambda that reads it, `() => DrawerWidth.Value`, runs once
per frame and writes the new width into the node. This is the one exception to the rule that animations do not
run your code: everything else on the page is advanced by the framework without re-running any lambda.

Because the width is a layout property, every frame lays out the part of the window it affects; that is what
animating a size costs, and why sizes, padding and other layout properties are animated this way rather than with
`.Transition`. Bound to a paint property instead (`.Opacity(() => fade.Value)`), the frames only repaint.

Things to know about `Animated<T>`:

- Create it in `Build()` (or in code that runs inside a window): it is advanced by the clock of the window it was
  created in. Created outside any window, its animations jump straight to their end.
- `Animated.Create` makes values of `float`, `Color` (interpolated in premultiplied sRGB, as the renderer and WinUI
  blend), `Point`, `Size`, `Insets`, `Edges`, `CornerRadii` and `RelativeCornerRadii`; `new Animated<T>(initial,
  converter)` animates any type that an `AnimationConverter<T>` turns into up to four numbers.
- `AnimateTo(target, motion)` or `AnimateTo(target, spring)` always starts from the current value, so a new target
  in mid-flight never jumps, and a spring keeps its speed. `Play(keyframes)` plays a sequence once and
  `Repeat(keyframes)` again and again, each cycle after the first from the last keyframe's value, until something
  stops it (an indeterminate progress indicator, a pulse). `SnapTo(value)` jumps and `Stop()` stops where it is. `Target` is where it is heading; `IsRunning` whether it moves.
- Each of them returns a `Task<bool>` that completes when the animation ends: `true` if it reached its target,
  `false` if something replaced, stopped or cancelled it first. `await` it to run something afterwards; like any
  `await` in a component it resumes on the UI thread, and not at all once the component is gone
  ([Asynchronous work](async.md)). A `CancellationToken` stops it.

## Durations, curves, springs and keyframes

A `Motion` is a duration and an easing curve: `Motion.Milliseconds(250, Easing.FastOutSlowIn)`, or
`new Motion(TimeSpan, Easing)`. Fluent's motions are theme tokens, from WinUI's resources and Microsoft's motion
guidance:

| Token | Duration and curve | Used for |
|---|---|---|
| `FluentMotion.ControlFaster` | 83 ms, linear | colour and opacity changes |
| `FluentMotion.ControlFast` | 167 ms, fast out slow in | |
| `FluentMotion.ControlNormal` | 250 ms, fast out slow in | entrances |
| `FluentMotion.ControlSlow` | 333 ms, fast out slow in | larger entrances |
| `FluentMotion.DirectExit` | 167 ms, fast out slow in | exits, combined with a fade |
| `FluentMotion.GentleExit` | 167 ms, slow out fast in | gentle exits |
| `FluentMotion.PointToPoint` | 250 ms, point to point | an element moving from one place to another |

The curves are on `Easing`: `Linear`, `FastOutSlowIn` (`cubic-bezier(0, 0, 0, 1)`), `SlowOutFastIn`,
`PointToPoint`, and `Easing.CubicBezier(x1, y1, x2, y2)` for any other, as CSS writes them. A theme can change a
motion token like any other (`ThemeBuilder.Set(MotionToken, Motion)`), and `MotionToken.Define` makes your own.
A design whose motion is springs keeps them as `ThemeToken<Spring>` (`new ThemeToken<Spring>(new Spring(1400, 0.9f))`),
which `.Transition`, `Style.Transition`, `.Enter`, `.Exit` and their timings take and resolve in the node's theme, and
which a theme changes with `ThemeBuilder.Set(token, spring)`: a calmer scheme for one part of the window.

A `Spring` has no fixed duration. It moves the value as a damped spring would, keeps its speed when it is given a
new target, and ends when it has settled. `Spring.Default` settles without overshooting; `Spring.Bouncy` overshoots
a little; `new Spring(stiffness, dampingRatio)` sets both (a damping ratio of 1 does not overshoot, less bounces).
Springs suit motion that follows the user, which can be interrupted at any time. Where a spring takes over from a
gesture, `AnimateTo(target, spring, initialVelocity)` starts it at the gesture's speed instead of its own, so a throw
carries on without a jolt (`Velocity` and the velocity are in the vector layout of the value's converter: x and y for a
`Point`). The overload without a velocity keeps the speed of the spring already running, for a new target mid-flight:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/Examples.cs#spring -->
```csharp
public sealed partial class Sheet : Component
{
    public Animated<Point> Offset { get; private set; } = null!;

    protected override Node Build()
    {
        Offset = Animated.Create(new Point(0, 0));
        return Stack(Text("Pull down to refresh")).Translate(() => Offset.Value);
    }

    /// <summary>Called as a drag moves, then when it ends.</summary>
    public void Follow(float y) => Offset.SnapTo(new Point(0, y));

    /// <summary>The spring starts at the speed the finger left with, in pixels per second.</summary>
    public void Release(float velocity) =>
        Offset.AnimateTo(new Point(0, 0), Spring.Bouncy, initialVelocity: new Vector4(0, velocity, 0, 0));
}
```
<!-- endsnippet -->

`Keyframes<T>` is a sequence of values over a total duration, each reached at a fraction of it along its own curve,
starting from wherever the value is when it is played:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/Examples.cs#keyframes -->
```csharp
public sealed partial class Notifications : Component
{
    [State] public partial int Count { get; set; }

    public Animated<float> Pulse { get; private set; } = null!;

    protected override Node Build()
    {
        Pulse = Animated.Create(1f);
        return Row(
            Text(() => $"{Count} new").Scale(() => Pulse.Value),
            Button("Add", Add)
        ).Gap(8);
    }

    private void Add()
    {
        Count++;
        Pulse.Play(new Keyframes<float>(TimeSpan.FromMilliseconds(300))
            .At(0.4f, 1.2f, Easing.FastOutSlowIn)
            .At(1f, 1f, Easing.FastOutSlowIn));
    }
}
```
<!-- endsnippet -->

Every animation advances on the window's frame times and is computed from them, not counted in frames, so it lasts
as long on a 120 Hz display as on a 60 Hz one. A window asks for frames only while something animates; at rest it
draws nothing.

## Entering and leaving

`.Enter(from)` and `.Exit(to)` animate a node as it appears and disappears:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/Examples.cs#enter-exit -->
```csharp
public sealed partial class Notice : Component
{
    [State] public partial bool IsOpen { get; set; } = true;

    protected override Node Build() =>
        Column(
            Button("Show or hide", () => IsOpen = !IsOpen),
            Show(() => IsOpen, () =>
                Stack(Text("An update is available"))
                    .Padding(12)
                    .Background(FluentColors.SystemFillColorAttentionBackground)
                    .Enter(s => s.Opacity(0).Translate(0, -8))
                    .Exit(s => s.Opacity(0))
                    .TestId("notice"))
        ).Gap(8);
}
```
<!-- endsnippet -->

- **Enter.** A node with `.Enter(...)` that is added to a window already on screen starts from the listed paint
  properties and animates to its own, by default with the core's `ThemeMotion.Enter` (250 ms, fast out slow in, as
  `FluentMotion.ControlNormal`). Nodes that are there when the
  window first opens do not enter.
- **Exit.** When the `Show` branch, `For` item, `Dynamic` subtree or lazy-`List` item whose root has `.Exit(...)`
  is removed, the node stays where it was, painted but out of reach of the pointer and the keyboard
  (`Node.IsExiting` is true), while it animates to the listed properties, by default with `ThemeMotion.Exit` (167 ms,
  fast out slow in, as `FluentMotion.DirectExit`).
  It is removed when the animation ends. Its scope is disposed at once, so its lambdas stop and it keeps its last
  values while it fades.
- Both take a motion token as a second argument: `.Enter(s => s.Opacity(0), FluentMotion.ControlFast)`, or a
  `Spring` or a spring token. On a spring the entrance or exit has no duration: an exit ends, and the node goes, when
  every property it animates has settled (within the spring's `Threshold` of its target and moving at less than ten
  times that per second). The node leaves focus and the semantic tree as its exit begins, whatever the motion.
  `.EnterTiming(properties, motion, delay)` and `.ExitTiming(...)` time some properties differently, as a
  storyboard times each of its animations: a popup slides over 367 ms while it fades in over 83 ms after 83 ms. They
  take a spring too, which holds its starting value through the delay.
- **Coming back.** If the condition flips back while the exit plays, nothing jumps. A `Dynamic` block that returns
  the very node that is exiting gets it back where it is, and the exit reverses from where it got to. `Show` and
  `For` build a new node, because the old one's scope is already gone, and the new node starts from the old one's
  current values instead of from its enter values. It looks the same; the state inside is new.
- An overlay's root with `.Exit(...)` plays it when `RemoveOverlay` takes the overlay away, passive from then on.
- If the window closes, or an ancestor is removed, before the exit finishes, the node goes at once.
- In a lazy `List`, items added to the source enter and removed items exit; items that are created or destroyed
  because they scrolled into or out of view do neither.

The same modifiers work on a `For` item:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/Examples.cs#for-exit -->
```csharp
public sealed partial class Downloads : Component
{
    public StateList<string> Files { get; } = ["report.pdf", "photo.jpg"];

    protected override Node Build() =>
        Column(
            For(() => Files, file => file, file =>
                Text(file)
                    .Enter(s => s.Opacity(0), FluentMotion.ControlFast)
                    .Exit(s => s.Opacity(0)))
        );
}
```
<!-- endsnippet -->

A fade is drawn through an offscreen layer, which has a cost per fading node while it runs; see
[Opacity](styling.md#opacity). Many list rows fading at once is the case where it shows.

To animate the letters of a text as they appear, one after another, rather than the whole node, reveal a range of it
with a text effect (see [Revealing text](text.md#revealing-text)).

## Reduced motion

When the user asks the system for less motion ("Animation effects" off on Windows, "Reduce motion" on macOS and iOS,
the desktop's animation setting on Linux, animations removed on Android, `prefers-reduced-motion` in a browser), every animation in Fuju jumps to its end at the next frame: transitions,
`Animated<T>` values, springs, keyframes, enter and exit animations, which then appear and disappear at once, and
text effects, which show the text's final look.
Code that awaits an animation still continues. `AppTheme.ReducesMotion = true` (or `false`) overrides the system's
setting for the application; `null`, the default, follows it.

## Theme changes

Switching between light and dark, or changing the accent, cross-fades open windows over 250 ms (`FastOutSlowIn`) by
default (`AppTheme.Transition`). Changes involving high contrast or reduced motion always apply at once, and setting
`AppTheme.Transition = default` disables the cross-fade. A node's own `.Transition(...)` still animates state changes,
not theme switches.

## Testing animations

In a test (see [Testing](testing.md)), time stands still: frames carry a timestamp that moves only when the test
moves it, so an animation runs the same way on every run. `ui.AdvanceTime(duration)` delivers a frame every 16
milliseconds of that duration; `ui.RunAnimations()` moves time on until nothing animates and returns how long that
took.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/AnimationTests.cs#test-animated -->
```csharp
[TestMethod]
public void TheDrawerOpensOverAQuarterOfASecond()
{
    using var ui = UITest.Mount(() => new Drawer());
    ui.Click(ui.FindByText("Menu"));

    ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
    float width = ui.FindByTestId("drawer").Bounds.Size.Width;
    Assert.IsTrue(width > 48 && width < 240, $"on its way: {width}");

    ui.RunAnimations(); // Moves time on until nothing runs.
    Assert.AreEqual(240, ui.FindByTestId("drawer").Bounds.Size.Width);
}
```
<!-- endsnippet -->

A transition is tested the same way, through the pixels it paints:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/AnimationTests.cs#test-transition -->
```csharp
[TestMethod]
public void TheHoverColourFadesIn()
{
    using var ui = UITest.Mount(() => Column(Transitions.Item("Inbox")));
    Pixel rest = ItemPixel(ui);

    ui.Hover(ui.FindByTestId("item"));
    ui.AdvanceTime(TimeSpan.FromMilliseconds(48)); // Part of the way through its 83 ms.
    Pixel halfway = ItemPixel(ui);

    ui.RunAnimations();
    Pixel hovered = ItemPixel(ui);
    Assert.IsTrue(halfway.R < rest.R && halfway.R > hovered.R, "halfway lies between the two");
}
```
<!-- endsnippet -->

To test reduced motion, set the appearance the test platform reports:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Animation/AnimationTests.cs#test-reduced-motion -->
```csharp
[TestMethod]
public void UnderReducedMotionAnimationsJumpToTheirEnd()
{
    using var ui = UITest.Mount(() => new Drawer());
    ui.Appearance = new SystemAppearance(IsDark: false, ReducesMotion: true);

    ui.Click(ui.FindByText("Menu"));
    ui.AdvanceTime(TimeSpan.FromMilliseconds(16)); // One frame.
    Assert.AreEqual(240, ui.FindByTestId("drawer").Bounds.Size.Width);
}
```
<!-- endsnippet -->

An animation starts at the first frame after it was started and shows its starting value in that frame, so an
animation of 250 milliseconds started by a click ends one frame later than 250 milliseconds after the click. Assert
on values at the end, after `RunAnimations()`, rather than on exact frame counts.

Next: [Windows, popups and materials](windows.md), or [Testing](testing.md).
