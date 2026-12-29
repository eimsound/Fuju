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
        return Repeater(Text(label), onClick);
    }

    /// <summary>A repeat button with a label that follows the state it reads.</summary>
    /// <param name="label">Reads the label; tracked.</param>
    /// <param name="onClick">Called at the press and at each repeat.</param>
    /// <remarks><inheritdoc cref="RepeatButton(string, Action)" path="/remarks"/></remarks>
    public static StackLayout RepeatButton(Func<string> label, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(label);
        return Repeater(Text(label), onClick);
    }

    /// <summary>A repeat button showing any content, such as an icon.</summary>
    /// <param name="content">What the button shows, as WinUI's <c>Content</c>.</param>
    /// <param name="onClick">Called at the press and at each repeat.</param>
    /// <remarks>
    /// Accessibility: role button, named by the text inside <paramref name="content"/>; give content without text a
    /// name with <c>.AccessibleName</c>.
    /// </remarks>
    public static StackLayout RepeatButton(Node content, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Repeater(content, onClick);
    }

    private static StackLayout Repeater(Node content, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Stack(content)
            .AlignItems(Align.Center)
            .Style(ButtonStyles.Standard)
            .Repeating(onClick);
    }
}
