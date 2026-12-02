using Fuju.Theming;
using Fuju.Styling;
using Fuju.Controls;
namespace Fuju.Fluent;

/// <summary>The buttons with asynchronous handlers.</summary>
public static partial class FluentUI
{
    /// <summary>A push button whose click handler is asynchronous.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Started when the button is clicked; its awaits resume on the UI thread.</param>
    /// <remarks>
    /// While the task runs the button is disabled, so the handler is never re-entered; it is enabled
    /// again when the task ends. A failure goes to <see cref="App.OnUnhandledException"/>. If the button's
    /// scope is disposed while the task runs, nothing after the pending <c>await</c> runs.
    /// </remarks>
    public static StackLayout Button(string label, Func<Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Button(label, s_none).Clickable(onClick);
    }

    /// <summary>A push button whose click handler is asynchronous and takes a cancellation token.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">
    /// Started when the button is clicked, with a token that is cancelled when the button's scope is
    /// disposed (its component unmounts, say).
    /// </param>
    /// <remarks><inheritdoc cref="Button(string, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout Button(string label, Func<CancellationToken, Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Button(label, s_none).Clickable(onClick);
    }

    /// <summary>A push button that executes a command and is enabled exactly while the command can execute.</summary>
    /// <param name="label">The label.</param>
    /// <param name="command">The command; each click executes it in the button's scope.</param>
    public static StackLayout Button(string label, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Button(label, s_none).Clickable(command);
    }

    /// <summary>An accent push button whose click handler is asynchronous.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Started when the button is clicked; its awaits resume on the UI thread.</param>
    /// <remarks><inheritdoc cref="Button(string, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout AccentButton(string label, Func<Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return AccentButton(label, s_none).Clickable(onClick);
    }

    /// <summary>An accent push button whose click handler is asynchronous and takes a cancellation token.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick"><inheritdoc cref="Button(string, Func{CancellationToken, Task})" path="/param[@name='onClick']"/></param>
    /// <remarks><inheritdoc cref="Button(string, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout AccentButton(string label, Func<CancellationToken, Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return AccentButton(label, s_none).Clickable(onClick);
    }

    /// <summary>An accent push button that executes a command and is enabled exactly while the command can execute.</summary>
    /// <param name="label">The label.</param>
    /// <param name="command">The command; each click executes it in the button's scope.</param>
    public static StackLayout AccentButton(string label, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return AccentButton(label, s_none).Clickable(command);
    }

    /// <summary>A subtle push button whose click handler is asynchronous.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Started when the button is clicked; its awaits resume on the UI thread.</param>
    /// <remarks><inheritdoc cref="Button(string, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout SubtleButton(string label, Func<Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return SubtleButton(label, s_none).Clickable(onClick);
    }

    /// <summary>A subtle push button whose click handler is asynchronous and takes a cancellation token.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick"><inheritdoc cref="Button(string, Func{CancellationToken, Task})" path="/param[@name='onClick']"/></param>
    /// <remarks><inheritdoc cref="Button(string, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout SubtleButton(string label, Func<CancellationToken, Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return SubtleButton(label, s_none).Clickable(onClick);
    }

    /// <summary>A subtle push button that executes a command and is enabled exactly while the command can execute.</summary>
    /// <param name="label">The label.</param>
    /// <param name="command">The command; each click executes it in the button's scope.</param>
    public static StackLayout SubtleButton(string label, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return SubtleButton(label, s_none).Clickable(command);
    }
}
