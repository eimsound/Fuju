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
            Example<Nested>("expander-nested", "Expanders inside an expander"))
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
}
