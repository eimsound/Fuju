using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("pager-control", "Pager control", PageGroup.Navigation, Icon = nameof(FluentIcons.DocumentPageBottomCenter20Regular),
    Description = "WinUI's PagerControl: numbered page navigation with Auto (ComboBox/NumberBox) and ButtonPanel selectors.",
    Keywords = "pager control pagination page number combobox numberbox button panel")]
public sealed partial class PagerControlPage : Component
{
    protected override Node Build() => Column(
            Example<AutoAndModes>("pager-control-modes", "Display modes",
                "Auto switches from a ComboBox up to 10 pages to a NumberBox beyond 10 pages, or pick ButtonPanel explicitly."),
            Example<ButtonVisibility>("pager-control-buttons", "First, previous, next, and last visibility",
                "Hide edge buttons when they cannot advance, or hide First/Last permanently."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class AutoAndModes : Component
    {
        [State] public partial int PageIndex { get; set; }
        [State] public partial int TotalPages { get; set; } = 8;
        [State] public partial int ModeIndex { get; set; }

        private static readonly PagerControlDisplayMode[] Modes =
        [
            PagerControlDisplayMode.Auto,
            PagerControlDisplayMode.ButtonPanel,
            PagerControlDisplayMode.ComboBox,
            PagerControlDisplayMode.NumberBox,
        ];

        protected override Node Build() => Column(
                Row(
                    Segmented(() => ModeIndex, i => ModeIndex = i,
                        SegmentedItem("Auto"),
                        SegmentedItem("ButtonPanel"),
                        SegmentedItem("ComboBox"),
                        SegmentedItem("NumberBox")),
                    Button("8 pages", () => { TotalPages = 8; PageIndex = Math.Min(PageIndex, 7); }),
                    Button("25 pages", () => TotalPages = 25))
                    .Gap(12)
                    .AlignItems(Align.Center),
                PagerControl(() => TotalPages, () => PageIndex, i => PageIndex = i)
                    .AccessibleName("Display modes example")
                    .DisplayMode(() => Modes[Math.Clamp(ModeIndex, 0, Modes.Length - 1)]),
                Text(() => $"Page {PageIndex + 1} of {TotalPages}").TextStyle(FluentTextStyles.Body))
            .Gap(12);
    }

    [Example]
    public sealed partial class ButtonVisibility : Component
    {
        [State] public partial int PageIndex { get; set; }
        [State] public partial bool HideOnEdge { get; set; } = true;

        protected override Node Build() => Column(
                CheckBox("Hide buttons on edge", () => HideOnEdge, v => HideOnEdge = v),
                PagerControl(10, () => PageIndex, i => PageIndex = i,
                        displayMode: PagerControlDisplayMode.ButtonPanel)
                    .AccessibleName("Button visibility example")
                    .FirstButtonVisibility(() => HideOnEdge ? PagerControlButtonVisibility.HiddenOnEdge : PagerControlButtonVisibility.Visible)
                    .PreviousButtonVisibility(() => HideOnEdge ? PagerControlButtonVisibility.HiddenOnEdge : PagerControlButtonVisibility.Visible)
                    .NextButtonVisibility(() => HideOnEdge ? PagerControlButtonVisibility.HiddenOnEdge : PagerControlButtonVisibility.Visible)
                    .LastButtonVisibility(() => HideOnEdge ? PagerControlButtonVisibility.HiddenOnEdge : PagerControlButtonVisibility.Visible))
            .Gap(12);
    }
}
