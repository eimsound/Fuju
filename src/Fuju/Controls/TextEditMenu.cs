using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The commands a text offers, before they are shown: a text box's edit menu or edit bar, or a selection area's. What the function given to
/// <c>.EditMenu(...)</c> receives, to add entries of its own or leave some out.
/// </summary>
/// <remarks>
/// A new one is made each time the menu or the bar opens. The entries' texts follow the window's language, and each is
/// enabled when its command applies.
/// </remarks>
public sealed class TextEditMenu
{
    internal TextEditMenu(MenuEntry[] items, bool isEditBar)
    {
        Items = items;
        IsEditBar = isEditBar;
    }

    /// <summary>
    /// Whether the entries are for the edit bar, a finger's commands in a row above the selection, rather than for the
    /// menu a secondary click or the menu key opens. The bar shows the entries that are enabled, by their texts only: it
    /// has no place for a separator, a header or a submenu, and leaves them out.
    /// </summary>
    public bool IsEditBar { get; }

    /// <summary>The standard entries, in order.</summary>
    public MenuEntry[] Items { get; }

    /// <summary>Cut, or <see langword="null"/> where it is not offered (a selection area).</summary>
    public MenuEntry? Cut => Find(TextCommand.Cut);

    /// <summary>Copy.</summary>
    public MenuEntry? Copy => Find(TextCommand.Copy);

    /// <summary>Paste, or <see langword="null"/> where it is not offered: a selection area, or a clipboard known to hold no text.</summary>
    public MenuEntry? Paste => Find(TextCommand.Paste);

    /// <summary>Undo, or <see langword="null"/> where it is not offered (the edit bar, a selection area).</summary>
    public MenuEntry? Undo => Find(TextCommand.Undo);

    /// <summary>Select All.</summary>
    public MenuEntry? SelectAll => Find(TextCommand.SelectAll);

    /// <summary>The entries to show: the standard ones, or what the application makes of them.</summary>
    internal static MenuEntry[] Build(MenuEntry[] items, bool isEditBar, Func<TextEditMenu, MenuEntry[]>? customize) =>
        customize is null ? items : customize(new TextEditMenu(items, isEditBar)) ?? [];

    private MenuEntry? Find(TextCommand command)
    {
        foreach (MenuEntry entry in Items)
        {
            if (entry.StandardCommand == command)
                return entry;
        }

        return null;
    }
}

public static partial class TextModifiers
{
    /// <summary>
    /// Changes the commands a text offers: the edit menu that a secondary click or the menu key opens, and the edit bar a
    /// finger gets. The function receives the standard entries each time either opens and returns those to show, in order.
    /// It works on a text box, on a <c>.Selectable()</c> text and on a <c>.SelectionArea()</c>.
    /// </summary>
    /// <param name="node">The text box, or the node that has the selection, after <c>.Selectable()</c> or <c>.SelectionArea()</c>.</param>
    /// <param name="items">Returns the entries to show; none shows nothing. A later call replaces an earlier one.</param>
    /// <remarks>
    /// <c>.ContextMenu(...)</c> on the node replaces the menu and the bar altogether; this keeps them. A selection area that
    /// is part of one around it (a <c>.Selectable()</c> text in a <c>.SelectionArea()</c>) shows the outer one's commands.
    /// On iOS the bar is the system's edit menu, with the application's entries among the system's.
    /// A box drawn by the browser or the system's own text field has that field's menu.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The node is neither a text box nor has a selection of its own.</exception>
    /// <example>
    /// <code>
    /// TextField(() =&gt; Body, v =&gt; Body = v).EditMenu(menu =&gt; [.. menu.Items, MenuFlyoutItem("Insert name", InsertName)])
    /// </code>
    /// </example>
    public static T EditMenu<T>(this T node, Func<TextEditMenu, MenuEntry[]> items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(items);
        if (node is TextEditorNode editor)
            editor.CustomizeMenu = items;
        else if (node.SelectionMarker is NodeSelection { Area: { } area })
            area.CustomizeMenu = items;
        else
            throw new InvalidOperationException("The node has no text commands: use .EditMenu(...) on a text box, or after .Selectable() or .SelectionArea().");
        return node;
    }
}
