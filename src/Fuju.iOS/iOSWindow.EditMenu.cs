extern alias ios;

using ios::CoreGraphics;
using ios::Foundation;
using Fuju.Platform;
using ios::ObjCRuntime;
using ios::UIKit;

namespace Fuju.iOS;

/// <summary>
/// The system's edit menu (<see cref="UIEditMenuInteraction"/>) as a text's edit bar, and the standard edit actions
/// (<c>cut:</c>, <c>copy:</c>, <c>paste:</c>, <c>selectAll:</c>) the menu, a hardware keyboard's shortcuts and the
/// keyboard's own buttons send to the view.
/// </summary>
/// <remarks>
/// Paste goes through the system's own <c>paste:</c> item, so that reading what another application copied asks for no
/// permission: the system grants it to a paste the user made with its menu or the keyboard's paste button. A hardware
/// keyboard's ⌘V is left to the system as well, which sends <c>paste:</c> for it as it does to a text field
/// (<c>IsSystemPaste</c> in <c>iOSWindow.cs</c>). A paste that comes from anywhere else (a drawn menu, the application's
/// own code) still prompts.
/// </remarks>
internal sealed partial class iOSWindow : IPlatformEditMenu
{
    private UIEditMenuInteraction? _editMenu;
    private EditMenuDelegate? _editMenuDelegate;
    private UIEditMenuConfiguration? _editMenuShown;
    private IEditMenuSource? _editMenuSource;
    private CGRect _editMenuAround;

    /// <inheritdoc/>
    public void ShowEditMenu(Rect around, IEditMenuSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_closed)
            return;
        iOSWindow root = Root;
        CGRect rect = new(around.X, around.Y, Math.Max(1, around.Width), Math.Max(1, around.Height));
        if (root != this)
            rect = _view.ConvertRectToView(rect, root._view);
        root.PresentEditMenu(rect, source);
    }

    /// <inheritdoc/>
    public void HideEditMenu() => Root.DismissEditMenu();

    private void PresentEditMenu(CGRect around, IEditMenuSource source)
    {
        if (_editMenu is null)
        {
            _editMenuDelegate = new EditMenuDelegate(this);
            _editMenu = new UIEditMenuInteraction(_editMenuDelegate);
            _view.AddInteraction(_editMenu);
        }

        _editMenuSource = source;
        _editMenuAround = around;
        _editMenuShown = UIEditMenuConfiguration.Create(null, new CGPoint(around.X + (around.Width / 2), around.Y));
        _editMenu.PresentEditMenu(_editMenuShown);
    }

    private void DismissEditMenu()
    {
        if (_editMenuSource is null)
            return;
        _editMenuSource = null;
        _editMenuShown = null;
        _editMenu?.DismissMenu();
    }

    private static TextCommand CommandOf(Selector action) => action.Name switch
    {
        "cut:" => TextCommand.Cut,
        "copy:" => TextCommand.Copy,
        "paste:" => TextCommand.Paste,
        "selectAll:" => TextCommand.SelectAll,
        _ => TextCommand.None,
    };

    private static string SelectorOf(TextCommand command) => command switch
    {
        TextCommand.Cut => "cut:",
        TextCommand.Copy => "copy:",
        TextCommand.Paste => "paste:",
        _ => "selectAll:",
    };

    /// <summary>
    /// <c>canPerformAction:withSender:</c> for a standard edit action: while the edit menu is shown, its commands; else,
    /// for a shortcut or the keyboard's buttons, what the focused text box can do now. Paste needs text on the
    /// pasteboard, or something else the application takes (<see cref="IWindowEvents.MayPaste"/>), which the system tells
    /// without reading it, as a text field's menu shows Paste. It applies without a text box too, where the application
    /// takes pastes.
    /// </summary>
    /// <returns>Whether it applies, or null for an action that is not a standard edit action.</returns>
    internal bool? CanPerformEditAction(Selector action)
    {
        TextCommand command = CommandOf(action);
        if (command == TextCommand.None)
            return null;
        if (_closed)
            return false;
        if (command == TextCommand.Paste && !_events.MayPaste)
            return false;
        if (_editMenuSource is { } source)
            return source.EditCommands.Contains(command);
        if (command == TextCommand.Paste)
            return true;
        if (!_textInput.IsActive)
            return false;
        TextInputContent content = _textInput.Content;
        return command switch
        {
            TextCommand.Cut or TextCommand.Copy => !content.IsAvailable || content.SelectionEnd > content.SelectionStart,
            TextCommand.SelectAll => !content.IsAvailable || content.Length > 0,
            _ => true,
        };
    }

    /// <summary>A standard edit action: the edit menu's command, or else the focused text box's.</summary>
    internal void PerformEditAction(TextCommand command)
    {
        if (_closed)
            return;
        if (_editMenuSource is { } source)
        {
            _editMenuSource = null;
            _editMenuShown = null;
            source.Perform(command);
            return;
        }

        // Not the keyboard's own edit: it is told about the change as about a tap's.
        if (_textInput.IsActive || command == TextCommand.Paste)
            _events.OnTextCommand(command, extendSelection: false);
    }

    /// <summary>An item of the application's own in the edit menu.</summary>
    private void PerformEditItem(int index)
    {
        if (_closed || _editMenuSource is not { } source)
            return;
        _editMenuSource = null;
        _editMenuShown = null;
        source.PerformItem(index);
    }

    private UIMenu MenuFor(UIMenuElement[] suggested)
    {
        if (_editMenuSource is not { } source)
            return UIMenu.Create([]);
        ReadOnlySpan<EditMenuItem> shown = source.EditItems;
        var items = new List<UIMenuElement>(shown.Length);
        for (int i = 0; i < shown.Length; i++)
        {
            TextCommand command = shown[i].Command;
            if (command is not (TextCommand.Cut or TextCommand.Copy or TextCommand.Paste or TextCommand.SelectAll))
            {
                int index = i;
                items.Add(UIAction.Create(shown[i].Title, null, null, _ => PerformEditItem(index))); // The application's own.
                continue;
            }

            // The system's own item where it suggests one: its title, and for Paste the read without a prompt.
            if (FindSuggested(suggested, SelectorOf(command)) is { } own)
            {
                items.Add(own);
                continue;
            }

            if (command == TextCommand.Paste)
                continue; // Not without the system's item: a paste of ours would prompt.
            TextCommand picked = command;
            items.Add(UIAction.Create(source.TitleOf(command), null, null, _ => PerformEditAction(picked)));
        }

        return UIMenu.Create("", null, UIMenuIdentifier.None, UIMenuOptions.DisplayInline, [.. items]);
    }

    private static UIMenuElement? FindSuggested(UIMenuElement[] elements, string selector)
    {
        foreach (UIMenuElement element in elements)
        {
            if (element is UICommand command && command.Action?.Name == selector)
                return element;
            if (element is UIMenu menu && FindSuggested(menu.Children, selector) is { } found)
                return found;
        }

        return null;
    }

    private void OnEditMenuDismissed(UIEditMenuConfiguration configuration)
    {
        if (_editMenuShown is null || configuration.Handle != _editMenuShown.Handle || _editMenuSource is not { } source)
            return;
        _editMenuSource = null;
        _editMenuShown = null;
        source.OnDismissed();
    }

    private sealed class EditMenuDelegate(iOSWindow window) : NSObject, IUIEditMenuInteractionDelegate
    {
        [Export("editMenuInteraction:menuForConfiguration:suggestedActions:")]
        public UIMenu? GetMenu(UIEditMenuInteraction interaction, UIEditMenuConfiguration configuration, UIMenuElement[] suggestedActions) =>
            window.MenuFor(suggestedActions);

        [Export("editMenuInteraction:targetRectForConfiguration:")]
        public CGRect GetTargetRect(UIEditMenuInteraction interaction, UIEditMenuConfiguration configuration) => window._editMenuAround;

        [Export("editMenuInteraction:willDismissMenuForConfiguration:animator:")]
        public void WillDismissMenu(UIEditMenuInteraction interaction, UIEditMenuConfiguration configuration, IUIEditMenuInteractionAnimating animator) =>
            window.OnEditMenuDismissed(configuration);
    }
}
