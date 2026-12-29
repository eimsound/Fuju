using Fuju.Theming;
using Fuju.Styling;
using Fuju.Controls;
namespace Fuju.Fluent;

/// <summary>The button factories' forms with no action of their own (for a flyout or menu).</summary>
public static partial class FluentUI
{
    private static readonly Action s_none = static () => { };

    /// <summary>
    /// A push button with no action of its own, for one that opens what is attached to it:
    /// <c>Button("Options").Flyout(...)</c>, <c>Button("File").MenuFlyout(...)</c>.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <remarks><inheritdoc cref="Button(string, Action)" path="/remarks"/></remarks>
    public static StackLayout Button(string label) => Button(label, s_none);

    /// <summary>An accent button with no action of its own, for one that opens a flyout or a menu.</summary>
    /// <param name="label">The label.</param>
    public static StackLayout AccentButton(string label) => AccentButton(label, s_none);

    /// <summary>A subtle button with no action of its own, for one that opens a flyout or a menu.</summary>
    /// <param name="label">The label.</param>
    public static StackLayout SubtleButton(string label) => SubtleButton(label, s_none);

    /// <summary>A button with a tracked label for a flyout or menu.</summary>
    public static StackLayout Button(Func<string> label) => Button(label, s_none);

    /// <summary>A button with a tracked label and an asynchronous handler.</summary>
    public static StackLayout Button(Func<string> label, Func<Task> onClick) => Button(label, s_none).Clickable(onClick);

    /// <summary>A button with a tracked label and a cancellable asynchronous handler.</summary>
    public static StackLayout Button(Func<string> label, Func<CancellationToken, Task> onClick) => Button(label, s_none).Clickable(onClick);

    /// <summary>A button with a tracked label and a command.</summary>
    public static StackLayout Button(Func<string> label, Command command) => Button(label, s_none).Clickable(command);

    /// <summary>A button with a tracked label for a flyout or menu.</summary>
    public static StackLayout AccentButton(Func<string> label) => AccentButton(label, s_none);

    /// <summary>A button with a tracked label and an asynchronous handler.</summary>
    public static StackLayout AccentButton(Func<string> label, Func<Task> onClick) => AccentButton(label, s_none).Clickable(onClick);

    /// <summary>A button with a tracked label and a cancellable asynchronous handler.</summary>
    public static StackLayout AccentButton(Func<string> label, Func<CancellationToken, Task> onClick) => AccentButton(label, s_none).Clickable(onClick);

    /// <summary>A button with a tracked label and a command.</summary>
    public static StackLayout AccentButton(Func<string> label, Command command) => AccentButton(label, s_none).Clickable(command);

    /// <summary>A button with a tracked label for a flyout or menu.</summary>
    public static StackLayout SubtleButton(Func<string> label) => SubtleButton(label, s_none);

    /// <summary>A button with a tracked label and an asynchronous handler.</summary>
    public static StackLayout SubtleButton(Func<string> label, Func<Task> onClick) => SubtleButton(label, s_none).Clickable(onClick);

    /// <summary>A button with a tracked label and a cancellable asynchronous handler.</summary>
    public static StackLayout SubtleButton(Func<string> label, Func<CancellationToken, Task> onClick) => SubtleButton(label, s_none).Clickable(onClick);

    /// <summary>A button with a tracked label and a command.</summary>
    public static StackLayout SubtleButton(Func<string> label, Command command) => SubtleButton(label, s_none).Clickable(command);

    /// <summary>A standard button showing any content, with no action of its own, for a flyout or menu.</summary>
    /// <param name="content">What the button shows.</param>
    public static StackLayout Button(Node content) => Button(content, s_none);

    /// <summary>A standard button showing any content, with an asynchronous handler.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="onClick">Started when the button is clicked.</param>
    public static StackLayout Button(Node content, Func<Task> onClick) => Button(content, s_none).Clickable(onClick);

    /// <summary>A standard button showing any content, with a cancellable asynchronous handler.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="onClick">Started when the button is clicked, with a token cancelled when the button's scope is disposed.</param>
    public static StackLayout Button(Node content, Func<CancellationToken, Task> onClick) => Button(content, s_none).Clickable(onClick);

    /// <summary>A standard button showing any content, with a command.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="command">The command each click executes.</param>
    public static StackLayout Button(Node content, Command command) => Button(content, s_none).Clickable(command);

    /// <summary>An accent button showing any content, with no action of its own, for a flyout or menu.</summary>
    /// <param name="content">What the button shows.</param>
    public static StackLayout AccentButton(Node content) => AccentButton(content, s_none);

    /// <summary>An accent button showing any content, with an asynchronous handler.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="onClick">Started when the button is clicked.</param>
    public static StackLayout AccentButton(Node content, Func<Task> onClick) => AccentButton(content, s_none).Clickable(onClick);

    /// <summary>An accent button showing any content, with a cancellable asynchronous handler.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="onClick">Started when the button is clicked, with a token cancelled when the button's scope is disposed.</param>
    public static StackLayout AccentButton(Node content, Func<CancellationToken, Task> onClick) => AccentButton(content, s_none).Clickable(onClick);

    /// <summary>An accent button showing any content, with a command.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="command">The command each click executes.</param>
    public static StackLayout AccentButton(Node content, Command command) => AccentButton(content, s_none).Clickable(command);

    /// <summary>A subtle button showing any content, with no action of its own, for a flyout or menu.</summary>
    /// <param name="content">What the button shows.</param>
    public static StackLayout SubtleButton(Node content) => SubtleButton(content, s_none);

    /// <summary>A subtle button showing any content, with an asynchronous handler.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="onClick">Started when the button is clicked.</param>
    public static StackLayout SubtleButton(Node content, Func<Task> onClick) => SubtleButton(content, s_none).Clickable(onClick);

    /// <summary>A subtle button showing any content, with a cancellable asynchronous handler.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="onClick">Started when the button is clicked, with a token cancelled when the button's scope is disposed.</param>
    public static StackLayout SubtleButton(Node content, Func<CancellationToken, Task> onClick) => SubtleButton(content, s_none).Clickable(onClick);

    /// <summary>A subtle button showing any content, with a command.</summary>
    /// <param name="content">What the button shows.</param>
    /// <param name="command">The command each click executes.</param>
    public static StackLayout SubtleButton(Node content, Command command) => SubtleButton(content, s_none).Clickable(command);
}
