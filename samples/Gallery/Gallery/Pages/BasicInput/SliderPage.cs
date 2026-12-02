using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("slider", "Slider", PageGroup.BasicInput, Icon = nameof(FluentIcons.Options20Regular), Order = 4,
    Description = "Choosing a value in a range: steps, tick marks in each placement, vertical and reversed sliders, disabled. Drag the thumb, press the track, or use the arrow keys, Page Up and Down, Home and End.",
    Keywords = "slider range value track thumb ticks volume")]
public sealed partial class SliderPage : Component
{
    protected override Node Build() => Column(
            Example<Basic>("slider-basic", "A slider bound to a value"),
            Example<Steps>("slider-steps", "Steps and tick marks", "Snaps to multiples of 10; the tick marks in each placement."),
            Example<Vertical>("slider-vertical", "Vertical and reversed sliders"),
            Example<Disabled>("slider-disabled", "Disabled"))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Basic : Component
    {
        [State] public partial double Volume { get; set; } = 40;

        protected override Node Build() => Row(
            Slider(() => Volume, v => Volume = v).Width(300).AccessibleName("Volume").TestId("slider-volume"),
            Text(() => Volume.ToString("0", CultureInfo.InvariantCulture)).Width(40).TestId("slider-volume-value"))
            .Gap(16)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Steps : Component
    {
        [State] public partial double Value { get; set; } = 50;

        protected override Node Build() => Column(
            Labelled("Inline", Slider(() => Value, v => Value = v, step: 10, tickFrequency: 10)),
            Labelled("Before", Slider(() => Value, v => Value = v, step: 10, tickFrequency: 10, ticks: TickPlacement.Before)),
            Labelled("After", Slider(() => Value, v => Value = v, step: 10, tickFrequency: 10, ticks: TickPlacement.After)),
            Labelled("Outside", Slider(() => Value, v => Value = v, step: 10, tickFrequency: 10, ticks: TickPlacement.Outside)),
            Text(() => "Value: " + Value.ToString("0", CultureInfo.InvariantCulture)))
            .Gap(8);

        private static Node Labelled(string label, SliderNode slider) =>
            Row(Text(label).Width(64), slider.Width(300).AccessibleName("Ticks " + label)).Gap(12).AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Vertical : Component
    {
        [State] public partial double Level { get; set; } = 30;

        protected override Node Build() => Row(
            Slider(() => Level, v => Level = v, orientation: Orientation.Vertical).Height(160).AccessibleName("Level"),
            Slider(() => Level, v => Level = v, orientation: Orientation.Vertical, reversed: true).Height(160).AccessibleName("Level, reversed"),
            Slider(() => Level, v => Level = v, reversed: true).Width(200).AccessibleName("Level, reversed horizontally").AlignSelf(Align.Center),
            Text(() => Level.ToString("0", CultureInfo.InvariantCulture)).AlignSelf(Align.Center))
            .Gap(24);
    }

    [Example]
    public sealed partial class Disabled : Component
    {
        protected override Node Build() => Slider(() => 60, _ => { }, tickFrequency: 20).Width(300).Enabled(false).AccessibleName("Disabled");
    }
}
