using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

public sealed partial class MenuBehaviour
{
    /// <summary>A context request for <see cref="Modifiers.NativeContextMenu{T}(T, MenuEntry[])"/>: the system's menu where the window has one, else the drawn menu.</summary>
    internal void OnNativeContextRequested(ContextRequestedEventArgs e)
    {
        if (!MakeEntries(e))
            return; // Nothing to show here: the request goes on to the nodes around this one.
        Point at = e.Position ?? TargetCorner();
        if (e.Host.WindowIfCreated is IPlatformContextMenu native &&
            native.ShowContextMenu(_items ?? _requested!, at, Target.IsRightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight, InvokeChosen))
            _requested = null; // The system's menu has them.
        else
            ShowAt(at);
        e.Handled = true;
    }

    private void InvokeChosen(MenuEntry entry) => InvokeIn(OwnerScope, Target.Host, entry);

    /// <summary>
    /// Runs an entry the system's menu reports as chosen: in <paramref name="scope"/> (or outside every scope once it is
    /// disposed), with <paramref name="host"/> as the window being handled, unless the entry is disabled now.
    /// </summary>
    internal static void InvokeIn(Scope? scope, WindowHost? host, MenuEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsSeparator || entry.IsHeader || entry is MenuFlyoutSubItemEntry)
            return;
        WindowHost? outer = WindowHost.EnterHandling(host);
        Scope.Activation activation = scope is { IsDisposed: false } live ? live.Enter() : Scope.EnterNone();
        try
        {
            if (entry.IsEnabled is not { } enabled || enabled())
                entry.Invoke();
        }
        finally
        {
            Scope.Exit(activation);
            WindowHost.ExitHandling(outer);
        }
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Gives the node a context menu that the system shows where it has one, and that is otherwise the drawn menu of
    /// <see cref="ContextMenu{T}(T, MenuEntry[])"/>. It opens on the same requests: a secondary click, a
    /// <c>Control</c>-click on Apple systems, a long press, and the menu key or <c>Shift</c>+<c>F10</c> while the node
    /// or something in it has focus.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">The entries, as for <see cref="ContextMenu{T}(T, MenuEntry[])"/>.</param>
    /// <remarks>
    /// <para>
    /// On macOS the menu is an <c>NSMenu</c>, at the pointer, or below the node's start corner for the keyboard. Its
    /// items have the entries' texts, separators and submenus, and a header is AppKit's section header; an accelerator becomes the item's key equivalent, shown
    /// at the end; check and radio items show a check mark; and whether an item is enabled, checked or selected is read
    /// when the menu opens. Icons are not shown. A chosen item's action runs on the UI thread in the scope of the code
    /// that attached the menu, as the drawn menu's does.
    /// </para>
    /// <para>
    /// On Windows the menu is a Win32 popup menu, placed the same way and laid out from right to left in a
    /// right-to-left node. Its items have the entries' texts with the accelerator's text at the end (text only: the
    /// menu handles no shortcut), separators and submenus; a header is a disabled item, as Win32 menus have no header; check items show a check mark and radio items a radio mark;
    /// whether an item is enabled, checked or selected is read when the menu and each submenu open. Icons are not
    /// shown. It has the window's light or dark theme where the system lets an application choose it (Windows 10
    /// version 1903 and later). Closing it, keyboard navigation and animation are the system's.
    /// </para>
    /// <para>
    /// On Linux, and in a window whose platform shows no system menu, it is the drawn menu. For accessibility the node
    /// is described as with <see cref="ContextMenu{T}(T, MenuEntry[])"/> (it keeps its role and offers the "show context
    /// menu" action, and <see cref="MenuBehaviour.Of(Node)"/> finds the menu); that action opens the drawn menu.
    /// </para>
    /// </remarks>
    public static T NativeContextMenu<T>(this T node, params MenuEntry[] items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        return AttachNativeContextMenu(node, new MenuBehaviour(node, items, atPoint: true));
    }

    /// <summary>
    /// Gives the node a context menu that the system shows where it has one, whose entries are made each time it opens;
    /// otherwise as <see cref="NativeContextMenu{T}(T, MenuEntry[])"/>.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">Makes the entries, as for <see cref="ContextMenu{T}(T, Func{MenuEntry[]}, MenuFlyoutOptions?)"/>.</param>
    public static T NativeContextMenu<T>(this T node, Func<MenuEntry[]> items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        return AttachNativeContextMenu(node, new MenuBehaviour(node, items, atPoint: true));
    }

    /// <summary>
    /// Gives the node a context menu that the system shows where it has one, whose entries are made for each request;
    /// otherwise as <see cref="NativeContextMenu{T}(T, MenuEntry[])"/>.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="items">Makes the entries for a request, as for <see cref="ContextMenu{T}(T, Func{ContextRequestedEventArgs, MenuEntry[]}, MenuFlyoutOptions?)"/>.</param>
    public static T NativeContextMenu<T>(this T node, Func<ContextRequestedEventArgs, MenuEntry[]> items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        return AttachNativeContextMenu(node, new MenuBehaviour(node, items));
    }

    private static T AttachNativeContextMenu<T>(T node, MenuBehaviour menu)
        where T : Node
    {
        node.OnContextRequested(menu.OnNativeContextRequested);
        node.AddSemanticBehaviour(menu);
        return node;
    }
}
