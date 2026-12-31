using Fuju;
using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;

namespace ControlsBasic;

// snippet: double-click
public sealed partial class FileRow(string name) : Component
{
    [State] public partial bool IsSelected { get; set; }
    [State] public partial int Opened { get; set; }

    protected override Node Build() =>
        Text(name)
            .Padding(8, 4)
            .Clickable(() => IsSelected = true) // each press selects
            .OnDoubleClick(() => Opened++)      // the second press of a double click opens
            .OnKeyDown(e =>                     // and so does Enter, for the keyboard
            {
                if (e.Key == Key.Enter)
                {
                    Opened++;
                    e.Handled = true;
                }
            });
}
// endsnippet: double-click

// snippet: pointer-events
public sealed partial class Sketch : Component
{
    [State] public partial string Last { get; set; } = "";

    protected override Node Build() =>
        Stack()
            .Width(200).Height(120)
            .OnPointerPressed(e => Last = $"{e.Button} down at {e.Position.X:0}, {e.Position.Y:0}")
            .OnPointerMoved(e => Last = $"moved to {e.Position.X:0}, {e.Position.Y:0}")
            .OnPointerReleased(e => Last = $"{e.Button} up");
}
// endsnippet: pointer-events

// snippet: hover-changed
public sealed partial class Legend(IReadOnlyList<string> series) : Component
{
    [State] public partial string? Highlighted { get; set; } // what a chart beside it draws stronger

    protected override Node Build() =>
        Column(
            For(() => series, name => name, name => Text(name)
                .Padding(8, 4)
                .Focusable()
                .OnHoverChanged(over => Highlighted = over ? name : null)
                .OnFocusChanged(focused => Highlighted = focused ? name : null)));
}
// endsnippet: hover-changed
