using System.Globalization;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("progress", "Progress", PageGroup.Status, Icon = nameof(FluentIcons.ArrowClockwiseDashes20Regular),
    Description = "WinUI's ProgressBar and ProgressRing: a value between a minimum and a maximum, or an indeterminate loop; the bar also shows paused and error states.",
    Keywords = "progress bar ring spinner loading indeterminate determinate paused error busy")]
public sealed partial class ProgressPage : Component
{
    protected override Node Build() => Column(
            Example<Determinate>("progress-determinate", "A value", "Changes slide the bar's end and turn the ring."),
            Example<Indeterminate>("progress-indeterminate", "No value: work of unknown length"),
            Example<States>("progress-states", "Paused and error", "The bar recolours; error wins over paused."),
            Example<Coloured>("progress-colours", "Colours", "Colors replaces the indicator's and the track's colour with theme tokens."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Determinate : Component
    {
        [State] public partial double Value { get; set; } = 40;

        protected override Node Build() => Column(
            Row(
                ProgressBar(() => Value).Width(240),
                ProgressRing(() => Value).Width(32).Height(32),
                Text(() => Value.ToString("0", CultureInfo.InvariantCulture) + " %").Width(48).TestId("progress-value"))
                .Gap(16)
                .AlignItems(Align.Center),
            Slider(() => Value, v => Value = v).Width(240).AccessibleName("Progress"))
            .Gap(12);
    }

    [Example]
    public sealed partial class Indeterminate : Component
    {
        protected override Node Build() => Row(
            ProgressBar().Width(240),
            ProgressRing().Width(32).Height(32),
            ProgressRing().Width(16).Height(16))
            .Gap(16)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class States : Component
    {
        [State] public partial bool Paused { get; set; }

        [State] public partial bool Failed { get; set; }

        protected override Node Build() => Column(
            ProgressBar(() => 60, showPaused: () => Paused, showError: () => Failed).Width(240),
            ProgressBar(showPaused: () => Paused, showError: () => Failed).Width(240),
            Row(
                ToggleSwitch("Paused", () => Paused, v => Paused = v),
                ToggleSwitch("Error", () => Failed, v => Failed = v))
                .Gap(24))
            .Gap(12);
    }

    [Example]
    public sealed partial class Coloured : Component
    {
        protected override Node Build() => Row(
            ProgressBar(() => 70).Colors(FluentColors.SystemFillColorSuccess, FluentColors.SystemFillColorSuccessBackground).Width(240),
            ProgressRing(() => 70).Colors(FluentColors.SystemFillColorCaution, FluentColors.SystemFillColorCautionBackground),
            ProgressRing().Colors(FluentColors.SystemFillColorCritical))
            .Gap(16)
            .AlignItems(Align.Center);
    }
}
