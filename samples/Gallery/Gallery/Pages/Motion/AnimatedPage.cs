using Fuju.Animation;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("animated", "Animated values", PageGroup.Motion, Icon = nameof(FluentIcons.Sparkle20Regular), Order = 2,
    Description = "Animated<T> is tracked state that animations drive: bind a modifier to its Value and the binding runs once per frame while it moves. Tweens, springs that keep their velocity, keyframes, snapping and stopping, sizes, and awaited sequences.",
    Keywords = "animated animate value spring tween keyframes play snap stop retarget velocity sequence await width size color colour corner radius point")]
public sealed partial class AnimatedPage : Component
{
    protected override Node Build() => Column(
            Example<Tweens>("animated-tween", "Tween, spring and retargeting", "Press a target while the dot moves: every animation starts from where the value is, and a spring keeps its velocity."),
            Example<Colors>("animated-color", "Colours and keyframes", "Colours interpolate in premultiplied sRGB, as the renderer blends; keyframes pass through each value on their own curve."),
            Example<Shapes>("animated-shape", "Size and corner radii", "A size bound to Width and Height lays out its relayout boundary each frame; corner radii only repaint."),
            Example<Path>("animated-point", "A point along keyframes", "Animated<Point> through the corners of a square."),
            Example<Sequence>("animated-sequence", "An awaited sequence", "AnimateTo returns a task that completes when the step ends (false if it was replaced): await each step. While it runs the button is disabled."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Tweens : Component
    {
        private Animated<float> _x = null!;

        protected override Node Build()
        {
            _x = Animated.Create(-140f); // Created while building, so it runs on this window's clock.
            return Column(
                Row(
                    Button("Ease to the start", () => _ = _x.AnimateTo(-140, Motion.Milliseconds(500, Easing.FastOutSlowIn))),
                    Button("Ease to the end", () => _ = _x.AnimateTo(140, Motion.Milliseconds(500, Easing.FastOutSlowIn))),
                    Button("Spring to the start", () => _ = _x.AnimateTo(-140, Spring.Bouncy)),
                    Button("Spring to the end", () => _ = _x.AnimateTo(140, Spring.Bouncy)))
                    .Gap(8),
                Row(
                    Button("Snap to the middle", () => _x.SnapTo(0)),
                    Button("Stop", () => _x.Stop()),
                    Text(() => "x = " + _x.Value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)).Width(120))
                    .Gap(8)
                    .AlignItems(Align.Center),
                Stack(Stack().Width(24).Height(24).CornerRadius(12).Background(FluentColors.AccentFillColorDefault)
                        .Translate(() => new Point(_x.Value, 0)))
                    .AlignItems(Align.Center).Width(320).Height(28)
                    .Background(FluentColors.SubtleFillColorSecondary).CornerRadius(14))
                .Gap(12);
        }
    }

    [Example]
    public sealed partial class Colors : Component
    {
        private Animated<Color> _color = null!;

        protected override Node Build()
        {
            _color = Animated.Create(Color.Hex(0x0078D4));
            return Column(
                Row(
                    Button("Red", () => _ = _color.AnimateTo(Color.Hex(0xC42B1C), Motion.Milliseconds(400))),
                    Button("Green", () => _ = _color.AnimateTo(Color.Hex(0x107C10), Motion.Milliseconds(400))),
                    Button("Transparent", () => _ = _color.AnimateTo(Color.Transparent, Motion.Milliseconds(400))),
                    Button("Pulse", () => _ = _color.Play(new Keyframes<Color>(TimeSpan.FromMilliseconds(1200))
                        .At(0.25f, Color.Hex(0xFFB900), Easing.FastOutSlowIn)
                        .At(0.5f, Color.Hex(0xE81123), Easing.FastOutSlowIn)
                        .At(0.75f, Color.Hex(0x881798), Easing.FastOutSlowIn)
                        .At(1, Color.Hex(0x0078D4), Easing.FastOutSlowIn))))
                    .Gap(8),
                Stack().Height(48).CornerRadius(FluentMetrics.OverlayCornerRadius).Background(() => _color.Value)
                    .Border(1, FluentColors.CardStrokeColorDefault))
                .Gap(12);
        }
    }

    [Example]
    public sealed partial class Shapes : Component
    {
        private Animated<Size> _size = null!;
        private Animated<CornerRadii> _radii = null!;

        protected override Node Build()
        {
            _size = Animated.Create(new Size(80, 80));
            _radii = Animated.Create(new CornerRadii(4));
            return Column(
                Row(
                    Button("Wide", () => _ = _size.AnimateTo(new Size(280, 60), Spring.Default)),
                    Button("Tall", () => _ = _size.AnimateTo(new Size(60, 140), Spring.Default)),
                    Button("Square", () => _ = _size.AnimateTo(new Size(80, 80), Spring.Default)),
                    Button("Round", () => _ = _radii.AnimateTo(new CornerRadii(40), Motion.Milliseconds(300, Easing.FastOutSlowIn))),
                    Button("Sharp", () => _ = _radii.AnimateTo(new CornerRadii(4), Motion.Milliseconds(300, Easing.FastOutSlowIn))))
                    .Gap(8),
                Stack(
                    Stack()
                        .Width(() => _size.Value.Width).Height(() => _size.Value.Height)
                        .CornerRadius(() => _radii.Value)
                        .Background(FluentColors.AccentFillColorDefault))
                    .Height(150)
                    .AlignItems(Align.Center))
                .Gap(12);
        }
    }

    [Example]
    public sealed partial class Path : Component
    {
        private Animated<Point> _point = null!;

        protected override Node Build()
        {
            _point = Animated.Create(new Point(-60, -40));
            return Column(
                Button("Go round", () => _ = _point.Play(new Keyframes<Point>(TimeSpan.FromSeconds(2))
                    .At(0.25f, new Point(60, -40), Easing.FastOutSlowIn)
                    .At(0.5f, new Point(60, 40), Easing.FastOutSlowIn)
                    .At(0.75f, new Point(-60, 40), Easing.FastOutSlowIn)
                    .At(1, new Point(-60, -40), Easing.FastOutSlowIn))),
                Stack(Stack().Width(20).Height(20).CornerRadius(10).Background(FluentColors.AccentFillColorDefault)
                        .Translate(() => _point.Value))
                    .AlignItems(Align.Center).Width(180).Height(120)
                    .Border(1, FluentColors.CardStrokeColorDefault).CornerRadius(FluentMetrics.ControlCornerRadius))
                .Gap(12);
        }
    }

    [Example]
    public sealed partial class Sequence : Component
    {
        private Animated<float> _x = null!;
        private Animated<float> _fade = null!;

        [State] public partial string Status { get; set; } = "Ready";

        protected override Node Build()
        {
            _x = Animated.Create(-140f);
            _fade = Animated.Create(1f);
            return Column(
                Row(
                    Button("Play the sequence", async ct =>
                    {
                        Status = "Moving";
                        await _x.AnimateTo(140, Motion.Milliseconds(600, Easing.FastOutSlowIn), ct);
                        Status = "Fading";
                        await _fade.AnimateTo(0.2f, Motion.Milliseconds(300), ct);
                        Status = "Returning";
                        await _x.AnimateTo(-140, Spring.Default, ct);
                        await _fade.AnimateTo(1, Motion.Milliseconds(300), ct);
                        Status = "Done";
                    }),
                    Text(() => Status))
                    .Gap(12)
                    .AlignItems(Align.Center),
                Stack(Stack().Width(24).Height(24).CornerRadius(4).Background(FluentColors.AccentFillColorDefault)
                        .Translate(() => new Point(_x.Value, 0))
                        .Opacity(() => _fade.Value))
                    .AlignItems(Align.Center).Width(320).Height(28)
                    .Background(FluentColors.SubtleFillColorSecondary).CornerRadius(14))
                .Gap(12);
        }
    }
}
