using Fuju;
using static Fuju.UI;

namespace Windows;

// snippet: control
public sealed partial class Viewer : Component
{
    public AppWindow Frame { get; } = new();

    protected override Node Build() =>
        Column(
            Text(() => Frame.State == WindowState.Maximized ? "Maximised" : $"{Frame.Size.Width} wide").TestId("state"),
            Button("Maximise", Frame.Maximize),
            Button("Full screen", Frame.ToggleFullScreen)
        ).Gap(8);
}
// endsnippet: control

public static class ViewerWindow
{
    public static Window Create()
    {
        // snippet: control-window
        var viewer = new Viewer();
        var window = new Window("Viewer", new Size(800, 600), () => viewer) { Control = viewer.Frame };
        // endsnippet: control-window
        return window;
    }
}
