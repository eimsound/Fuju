using Fuju.Accessibility;

namespace Fuju;

// The overlay controls' semantics: what their behaviours tell
// assistive technologies. A popup's content is exposed where its node is attached (see SemanticTree.Collect), so a
// menu, a drop-down or a flyout appears under the control that opened it.

public sealed partial class FlyoutBehaviour : ISemanticBehaviour
{
    // The target expands its flyout: ExpandCollapse while it can open, expanded while open.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        bool open = IsOpen;
        semantics.Expanded(open).HasPopup(PopupKind.Dialog).Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Expand:
                Open();
                return true;
            case SemanticAction.Collapse:
                Close();
                return true;
            default:
                return false;
        }
    }
}

public sealed partial class ToolTipBehaviour : ISemanticBehaviour
{
    // The owner's help text is the tooltip's: described while it shows (its content exists only then).
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        if (IsOpen && Popup.Popup is { IsClosed: false, Root: { } root })
        {
            semantics.Actions(SemanticActions.HideTooltip);
            if ((DescribingName ?? SemanticTree.PlainText(root)) is { } text)
                semantics.Description(text);
        }
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (request.Action != SemanticAction.HideTooltip)
            return false;
        Close();
        return true;
    }
}

public sealed partial class MenuBehaviour : ISemanticBehaviour
{
    // A menu flyout makes its target a menu button: it has a menu, expanded and controlling it while open. A context
    // menu does not: its target keeps its own role and states, and offers ShowContextMenu, which opens the menu as the
    // menu key does. ARIA's aria-haspopup and aria-expanded describe what activating the element shows, and UI
    // Automation's adapter turns has-popup into ExpandCollapse in place of Invoke, which would make a button with a
    // context menu "collapsed".
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        if (IsContextMenu)
        {
            semantics.Actions(SemanticActions.ShowContextMenu);
            return;
        }

        bool open = IsOpen;
        semantics.HasPopup(PopupKind.Menu).Expanded(open).Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root); // ARIA's menu button references its open menu (aria-controls).
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.ShowContextMenu when IsContextMenu:
                OpenAtTarget();
                return true;
            case SemanticAction.Expand when !IsContextMenu:
                Open();
                return true;
            case SemanticAction.Collapse when !IsContextMenu:
                Close();
                return true;
            default:
                return false;
        }
    }
}

internal sealed partial class MenuLevel : ISemanticBehaviour
{
    // A menu's (or a submenu's) popup root.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) => semantics.Role(SemanticRole.Menu).Orientation(Orientation.Vertical);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request) => false;
}

public abstract partial class MenuEntry : ISemanticBehaviour
{
    // An entry of a menu: a command, a check item (Toggle), a radio item (SelectionItem), a submenu, a separator, or the
    // group a header names.
    // Invoking clicks the entry's row, the path the pointer takes; a submenu expands and collapses its popup.
    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        switch (this)
        {
            case MenuFlyoutSeparatorEntry:
                semantics.Role(SemanticRole.Splitter).Orientation(Orientation.Horizontal);
                return;
            case MenuFlyoutHeaderEntry:
                // The group of the entries a header names (see MenuLevel.Build), named by its text.
                semantics.Role(SemanticRole.Group);
                break;
            case ToggleMenuFlyoutItemEntry toggle:
                semantics.Role(SemanticRole.MenuItemCheckBox).Toggled(toggle.IsChecked());
                break;
            case RadioMenuFlyoutItemEntry radio:
                semantics.Role(SemanticRole.MenuItemRadio).Toggled(radio.IsSelected());
                break;
            case MenuFlyoutSubItemEntry:
                semantics.Role(SemanticRole.MenuItem).HasPopup(PopupKind.Menu);
                if (PopupNode.FindAttached<MenuLevel.SubMenu>(semantics.Node) is { } subMenu)
                {
                    bool open = subMenu.IsOpen;
                    semantics.Expanded(open).Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
                    if (open && subMenu.Popup.Popup is { IsClosed: false, Root: { } root })
                        semantics.Controls(root);
                }

                break;
            default:
                semantics.Role(SemanticRole.MenuItem);
                break;
        }

        if (Text is { Length: > 0 } name)
            semantics.Name(name); // Content without a name is named by the text inside it.
        if (Accelerator is { } accelerator)
            semantics.KeyboardShortcut(accelerator);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        if (this is MenuFlyoutSubItemEntry && PopupNode.FindAttached<MenuLevel.SubMenu>(node) is { } subMenu)
        {
            switch (request.Action)
            {
                case SemanticAction.Expand:
                    subMenu.Open();
                    return true;
                case SemanticAction.Collapse:
                    subMenu.Close();
                    return true;
            }
        }

        return false;
    }
}
