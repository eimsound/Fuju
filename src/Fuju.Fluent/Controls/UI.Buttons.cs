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
    /// <remarks><inheritdoc cref="Button(ContentSlot, Action)" path="/remarks"/></remarks>
    public static StackLayout Button(ContentSlot label) => Button(label, s_none);

    /// <summary>An accent button with no action of its own, for one that opens a flyout or a menu.</summary>
    /// <param name="label">The label.</param>
    public static StackLayout AccentButton(ContentSlot label) => AccentButton(label, s_none);

    /// <summary>A subtle button with no action of its own, for one that opens a flyout or a menu.</summary>
    /// <param name="label">The label.</param>
    public static StackLayout SubtleButton(ContentSlot label) => SubtleButton(label, s_none);

    /// <summary>A button with a tracked label for a flyout or menu.</summary>
    public static StackLayout Button(Func<string> label) => Button(Slot(label));

    /// <summary>A button with a tracked label and an asynchronous handler.</summary>
    public static StackLayout Button(Func<string> label, Func<Task> onClick) => Button(Slot(label)).Clickable(onClick);

    /// <summary>A button with a tracked label and a cancellable asynchronous handler.</summary>
    public static StackLayout Button(Func<string> label, Func<CancellationToken, Task> onClick) => Button(Slot(label)).Clickable(onClick);

    /// <summary>A button with a tracked label and a command.</summary>
    public static StackLayout Button(Func<string> label, Command command) => Button(Slot(label)).Clickable(command);

    /// <summary>A button with a tracked label for a flyout or menu.</summary>
    public static StackLayout AccentButton(Func<string> label) => AccentButton(Slot(label));

    /// <summary>A button with a tracked label and an asynchronous handler.</summary>
    public static StackLayout AccentButton(Func<string> label, Func<Task> onClick) => AccentButton(Slot(label)).Clickable(onClick);

    /// <summary>A button with a tracked label and a cancellable asynchronous handler.</summary>
    public static StackLayout AccentButton(Func<string> label, Func<CancellationToken, Task> onClick) => AccentButton(Slot(label)).Clickable(onClick);

    /// <summary>A button with a tracked label and a command.</summary>
    public static StackLayout AccentButton(Func<string> label, Command command) => AccentButton(Slot(label)).Clickable(command);

    /// <summary>A button with a tracked label for a flyout or menu.</summary>
    public static StackLayout SubtleButton(Func<string> label) => SubtleButton(Slot(label));

    /// <summary>A button with a tracked label and an asynchronous handler.</summary>
    public static StackLayout SubtleButton(Func<string> label, Func<Task> onClick) => SubtleButton(Slot(label)).Clickable(onClick);

    /// <summary>A button with a tracked label and a cancellable asynchronous handler.</summary>
    public static StackLayout SubtleButton(Func<string> label, Func<CancellationToken, Task> onClick) => SubtleButton(Slot(label)).Clickable(onClick);

    /// <summary>A button with a tracked label and a command.</summary>
    public static StackLayout SubtleButton(Func<string> label, Command command) => SubtleButton(Slot(label)).Clickable(command);
}
