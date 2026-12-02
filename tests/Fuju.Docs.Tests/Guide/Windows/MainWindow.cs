using Fuju;
using static Fuju.UI;

namespace Windows;

public sealed partial class Editor : Component
{
    protected override Node Build() => Text("No document").TestId("editor");
}

// snippet: app
public sealed class NotesApp : App
{
    protected override Window MainWindow() => new("Notes", new Size(900, 600), () => new Editor())
    {
        MinSize = new Size(480, 320),
        PlacementKey = "main",
    };
}
// endsnippet: app

public static class Descriptions
{
    public static Window Palette() =>
        // snippet: description
        new Window("Palette", new Size(240, 400), () => new Editor())
        {
            Position = new Point(40, 40),
            AlwaysOnTop = true,
            ShowInactive = true,
            MaxSize = new Size(320, 0), // No limit on the height.
            Background = Color.Rgb(0x20, 0x20, 0x20),
            Direction = LayoutDirection.RightToLeft,
        };
        // endsnippet: description
}
