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
}
