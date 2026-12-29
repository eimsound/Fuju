using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

// The menu of selected text: Copy and Select All, on a secondary click on the text and on the menu key.
public sealed partial class SelectionArea
{
    private readonly Scope? _ownerScope;
    private readonly Action<ContextRequestedEventArgs> _contextHandler;
    private MenuBehaviour? _menu;

    /// <summary>What the application makes of the standard commands (<c>.EditMenu(...)</c>), if anything.</summary>
    internal Func<TextEditMenu, MenuEntry[]>? CustomizeMenu { get; set; }

    /// <summary>The menu, once it has opened; for tests.</summary>
    internal MenuBehaviour? Menu => _menu;

    /// <summary>
    /// Opens the menu for a secondary click on the area's text, which first moves the caret there unless it is on the
    /// selection, as in a text box, or for the menu key while the area has the focus.
    /// </summary>
    private void OpenMenu(ContextRequestedEventArgs e)
    {
        if (e.Position is { } position)
        {
            if (e.Target is not { } target || !TextCursor.Instance.Applies(target, _node) ||
                !Locate(position, out Node participant, out int offset) || !PositionOf(participant, offset, out SelectionEndpoint at))
            {
                return; // A button, a picture, the space between: not the text's.
            }

            _node.Focus(FocusOrigin.Pointer);
            if (!HasSelection || Compare(at, _start) < 0 || Compare(at, _end) > 0)
                SetEndpoints(at, at);
        }
        else if (e.Target != _node)
        {
            return; // A control inside the area has the focus.
        }

        if (CustomizeMenu is not null && Reactive.Untracked(MenuItems).Length == 0)
            return; // The application leaves nothing to show.
        if (_menu is null)
        {
            Scope.Activation activation = _ownerScope is { } scope ? scope.Enter() : Scope.EnterNone();
            try
            {
                _menu = new MenuBehaviour(_node, MenuItems, atPoint: true);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        _menu.OnContextRequested(e);
    }

    private MenuEntry[] MenuItems()
    {
        MenuEntry[] items =
        [
            UI.MenuFlyoutItem(() => ControlStrings.At(_node).Copy, () => Copy(), isEnabled: () => HasSelection).As(TextCommand.Copy),
            UI.MenuFlyoutItem(() => ControlStrings.At(_node).SelectAll, SelectAll).As(TextCommand.SelectAll),
        ];
        return TextEditMenu.Build(items, isEditBar: false, CustomizeMenu);
    }

    /// <summary>
    /// Whether the application answers context requests on a node or around it, other than through a selection area: its
    /// menu for a row, a card or the page is then the one a click on the text in it opens.
    /// </summary>
    private static bool HasOtherContextHandler(Node node)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n.InteractionState?.Input?.ContextRequested is { } handler &&
                !(n.SelectionMarker is NodeSelection { Area: { } area } && ReferenceEquals(handler, area._contextHandler)))
            {
                return true;
            }
        }

        return false;
    }
}
