using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("split-view", "Split view", PageGroup.Navigation, Icon = nameof(FluentIcons.PanelLeft20Regular),
    Description = "WinUI's SplitView: a collapsible pane shown inline, overlaid, or condensed to a compact strip beside content.",
    Keywords = "split view drawer pane sidebar overlay inline compact")]
public sealed partial class SplitViewPage : Component
{
    protected override Node Build() => Column(
            Example<Interactive>("split-view-interactive", "Display modes and placement",
                "Switch between Overlay, Inline, CompactOverlay, and CompactInline, toggle pane placement between Start and End, enable content dimming, and drag the open pane's edge to resize it."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Interactive : Component
    {
        [State] public partial bool IsOpen { get; set; } = true;
        [State] public partial int ModeIndex { get; set; } = 1;
        [State] public partial bool PlaceEnd { get; set; }
        [State] public partial bool DimOverlay { get; set; } = true;

        private static readonly SplitViewDisplayMode[] Modes =
        [
            SplitViewDisplayMode.Overlay,
            SplitViewDisplayMode.Inline,
            SplitViewDisplayMode.CompactOverlay,
            SplitViewDisplayMode.CompactInline,
        ];

        private static readonly string[] ModeLabels = ["Overlay", "Inline", "CompactOverlay", "CompactInline"];

        private SplitViewDisplayMode CurrentMode => Modes[Math.Clamp(ModeIndex, 0, Modes.Length - 1)];

        protected override Node Build() => Column(
                Row(
                    ToggleButton("Pane open", () => IsOpen, v => IsOpen = v),
                    Segmented(() => ModeIndex, i => ModeIndex = i,
                        SegmentedItem("Overlay"),
                        SegmentedItem("Inline"),
                        SegmentedItem("CompactOverlay"),
                        SegmentedItem("CompactInline")),
                    CheckBox("Place at end", () => PlaceEnd, v => PlaceEnd = v),
                    CheckBox("Dim overlay", () => DimOverlay, v => DimOverlay = v))
                    .Gap(12)
                    .AlignItems(Align.Center),
                SplitView(
                        () => IsOpen,
                        v => IsOpen = v,
                        Column(
                            Row(
                                Icon(Glyphs.Clock).Width(16).Height(16),
                                Text("Home").MaxLines(1))
                                .Gap(12)
                                .AlignItems(Align.Center),
                            Row(
                                Icon(Glyphs.Settings).Width(16).Height(16),
                                Text("Settings").MaxLines(1))
                                .Gap(12)
                                .AlignItems(Align.Center))
                            .Gap(12)
                            .Padding(16, 12),
                        Column(
                            Text(() => $"Mode: {ModeLabels[ModeIndex]}").TextStyle(FluentTextStyles.BodyStrong),
                            Text(() => IsOpen
                                ? "Click outside in an overlay mode or press Escape to close the pane."
                                : "Pane is collapsed. Open it from the toolbar above.")
                                .TextStyle(FluentTextStyles.Body))
                            .Gap(8)
                            .Padding(20))
                    .DisplayMode(() => CurrentMode)
                    .PanePlacement(() => PlaceEnd ? SplitViewPanePlacement.End : SplitViewPanePlacement.Start)
                    .PaneAccessibleName("Example pane")
                    .OpenPaneLength(220)
                    .PaneResizable(160, 320)
                    .CompactPaneLength(48)
                    .DimContentInOverlay(() => DimOverlay)
                    .Height(240)
                    .Border(1, FluentColors.CardStrokeColorDefault)
                    .CornerRadius(FluentMetrics.ControlCornerRadius))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }
}
