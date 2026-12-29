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
    /// <param name="label">What the button shows, as WinUI's <c>Content</c>: text, or any content with <c>Slot</c>.</param>
    /// <param name="onClick">Called at the press and at each repeat.</param>
    /// <remarks>Accessibility: role button; Invoke pattern (one click, no repeat); name from the label (its text, or the name given with
    /// other content, else the text inside it).</remarks>
    public static StackLayout RepeatButton(ContentSlot label, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(label);
        return Repeater(label, onClick);
    }

    private static StackLayout Repeater(ContentSlot content, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        StackLayout button = Stack(content.ToNode())
            .AlignItems(Align.Center)
            .Style(ButtonStyles.Standard)
            .Repeating(onClick);
        if (!content.IsText)
            button.AccessibleName(content);
        return button;
    }
}
