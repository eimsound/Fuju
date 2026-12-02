using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("split-panel", "Split panel", PageGroup.Navigation, Icon = nameof(FluentIcons.SplitVertical20Regular),
    Description = "Two panes and a divider the pointer drags and the keyboard moves (the arrows 8 px at a time, Home and End to the limits). WinUI has no such control; the look is Fluent's divider.",
    Keywords = "split panel splitter divider pane resize gridsplitter")]
public sealed partial class SplitPanelPage : Component
{
    protected override Node Build() => Column(
            Example<SideBySide>("split-horizontal", "Side by side, with minimums",
                "Neither pane goes below 120 px; the position is application state, so the buttons move the divider too."),
            Example<Stacked>("split-vertical", "One above the other",
                "The panel keeps the position itself, starting at half."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    private static Node Pane(string title, string text) =>
        Column(Text(title).TextStyle(FluentTextStyles.BodyStrong), Text(text).Wrap().Color(FluentColors.TextFillColorSecondary))
            .Gap(4)
            .Padding(12);

    [Example]
    public sealed partial class SideBySide : Component
    {
        [State] public partial float Position { get; set; } = 200;

        protected override Node Build() => Column(
            SplitPanel(
                    Pane("Folders", "Drag the divider, or Tab to it and use the arrows."),
                    Pane("Files", "This pane takes what the other leaves."),
                    startMinimum: 120, endMinimum: 120,
                    position: () => Position, setPosition: p => Position = p)
                .Height(160)
                .Border(1, FluentColors.CardStrokeColorDefault)
                .TestId("split-horizontal-panel"),
            Row(
                Button("Narrow", () => Position = 120),
                Button("Wide", () => Position = 400),
                Text(() => "The start pane is " + Position.ToString("0", CultureInfo.InvariantCulture) + " px wide.").TestId("split-position"))
                .Gap(8)
                .AlignItems(Align.Center))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Stacked : Component
    {
        protected override Node Build() =>
            SplitPanel(
                    Pane("Editor", "The top pane."),
                    Pane("Output", "The bottom pane."),
                    Orientation.Vertical, startMinimum: 48, endMinimum: 48)
                .Height(240)
                .Border(1, FluentColors.CardStrokeColorDefault)
                .TestId("split-vertical-panel");
    }
}
