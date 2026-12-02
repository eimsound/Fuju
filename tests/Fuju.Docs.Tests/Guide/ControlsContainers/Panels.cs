using Fuju;
using static Fuju.UI;

namespace ControlsContainers;

// snippet: split
public sealed partial class Browser : Component
{
    [State] public partial float SidebarWidth { get; set; }

    public Browser() => SidebarWidth = 200;

    protected override Node Build() =>
        SplitPanel(
            Text("Folders"),
            Text("Files"),
            startMinimum: 120, endMinimum: 200,
            position: () => SidebarWidth, setPosition: w => SidebarWidth = w);
}
// endsnippet: split

// snippet: expander
public sealed partial class Options : Component
{
    [State] public partial bool Verbose { get; set; }

    protected override Node Build() =>
        Expander("Advanced options", () => Checkbox("Verbose logging", () => Verbose, v => Verbose = v));
}
// endsnippet: expander
