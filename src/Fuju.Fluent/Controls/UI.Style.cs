using Fuju.Theming;
using Fuju.Controls;
using Fuju.Styling;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>A push button with a text label in Fluent's standard look.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks>
    /// The button is an ordinary <see cref="StackLayout"/> holding a <see cref="TextNode"/>, with
    /// <see cref="ButtonStyles.Standard"/> and <see cref="Modifiers.Clickable{T}(T, Action)"/>. Being clickable, it
    /// takes focus and responds to <c>Space</c> and <c>Enter</c>; focus that arrives by keyboard shows Fluent's
    /// focus visual. Its background fades between states over 83 ms, as WinUI's does. It shows the arrow cursor,
    /// as native push buttons do on every desktop system. Its label inherits the button's foreground, so the
    /// label's colour follows the button's state.
    /// </remarks>
    public static StackLayout Button(string label, Action onClick) => StyledButton(Text(label), onClick, ButtonStyles.Standard);

    /// <summary>A standard button with a label that follows the state it reads.</summary>
    public static StackLayout Button(Func<string> label, Action onClick) => StyledButton(Text(label), onClick, ButtonStyles.Standard);

    /// <summary>A push button in Fluent's accent look: filled with the accent colour, for the primary action.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks><inheritdoc cref="Button(string, Action)" path="/remarks"/></remarks>
    public static StackLayout AccentButton(string label, Action onClick) => StyledButton(Text(label), onClick, ButtonStyles.Accent);

    /// <summary>An accent button with a label that follows the state it reads.</summary>
    public static StackLayout AccentButton(Func<string> label, Action onClick) => StyledButton(Text(label), onClick, ButtonStyles.Accent);

    /// <summary>A push button in Fluent's subtle look: transparent until the pointer is over it.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks><inheritdoc cref="Button(string, Action)" path="/remarks"/></remarks>
    public static StackLayout SubtleButton(string label, Action onClick) => StyledButton(Text(label), onClick, ButtonStyles.Subtle);

    /// <summary>A subtle button with a label that follows the state it reads.</summary>
    public static StackLayout SubtleButton(Func<string> label, Action onClick) => StyledButton(Text(label), onClick, ButtonStyles.Subtle);

    private static StackLayout StyledButton(TextNode label, Action onClick, Style style)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Stack(label)
            .AlignItems(Align.Center)
            .Style(style)
            .Clickable(onClick);
    }
}
