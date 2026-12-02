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
