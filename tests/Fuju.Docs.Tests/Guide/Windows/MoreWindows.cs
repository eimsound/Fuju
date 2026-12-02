using Fuju;
using static Fuju.UI;

namespace Windows;

public sealed partial class SettingsPage : Component
{
    protected override Node Build() => Text("Settings").TestId("settings");
}

// snippet: second-window
public sealed partial class Workspace : Component
{
    [State] public partial bool SettingsOpen { get; set; }

    protected override Node Build() =>
        Column(
            Button("Settings", () => SettingsOpen = true),
            ShowWindow(() => SettingsOpen,
                new Window("Settings", new Size(480, 360), () => new SettingsPage()),
                closed: () => SettingsOpen = false)
        );
}
// endsnippet: second-window

// snippet: can-close
public sealed partial class Document : Component
{
    [State] public partial bool HasChanges { get; set; } = true;

    public Window Describe() => new("Document", () => this)
    {
        CanClose = () => !HasChanges,
    };

    protected override Node Build() => Button("Save", () => HasChanges = false);
}
// endsnippet: can-close

public sealed class WorkspaceApp : App
{
    protected override Window MainWindow() => Window("Workspace", () => new Workspace());
}

// snippet: hide-and-show
public sealed partial class Inspector : Component
{
    public AppWindow Panel { get; } = new();

    protected override Node Build() =>
        Column(
            ShowWindow(() => true, new Window("Inspector", new Size(240, 400), () => Text("Properties"))
            {
                Control = Panel,
                Hidden = true,       // Open from the start, its content built, but not on the screen.
                HidesOnClose = true, // Its close button puts it away again.
            }),
            Button("Inspector", Panel.Activate), // Shown, restored and in front, with the keyboard focus.
            Button("Put away", Panel.Hide),
            Text(() => Panel.IsVisible ? "Inspector shown" : "Inspector hidden").TestId("inspector")
        ).Gap(8);
}
// endsnippet: hide-and-show
