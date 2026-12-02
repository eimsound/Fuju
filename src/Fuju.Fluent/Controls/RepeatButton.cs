using Fuju.Theming;
using Fuju.Controls;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// A button that clicks repeatedly while it is held: WinUI's <c>RepeatButton</c>, in the standard button's look. It
    /// clicks at once when pressed, again after 500 ms and then every 33 ms (WinUI's <c>Delay</c> and
    /// <c>Interval</c>) while the pointer stays over it, or while <c>Space</c> is held.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Called at the press and at each repeat.</param>
    /// <remarks>Accessibility: role button; Invoke pattern (one click, no repeat); name from the label.</remarks>
    public static StackLayout RepeatButton(string label, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Stack(Text(label))
            .AlignItems(Align.Center)
            .Style(ButtonStyles.Standard)
            .Repeating(onClick);
    }
}
