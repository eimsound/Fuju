using Fuju.Animation;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("enter-exit", "Enter and exit", PageGroup.Motion, Icon = nameof(FluentIcons.SlideTransition20Regular), Order = 1,
    Description = "A node with an Enter style animates in from those values when it is added to a window on screen; one with an Exit style stays, out of reach of input, while it animates out of a Show, For or Dynamic.",
    Keywords = "enter exit appear disappear show for dynamic list add remove stagger delay timing storyboard crossfade")]
public sealed partial class EnterExitPage : Component
{
    protected override Node Build() => Column(
            Example<ShowExample>("enter-exit-show", "A Show branch", "Toggle quickly: an exit that is interrupted enters again from its start values."),
            Example<ListExample>("enter-exit-list", "Items of a For", "Added items slide in, removed ones fade out where they were; each new batch is staggered with EnterTiming delays."),
            Example<DynamicExample>("enter-exit-dynamic", "Switching content with Dynamic", "The outgoing card exits beside the incoming one: a crossfade."),
            Example<TimingExample>("enter-exit-timing", "Timing per property", "As WinUI's popup storyboard: the slide takes 367 ms while the fade waits 83 ms and takes 83 ms."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class ShowExample : Component
    {
        [State] public partial bool Shown { get; set; }

        protected override Node Build() => Column(
            ToggleSwitch("Show the message", () => Shown, v => Shown = v),
            Stack(
                Show(() => Shown, () =>
                    InfoBar(InfoBarSeverity.Success, "Saved", "Your changes are safe.")
                        .Enter(s => s.Opacity(0).Translate(0, -12))
                        .Exit(s => s.Opacity(0).Scale(0.95f))))
            .Height(72)
            .AlignItems(Align.Stretch))
            .Gap(12);
    }

    [Example]
    public sealed partial class ListExample : Component
    {
        private readonly StateList<int> _items = new([1, 2, 3]);
        private int _next = 4;

        protected override Node Build() => Column(
            Row(
                Button("Add three", AddThree),
                Button("Remove the first", () => { if (_items.Count > 0) _items.RemoveAt(0); }),
                Button("Shuffle", () => { if (_items.Count > 1) _items.Move(0, _items.Count - 1); }))
                .Gap(8),
            Column(For(() => _items, i => i, Item))
                .Gap(4)
                .AlignItems(Align.Stretch))
            .Gap(12);

        private void AddThree()
        {
            for (int i = 0; i < 3; i++)
                _items.Add(_next++);
        }

        private Node Item(int number)
        {
            // The position at creation staggers a batch: each item waits 40 ms more than the one before.
            int position = _items.IndexOf(number) % 3;
            return Row(Text("Item " + number))
                .Padding(12, 8)
                .Background(FluentColors.CardBackgroundFillColorDefault)
                .Border(1, FluentColors.CardStrokeColorDefault)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Enter(s => s.Opacity(0).Translate(24, 0))
                .EnterTiming(StyleProperties.Opacity | StyleProperties.Translation, Motion.Milliseconds(250, Easing.FastOutSlowIn), TimeSpan.FromMilliseconds(40 * position))
                .Exit(s => s.Opacity(0));
        }
    }

    [Example]
    public sealed partial class DynamicExample : Component
    {
        private static readonly string[] Steps = ["Choose a plan", "Enter your details", "Confirm and pay"];

        [State] public partial int Step { get; set; }

        protected override Node Build() => Column(
            Row(
                Button("Back", () => Step--).Enabled(() => Step > 0),
                AccentButton("Next", () => Step++).Enabled(() => Step < Steps.Length - 1))
                .Gap(8),
            Stack(
                Dynamic(() =>
                    Stack(Text($"Step {Step + 1}: {Steps[Step]}").TextStyle(FluentTextStyles.Subtitle))
                        .AlignItems(Align.Center)
                        .Height(96)
                        .Background(FluentColors.CardBackgroundFillColorDefault)
                        .Border(1, FluentColors.CardStrokeColorDefault)
                        .CornerRadius(FluentMetrics.OverlayCornerRadius)
                        .Enter(s => s.Opacity(0).Translate(32, 0), FluentMotion.ControlNormal)
                        .Exit(s => s.Opacity(0).Translate(-32, 0), FluentMotion.DirectExit)))
                .AlignItems(Align.Stretch))
            .Gap(12);
    }

    [Example]
    public sealed partial class TimingExample : Component
    {
        [State] public partial bool Open { get; set; }

        protected override Node Build() => Column(
            Button("Toggle the card", () => Open = !Open),
            Stack(
                Show(() => Open, () =>
                    Column(Text("A card").TextStyle(FluentTextStyles.BodyStrong), Text("It slides and fades as WinUI's flyouts do."))
                        .Gap(4)
                        .Padding(16)
                        .Background(FluentColors.SolidBackgroundFillColorTertiary)
                        .CornerRadius(FluentMetrics.OverlayCornerRadius)
                        .Elevation(FluentElevation.Flyout)
                        .Enter(s => s.Opacity(0).Translate(0, -40))
                        .EnterTiming(StyleProperties.Translation, Motion.Milliseconds(367, Easing.CubicBezier(0, 0, 0, 1)))
                        .EnterTiming(StyleProperties.Opacity, Motion.Milliseconds(83), TimeSpan.FromMilliseconds(83))
                        .Exit(s => s.Opacity(0))))
                .Height(110)
                .Padding(8)
                .AlignItems(Align.Start))
            .Gap(12);
    }
}
