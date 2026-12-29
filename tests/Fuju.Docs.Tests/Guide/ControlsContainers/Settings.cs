using Fuju;
using static Fuju.UI;

namespace ControlsContainers;

// snippet: tabs
public sealed class Settings : Component
{
    protected override Node Build() =>
        TabView(
            TabViewItem("General", () => new ClickCounter()),
            TabViewItem("Advanced", () => Text("Advanced settings")));
}

public sealed partial class ClickCounter : Component
{
    [State] public partial int Clicks { get; set; }

    protected override Node Build() =>
        Column(Text(() => $"Clicked {Clicks} times"), Button("Click", () => Clicks++)).Gap(8).Padding(16);
}
// endsnippet: tabs

// snippet: tab-strip
public sealed partial class Reports : Component
{
    [State] public partial int Selected { get; set; }
    [State] public partial int Refreshes { get; set; }

    protected override Node Build() =>
        TabView(() => Selected, i => Selected = i,
                TabViewItem("Sales", () => Text("Sales figures"), icon: Glyphs.Search),
                TabViewItem(Slot(() => Row(Text("Stock"), Text("●")).Gap(6), "Stock, modified"), () => Text("Stock levels"))
                    .ItemContainer(c => c.ToolTip("Not saved yet")))
            .TabWidthMode(TabViewWidthMode.SizeToContent)
            .StripHeader(Text("Reports").Padding(12, 0))
            .StripFooter(Row(Button("Refresh", () => Refreshes++)).Justify(Justify.End).Padding(8, 0).Grow());
}
// endsnippet: tab-strip
