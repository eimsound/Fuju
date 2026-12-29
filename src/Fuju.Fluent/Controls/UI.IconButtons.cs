using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Styling;

namespace Fuju.Fluent;

/// <summary>Buttons that show an icon and no label: a toolbar's, a find bar's, a panel's close button.</summary>
public static partial class FluentUI
{
    /// <summary>A push button with an icon and no label, in Fluent's standard look.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">What the button does ("Close", "Next match"): the name assistive technologies read and its tooltip.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks>
    /// <para>
    /// The button is <see cref="Button(string, Action)"/> with the icon in place of the label, square
    /// (<see cref="ButtonStyles.IconPadding"/>): it takes focus, <c>Space</c> and <c>Enter</c> click it, and the icon
    /// takes the button's foreground, so its colour follows the button's state. A button without words needs a name,
    /// so the name is required and shown as the tooltip too, as WinUI asks of an icon-only button.
    /// </para>
    /// <para>Accessibility: role button, named by <paramref name="name"/>.</para>
    /// </remarks>
    public static StackLayout IconButton(VectorPath icon, string name, Action onClick) => StyledIconButton(icon, name, onClick, ButtonStyles.Standard);

    /// <summary>An icon button with no action of its own, for one that opens a flyout or a menu attached to it.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">What the button does: its accessible name and tooltip.</param>
    /// <remarks><inheritdoc cref="IconButton(VectorPath, string, Action)" path="/remarks"/></remarks>
    public static StackLayout IconButton(VectorPath icon, string name) => IconButton(icon, name, s_none);

    /// <summary>An icon button in Fluent's subtle look, transparent until the pointer is over it: a toolbar's or a find bar's.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">What the button does: its accessible name and tooltip.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks><inheritdoc cref="IconButton(VectorPath, string, Action)" path="/remarks"/></remarks>
    public static StackLayout SubtleIconButton(VectorPath icon, string name, Action onClick) => StyledIconButton(icon, name, onClick, ButtonStyles.Subtle);

    /// <summary>A subtle icon button with no action of its own, for one that opens a flyout or a menu ("More options").</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">What the button does: its accessible name and tooltip.</param>
    /// <remarks><inheritdoc cref="IconButton(VectorPath, string, Action)" path="/remarks"/></remarks>
    public static StackLayout SubtleIconButton(VectorPath icon, string name) => SubtleIconButton(icon, name, s_none);

    /// <summary>An icon button whose name and tooltip follow the state they read, such as the application's language.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">Reads what the button does; tracked.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks><inheritdoc cref="IconButton(VectorPath, string, Action)" path="/remarks"/></remarks>
    public static StackLayout IconButton(VectorPath icon, Func<string> name, Action onClick) => StyledIconButton(icon, name, onClick, ButtonStyles.Standard);

    /// <summary>An icon button with a tracked name and no action of its own, for a flyout or menu.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">Reads what the button does; tracked.</param>
    public static StackLayout IconButton(VectorPath icon, Func<string> name) => IconButton(icon, name, s_none);

    /// <summary>A subtle icon button whose name and tooltip follow the state they read.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">Reads what the button does; tracked.</param>
    /// <param name="onClick">Called when the button is clicked.</param>
    /// <remarks><inheritdoc cref="IconButton(VectorPath, string, Action)" path="/remarks"/></remarks>
    public static StackLayout SubtleIconButton(VectorPath icon, Func<string> name, Action onClick) => StyledIconButton(icon, name, onClick, ButtonStyles.Subtle);

    /// <summary>A subtle icon button with a tracked name and no action of its own, for a flyout or menu.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">Reads what the button does; tracked.</param>
    public static StackLayout SubtleIconButton(VectorPath icon, Func<string> name) => SubtleIconButton(icon, name, s_none);

    /// <summary>
    /// A toggle button with an icon and no label: a find bar's "Match case", a toolbar's "Bold". It looks and behaves as
    /// <see cref="ToggleButton(string, Func{bool}, Action{bool})"/>: unchecked as the standard button, checked as the
    /// accent one.
    /// </summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">What the button turns on: its accessible name and tooltip.</param>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles it.</param>
    /// <remarks>Accessibility: role button with the toggle state, named by <paramref name="name"/>.</remarks>
    public static StackLayout ToggleIconButton(VectorPath icon, string name, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentException.ThrowIfNullOrEmpty(name);
        return ToggleIconNode(icon, isChecked, setChecked).AccessibleName(name).ToolTip(name);
    }

    /// <summary>A toggle icon button whose name and tooltip follow the state they read.</summary>
    /// <param name="icon">The icon, 16 by 16.</param>
    /// <param name="name">Reads what the button turns on; tracked.</param>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles it.</param>
    /// <remarks>Accessibility: role button with the toggle state, named by <paramref name="name"/>.</remarks>
    public static StackLayout ToggleIconButton(VectorPath icon, Func<string> name, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentNullException.ThrowIfNull(name);
        return Named(ToggleIconNode(icon, isChecked, setChecked), name);
    }

    private static StackLayout ToggleIconNode(VectorPath icon, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        StackLayout button = Stack(Icon(icon))
            .AlignItems(Align.Center)
            .Padding(ButtonStyles.IconPadding)
            .WithBorderWidth(1)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Style(() => isChecked() ? ToggleButtonStyles.Checked : ToggleButtonStyles.Unchecked);
        button.Checkable(isChecked, setChecked, keypad: false);
        button.ClicksOnEnter();
        button.Role(SemanticRole.Button);
        return button;
    }

    private static StackLayout StyledIconButton(VectorPath icon, string name, Action onClick, Style style)
    {
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentException.ThrowIfNullOrEmpty(name);
        return IconNodeButton(icon, onClick, style).AccessibleName(name).ToolTip(name);
    }

    private static StackLayout StyledIconButton(VectorPath icon, Func<string> name, Action onClick, Style style)
    {
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentNullException.ThrowIfNull(name);
        return Named(IconNodeButton(icon, onClick, style), name);
    }

    private static StackLayout IconNodeButton(VectorPath icon, Action onClick, Style style)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return Stack(Icon(icon))
            .AlignItems(Align.Center)
            .Style(style)
            .Padding(ButtonStyles.IconPadding)
            .Clickable(onClick);
    }

    private static StackLayout Named(StackLayout button, Func<string> name) =>
        button.AccessibleName(name).ToolTip(() => Text(name).Wrap());
}
