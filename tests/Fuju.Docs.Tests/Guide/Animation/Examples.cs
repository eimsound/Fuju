using System.Numerics;
using Fuju;
using Fuju.Animation;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace Animation;

public static class Transitions
{
    // snippet: transition
    public static Node Item(string label) =>
        Stack(Text(label))
            .Padding(12, 6)
            .Background(FluentColors.SubtleFillColorTransparent)
            .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .Transition(StyleProperties.Background, FluentMotion.ControlFaster)
            .TestId("item");
    // endsnippet: transition
}

// snippet: animated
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
// endsnippet: animated

// snippet: keyframes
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
// endsnippet: keyframes

// snippet: spring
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
// endsnippet: spring

// snippet: enter-exit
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
// endsnippet: enter-exit

// snippet: for-exit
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
// endsnippet: for-exit
