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
    /// again when the task ends if still present. The handler can finish after the button goes away.
    /// A failure goes to <see cref="App.OnUnhandledException"/> in either case.
    /// </remarks>
    public static StackLayout Button(ContentSlot label, Func<Task> onClick)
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
    /// <remarks><inheritdoc cref="Button(ContentSlot, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout Button(ContentSlot label, Func<CancellationToken, Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Button(label, s_none).Clickable(onClick);
    }

    /// <summary>A push button that executes a command and is enabled exactly while the command can execute.</summary>
    /// <param name="label">The label.</param>
    /// <param name="command">The command; each click executes it in the button's scope.</param>
    public static StackLayout Button(ContentSlot label, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Button(label, s_none).Clickable(command);
    }

    /// <summary>An accent push button whose click handler is asynchronous.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Started when the button is clicked; its awaits resume on the UI thread.</param>
    /// <remarks><inheritdoc cref="Button(ContentSlot, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout AccentButton(ContentSlot label, Func<Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return AccentButton(label, s_none).Clickable(onClick);
    }

    /// <summary>An accent push button whose click handler is asynchronous and takes a cancellation token.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick"><inheritdoc cref="Button(ContentSlot, Func{CancellationToken, Task})" path="/param[@name='onClick']"/></param>
    /// <remarks><inheritdoc cref="Button(ContentSlot, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout AccentButton(ContentSlot label, Func<CancellationToken, Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return AccentButton(label, s_none).Clickable(onClick);
    }

    /// <summary>An accent push button that executes a command and is enabled exactly while the command can execute.</summary>
    /// <param name="label">The label.</param>
    /// <param name="command">The command; each click executes it in the button's scope.</param>
    public static StackLayout AccentButton(ContentSlot label, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return AccentButton(label, s_none).Clickable(command);
    }

    /// <summary>A subtle push button whose click handler is asynchronous.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick">Started when the button is clicked; its awaits resume on the UI thread.</param>
    /// <remarks><inheritdoc cref="Button(ContentSlot, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout SubtleButton(ContentSlot label, Func<Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return SubtleButton(label, s_none).Clickable(onClick);
    }

    /// <summary>A subtle push button whose click handler is asynchronous and takes a cancellation token.</summary>
    /// <param name="label">The label.</param>
    /// <param name="onClick"><inheritdoc cref="Button(ContentSlot, Func{CancellationToken, Task})" path="/param[@name='onClick']"/></param>
    /// <remarks><inheritdoc cref="Button(ContentSlot, Func{Task})" path="/remarks"/></remarks>
    public static StackLayout SubtleButton(ContentSlot label, Func<CancellationToken, Task> onClick)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return SubtleButton(label, s_none).Clickable(onClick);
    }

    /// <summary>A subtle push button that executes a command and is enabled exactly while the command can execute.</summary>
    /// <param name="label">The label.</param>
    /// <param name="command">The command; each click executes it in the button's scope.</param>
    public static StackLayout SubtleButton(ContentSlot label, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return SubtleButton(label, s_none).Clickable(command);
    }
}
