using Fuju.Accessibility;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("expander", "Expander", PageGroup.Navigation, Icon = nameof(FluentIcons.ChevronCircleDown20Regular),
    Description = "WinUI's Expander: a header card that shows and hides content below it, sliding it in and out. It keeps its own state, or the application's.",
    Keywords = "expander collapse expand disclosure accordion card")]
public sealed partial class ExpanderPage : Component
{
    protected override Node Build() => Column(
            Example<OwnState>("expander-own", "An expander that keeps its own state"),
            Example<Accordion>("expander-bound", "Application state: one open at a time",
                "Each expander's state is the application's, so opening one closes the others."),
            Example<Nested>("expander-nested", "Expanders inside an expander"),
            Example<HeaderContent>("expander-content", "A header of any content"),
            Example<OwnHeader>("expander-collapsible", "Collapsible under a header of your own",
                "The expander's sliding area on its own, with its chevron."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class OwnState : Component
    {
        protected override Node Build() =>
            Expander("Shipping address", () => Column(
                    TextField().Placeholder("Street").Width(280),
                    TextField().Placeholder("City").Width(280))
                .Gap(8))
            .TestId("expander-own-card");
    }

    [Example]
    public sealed partial class Accordion : Component
    {
        [State] public partial int OpenSection { get; set; } = -1;

        private Node Section(int index, string header, string text) =>
            Expander(header, () => Text(text).Wrap(), () => OpenSection == index, open => OpenSection = open ? index : -1);

        protected override Node Build() => Column(
            Section(0, "What is Fuju?", "A GPU-rendered UI framework for .NET, built for Native AOT."),
            Section(1, "Which systems does it run on?", "macOS, Windows and Linux; the web and mobile systems later."),
            Section(2, "Is it fast?", "Steady frames allocate nothing; an idle window costs nothing."))
            .Gap(4)
            .AlignItems(Align.Stretch)
            .TestId("expander-accordion");
    }

    [Example]
    public sealed partial class Nested : Component
    {
        protected override Node Build() =>
            Expander("Advanced", () => Column(
                    Expander("Network", () => Text("Proxy, timeouts and retries.")),
                    Expander("Storage", () => Text("Cache size and location.")))
                .Gap(4)
                .AlignItems(Align.Stretch));
    }

    [Example]
    public sealed partial class HeaderContent : Component
    {
        [State] public partial int Waiting { get; set; } = 2;

        protected override Node Build() =>
            Expander(
                Slot(() => Row(Icon(FluentIcons.ArrowDownload16Regular), Text("Downloads").Grow(), Text(() => $"{Waiting} waiting"))
                    .Gap(12).AlignItems(Align.Center), "Downloads"),
                () => Button("Add one", () => Waiting++));
    }

    [Example]
    public sealed partial class OwnHeader : Component
    {
        [State] public partial bool Open { get; set; }

        protected override Node Build() => Column(
            Row(Text("Can I change my plan later?").Grow(), ExpanderChevron(() => Open))
                .AlignItems(Align.Center)
                .Padding(8)
                .Hover(s => s.Background(FluentColors.SubtleFillColorSecondary))
                .FocusVisible(s => s.FocusVisual())
                .Clickable(() => Open = !Open)
                .Semantics(s => s.Role(SemanticRole.Button).Expanded(Open))
                .TestId("expander-question"),
            Collapsible(() => Open, () => Text("Yes, at any time.").Padding(8),
                ExpanderStyles.ExpandMotion, ExpanderStyles.CollapseMotion))
            .AlignItems(Align.Stretch);
    }
}
