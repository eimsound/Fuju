using Fuju;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: settings
public sealed partial class Preferences : Component
{
    public static readonly Setting<bool> ShowGrid = AppSettings.Bool("showGrid", true);
    public static readonly Setting<int> RecentCount = AppSettings.Int("recentCount", 5);

    protected override Node Build() =>
        Column(
            ToggleSwitch("Show the grid", () => ShowGrid.Value, v => ShowGrid.Value = v),
            Text(() => $"Showing {RecentCount.Value} recent files").TestId("recent"),
            Button("Show more", () => RecentCount.Value++)
        ).Gap(8);
}
// endsnippet: settings

// snippet: copy-button
public sealed partial class Snippet(string code) : Component
{
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() =>
        Row(
            Text(code).Grow(),
            Button("Copy", async () =>
            {
                AppWindow window = AppWindow.Current; // The window of the code running: this click's.
                Status = window.Clipboard is { } clipboard && await clipboard.SetTextAsync(code) ? "Copied" : "Not copied";
            }),
            Text(() => Status).TestId("status")
        ).Gap(8);
}
// endsnippet: copy-button
