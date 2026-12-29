using Fuju.Theming;
using Fuju.Controls;
using Fuju.Styling;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>A push button in Fluent's standard look.</summary>
    /// <param name="label">
    /// What the button shows, as WinUI's <c>Content</c>: text (<c>"Save"</c>, <c>Slot(() =&gt; Words.Save)</c>) or any
    /// content (<c>Slot(() =&gt; Row(Icon(Glyphs.Search), Text("Find")).Gap(8))</c>). Text and icons in it take the
    /// button's foreground.
    /// </param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks>
    /// The button is an ordinary <see cref="StackLayout"/> holding its label, with
    /// <see cref="ButtonStyles.Standard"/> and <see cref="Modifiers.Clickable{T}(T, Action)"/>. Being clickable, it
    /// takes focus and responds to <c>Space</c> and <c>Enter</c>; focus that arrives by keyboard shows Fluent's
    /// focus visual. Its background fades between states over 83 ms, as WinUI's does. It shows the arrow cursor,
    /// as native push buttons do on every desktop system. Its label inherits the button's foreground, so the
    /// label's colour follows the button's state. It is named by the label's text, or by the name given with
    /// other content, else by the text inside it.
    /// </remarks>
    public static StackLayout Button(ContentSlot label, Action onClick) => StyledButton(label, onClick, ButtonStyles.Standard);

    /// <summary>A standard button with a label that follows the state it reads.</summary>
    public static StackLayout Button(Func<string> label, Action onClick) => Button(Slot(label), onClick);

    /// <summary>A push button in Fluent's accent look: filled with the accent colour, for the primary action.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks><inheritdoc cref="Button(ContentSlot, Action)" path="/remarks"/></remarks>
    public static StackLayout AccentButton(ContentSlot label, Action onClick) => StyledButton(label, onClick, ButtonStyles.Accent);

    /// <summary>An accent button with a label that follows the state it reads.</summary>
    public static StackLayout AccentButton(Func<string> label, Action onClick) => AccentButton(Slot(label), onClick);

    /// <summary>A push button in Fluent's subtle look: transparent until the pointer is over it.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks><inheritdoc cref="Button(ContentSlot, Action)" path="/remarks"/></remarks>
    public static StackLayout SubtleButton(ContentSlot label, Action onClick) => StyledButton(label, onClick, ButtonStyles.Subtle);

    /// <summary>A subtle button with a label that follows the state it reads.</summary>
    public static StackLayout SubtleButton(Func<string> label, Action onClick) => SubtleButton(Slot(label), onClick);

    internal static StackLayout StyledButton(ContentSlot label, Action onClick, Style style)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onClick);
        StackLayout button = Stack(label.ToNode())
            .AlignItems(Align.Center)
            .Style(style)
            .Clickable(onClick);
        if (!label.IsText)
            button.AccessibleName(label);
        return button;
    }
}
