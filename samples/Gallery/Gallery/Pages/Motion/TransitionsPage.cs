using Fuju.Animation;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("transitions", "Transitions", PageGroup.Motion, Icon = nameof(FluentIcons.ArrowRepeatAll20Regular), Order = 0,
    Description = "A transition animates a paint property whenever its value changes, from a binding or a state layer, advanced by the style itself without running any binding again. With reduced motion (Settings) transitions jump.",
    Keywords = "transition animate motion easing spring duration fluent motion token hover fade slide scale reduce motion")]
public sealed partial class TransitionsPage : Component
{
    protected override Node Build() => Column(
            Example<MotionTokens>("transitions-tokens", "Fluent's motion tokens", "The same move over ControlFaster, ControlFast, ControlNormal and ControlSlow."),
            Example<Easings>("transitions-easings", "Easings and springs", "Linear, Fluent's curves, a cubic Bézier and two springs; a spring keeps its velocity when you toggle mid-flight."),
            Example<FadeAndScale>("transitions-fade-scale", "Opacity, scale and colour", "Transitions inside state layers: hover and press the tiles."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class MotionTokens : Component
    {
        [State] public partial bool AtEnd { get; set; }

        protected override Node Build() => Column(
            Button("Move", () => AtEnd = !AtEnd),
            Track(Dot().Translate(() => new Point(AtEnd ? 140 : -140, 0)).Transition(StyleProperties.Translation, FluentMotion.ControlFaster), "ControlFaster"),
            Track(Dot().Translate(() => new Point(AtEnd ? 140 : -140, 0)).Transition(StyleProperties.Translation, FluentMotion.ControlFast), "ControlFast"),
            Track(Dot().Translate(() => new Point(AtEnd ? 140 : -140, 0)).Transition(StyleProperties.Translation, FluentMotion.ControlNormal), "ControlNormal"),
            Track(Dot().Translate(() => new Point(AtEnd ? 140 : -140, 0)).Transition(StyleProperties.Translation, FluentMotion.ControlSlow), "ControlSlow"))
            .Gap(8);

        /// <summary>A track the dot moves along, centred so that the motion reads the same in either direction.</summary>
        private static Node Track(Node dot, string label) =>
            Row(
                Text(label).Width(140),
                Stack(dot).AlignItems(Align.Center).Width(320).Height(28)
                    .Background(FluentColors.SubtleFillColorSecondary).CornerRadius(14))
            .Gap(12)
            .AlignItems(Align.Center);

        private static StackLayout Dot() =>
            Stack().Width(24).Height(24).CornerRadius(12).Background(FluentColors.AccentFillColorDefault);
    }

    [Example]
    public sealed partial class Easings : Component
    {
        [State] public partial bool AtEnd { get; set; }

        protected override Node Build() => Column(
            Button("Move", () => AtEnd = !AtEnd),
            Lane("Linear", Motion.Milliseconds(600)),
            Lane("FastOutSlowIn", Motion.Milliseconds(600, Easing.FastOutSlowIn)),
            Lane("SlowOutFastIn", Motion.Milliseconds(600, Easing.SlowOutFastIn)),
            Lane("PointToPoint", Motion.Milliseconds(600, Easing.PointToPoint)),
            Lane("Bézier .7 0 .3 1", Motion.Milliseconds(600, Easing.CubicBezier(0.7f, 0, 0.3f, 1))),
            Track(Dot().Translate(() => new Point(AtEnd ? 140 : -140, 0)).Transition(StyleProperties.Translation, Spring.Default), "Spring"),
            Track(Dot().Translate(() => new Point(AtEnd ? 140 : -140, 0)).Transition(StyleProperties.Translation, Spring.Bouncy), "Bouncy spring"))
            .Gap(8);

        /// <summary>A track the dot moves along, centred so that the motion reads the same in either direction.</summary>
        private static Node Track(Node dot, string label) =>
            Row(
                Text(label).Width(140),
                Stack(dot).AlignItems(Align.Center).Width(320).Height(28)
                    .Background(FluentColors.SubtleFillColorSecondary).CornerRadius(14))
            .Gap(12)
            .AlignItems(Align.Center);

        private static StackLayout Dot() =>
            Stack().Width(24).Height(24).CornerRadius(12).Background(FluentColors.AccentFillColorDefault);

        private Node Lane(string label, Motion motion) =>
            Track(Dot().Translate(() => new Point(AtEnd ? 140 : -140, 0)).Transition(StyleProperties.Translation, motion), label);
    }

    [Example]
    public sealed partial class FadeAndScale : Component
    {
        [State] public partial bool Faded { get; set; }

        protected override Node Build() => Column(
            Row(
                Stack(Text("Grow"))
                    .AlignItems(Align.Center).Width(120).Height(72)
                    .Background(FluentColors.CardBackgroundFillColorDefault).Border(1, FluentColors.CardStrokeColorDefault)
                    .CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .Hover(s => s.Scale(1.06f))
                    .Pressed(s => s.Scale(0.96f))
                    .Transition(StyleProperties.Scale, Spring.Default),
                Stack(Text("Tint"))
                    .AlignItems(Align.Center).Width(120).Height(72)
                    .Background(FluentColors.CardBackgroundFillColorDefault).Border(1, FluentColors.CardStrokeColorDefault)
                    .CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .Hover(s => s.Background(FluentColors.AccentFillColorDefault).Foreground(FluentColors.TextOnAccentFillColorPrimary))
                    .Transition(StyleProperties.Colors, FluentMotion.ControlNormal),
                Stack(Text("Fade"))
                    .AlignItems(Align.Center).Width(120).Height(72)
                    .Background(FluentColors.CardBackgroundFillColorDefault).Border(1, FluentColors.CardStrokeColorDefault)
                    .CornerRadius(FluentMetrics.OverlayCornerRadius)
                    .Opacity(() => Faded ? 0.2f : 1)
                    .Transition(StyleProperties.Opacity, FluentMotion.ControlSlow))
                .Gap(16),
            ToggleSwitch("Fade the third tile", () => Faded, v => Faded = v))
            .Gap(12);
    }
}
