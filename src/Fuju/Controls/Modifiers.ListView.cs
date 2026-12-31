using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Binds how far a list view is scrolled two ways to reactive state, as
    /// <see cref="ScrollOffset{T}(T, Func{Point}, Action{Point}?)"/> does for a list: the first value is where it opens, a
    /// changed one scrolls it there at once, and a scroll of any kind reports the new offset.
    /// </summary>
    public static ListViewNode<T, TKey> ScrollOffset<T, TKey>(this ListViewNode<T, TKey> list, Func<Point> offset, Action<Point>? onChanged = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ScrollOffsetBinding.Start(list.Items, offset, onChanged);
        return list;
    }

    /// <summary>Sets how many items can be selected in a <see cref="ListViewNode{T, TKey}"/>.</summary>
    public static ListViewNode<T, TKey> Selects<T, TKey>(this ListViewNode<T, TKey> list, SelectionMode mode)
        where TKey : notnull
    {
        list.SelectionKind = mode;
        return list;
    }

    /// <summary>
    /// Sets how many items can be selected in a <see cref="ListViewNode{T, TKey}"/> and binds the selection to
    /// application state.
    /// </summary>
    public static ListViewNode<T, TKey> Selects<T, TKey>(
        this ListViewNode<T, TKey> list,
        SelectionMode mode,
        Func<IReadOnlySet<TKey>> selected,
        Action<IReadOnlySet<TKey>> select)
        where TKey : notnull
    {
        list.SelectionKind = mode;
        list.BindSelection(selected, select);
        return list;
    }

    /// <summary>
    /// Selects one item at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>).
    /// </summary>
    /// <param name="list">The control.</param>
    /// <param name="selected">The selected item's key; tracked. A key no item has selects none.</param>
    /// <param name="select">Stores the key of the item the user selects, or <see langword="null"/> when they deselect it.</param>
    public static ListViewNode<T, TKey> Selects<T, TKey>(this ListViewNode<T, TKey> list, Func<TKey?> selected, Action<TKey?> select)
        where TKey : class
    {
        list.SelectionKind = SelectionMode.Single;
        list.BindSelection(SingleSelection.OfReference(selected), SingleSelection.ToReference(select));
        return list;
    }

    /// <summary>
    /// Selects one item at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>, with <c>Chosen</c> an <c>int?</c> for <c>int</c> keys).
    /// </summary>
    /// <param name="list">The control.</param>
    /// <param name="selected">The selected item's key; tracked. A key no item has selects none.</param>
    /// <param name="select">Stores the key of the item the user selects, or <see langword="null"/> when they deselect it.</param>
    public static ListViewNode<T, TKey> Selects<T, TKey>(this ListViewNode<T, TKey> list, Func<TKey?> selected, Action<TKey?> select)
        where TKey : struct
    {
        list.SelectionKind = SelectionMode.Single;
        list.BindSelection(SingleSelection.OfValue(selected), SingleSelection.ToValue(select));
        return list;
    }

    /// <summary>
    /// Sets the fixed extent along the list's flow axis (height when vertical, width when horizontal), or
    /// <see cref="float.NaN"/> for items sized to their content.
    /// </summary>
    [Modifier]
    public static ListViewNode<T, TKey> ItemHeight<T, TKey>(this ListViewNode<T, TKey> list, float height)
        where TKey : notnull
    {
        list.ItemExtent = height;
        return list;
    }

    /// <summary>Calls <paramref name="invoked"/> when an item is clicked or activated with <c>Enter</c>.</summary>
    public static ListViewNode<T, TKey> OnItemInvoked<T, TKey>(this ListViewNode<T, TKey> list, Action<T> invoked)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(invoked);
        list.SetInvoked(invoked);
        return list;
    }

    /// <summary>Sets the text matched by type-ahead navigation; the item's <c>ToString()</c> by default.</summary>
    public static ListViewNode<T, TKey> TypeAheadText<T, TKey>(this ListViewNode<T, TKey> list, Func<T, string> text)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(text);
        list.SetTextOf(text);
        return list;
    }

    /// <summary>
    /// Enables drag-and-drop reordering of items in the list view. Holding the drag near an end scrolls the list; a dragged
    /// item that is selected takes the other selected ones with it (<see cref="ListViewReorderEventArgs{T}.Items"/>).
    /// <c>Alt</c>+<c>Shift</c> and an arrow moves the current item, and those selected with it, by one place.
    /// </summary>
    /// <param name="list">The list view.</param>
    /// <param name="reorder">Called when a dragged item is dropped onto a valid insertion point.</param>
    /// <param name="canDrag">Optionally determines whether an item can start a drag.</param>
    /// <param name="canDrop">Optionally determines whether a proposed drop location is allowed.</param>
    public static ListViewNode<T, TKey> OnReorder<T, TKey>(
        this ListViewNode<T, TKey> list,
        Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag = null,
        Func<ListViewReorderEventArgs<T>, bool>? canDrop = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(reorder);
        list.Reorder(reorder, canDrag, canDrop);
        return list;
    }

    /// <summary>
    /// Lets the items of a list be reordered by dragging, as a list view's: an insertion line shows where an item would go,
    /// and holding the drag near an end scrolls the list. With <c>.ItemNavigation(...)</c>, a dragged item that is
    /// selected takes the other selected ones with it, and <c>Alt</c>+<c>Shift</c> and an arrow moves the current one.
    /// </summary>
    /// <param name="list">The list. It becomes a drop target for its own items; a row that starts a drag of its own keeps it.</param>
    /// <param name="reorder">Called when an item is dropped; it moves the items in the application's state.</param>
    /// <param name="canDrag">Whether an item can be dragged; every one can if <see langword="null"/>.</param>
    /// <param name="canDrop">Whether the item may go where it is being dragged.</param>
    public static ListNode<T, TKey> OnReorder<T, TKey>(
        this ListNode<T, TKey> list,
        Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag = null,
        Func<ListViewReorderEventArgs<T>, bool>? canDrop = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(reorder);
        list.Reorder ??= new ListReorderController<T, TKey>(list, list, static () => Theming.AppTheme.Design.Lists);
        list.Reorder.UpdateHandlers(reorder, canDrag, canDrop);
        return list;
    }

    /// <summary>
    /// Sets how the rows in view slide to their new places when items are inserted, removed or put in another order, while
    /// new rows fade in and removed ones fade out; <see langword="null"/> has them there at once. WinUI's 400 ms by default.
    /// </summary>
    public static ListViewNode<T, TKey> ItemMotion<T, TKey>(this ListViewNode<T, TKey> list, Animation.Motion? motion)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        list.Items.MoveMotion = motion;
        return list;
    }

    /// <summary>
    /// Lets the items of a list view be dragged out of it, as
    /// <see cref="DragItems{T, TKey}(ListNode{T, TKey}, Func{IReadOnlyList{T}, DragContent?}, Action{IReadOnlyList{T}, DragResult}?)"/> does those of a list.
    /// </summary>
    /// <param name="list">The list view.</param>
    /// <param name="content">What a drag of these items offers, or <see langword="null"/> not to drag them out.</param>
    /// <param name="ended">Called when the drag ends, with the items and what the drop did.</param>
    /// <example>
    /// <code>
    /// ListView(() =&gt; Files, f =&gt; f.Path, f =&gt; Text(f.Name))
    ///     .Selects(SelectionMode.Multiple)
    ///     .DragItems(files =&gt; new DragContent { Files = () =&gt; files.Select(f =&gt; f.Path).ToArray() });
    /// </code>
    /// </example>
    public static ListViewNode<T, TKey> DragItems<T, TKey>(this ListViewNode<T, TKey> list, Func<IReadOnlyList<T>, DragContent?> content,
        Action<IReadOnlyList<T>, DragResult>? ended = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        list.Items.DragItems(content, ended);
        return list;
    }

    /// <summary>
    /// Lets the items of a list be dragged out of it, to another control, window or application: every selected one when
    /// the item under the pointer is one of several selected, else that item alone (WinUI's <c>DragItemsStarting</c>).
    /// </summary>
    /// <param name="list">The list. A row that starts a drag of its own keeps it, and section headers start none.</param>
    /// <param name="content">
    /// What a drag of these items offers, or <see langword="null"/> not to drag them out: called when the drag starts, with
    /// the items in the list's order. The row under the pointer is the picture dragged, unless the content has another.
    /// </param>
    /// <param name="ended">
    /// Called when the drag ends, with the items and what the drop did: after <see cref="DragEffects.Move"/> the application
    /// removes them. With <c>.OnReorder(...)</c> the same drag also puts the items elsewhere in the list, if its content allows
    /// a move; that ends as a drag that nothing took, since the items are still there.
    /// </param>
    public static ListNode<T, TKey> DragItems<T, TKey>(this ListNode<T, TKey> list, Func<IReadOnlyList<T>, DragContent?> content,
        Action<IReadOnlyList<T>, DragResult>? ended = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(content);
        list.Drag.Content = content;
        list.Drag.Ended = ended;
        return list;
    }

    /// <summary>Has a list view draw its rows with a presenter of its own instead of the design's; see <see cref="ListPresenter"/>.</summary>
    /// <param name="list">The list view.</param>
    /// <param name="presenter">How the rows look.</param>
    public static ListViewNode<T, TKey> ItemPresenter<T, TKey>(this ListViewNode<T, TKey> list, ListPresenter presenter)
        where TKey : notnull
    {
        list.ItemPresenter = presenter;
        return list;
    }

    /// <summary>Sets whether rows show a check box in <see cref="SelectionMode.Toggle"/>; they do by default.</summary>
    /// <param name="list">The list view.</param>
    /// <param name="shows">Whether they do.</param>
    [Modifier]
    public static ListViewNode<T, TKey> CheckBoxes<T, TKey>(this ListViewNode<T, TKey> list, bool shows)
        where TKey : notnull
    {
        list.ShowsCheckBoxes = shows;
        return list;
    }

    /// <summary>
    /// Makes some of a list view's items the headers of the groups they start: each is pinned at the top while its group
    /// scrolls, looks as a header (<see cref="ListPresenter.GroupHeader"/>) around what the list view's content makes of it,
    /// and is not selected, reached by the keyboard or counted among the items.
    /// </summary>
    /// <param name="list">The list view.</param>
    /// <param name="isHeader">Which items are headers; <see langword="null"/> for none.</param>
    public static ListViewNode<T, TKey> GroupHeaders<T, TKey>(this ListViewNode<T, TKey> list, Func<T, bool>? isHeader)
        where TKey : notnull
    {
        list.SetGroupHeaders(isHeader);
        return list;
    }

    /// <summary>Puts a text or any content before a list view's first item, scrolling with the items; see <see cref="ListNode.HeaderNode"/>.</summary>
    /// <param name="list">The list view.</param>
    /// <param name="header">The content: <c>Slot(() =&gt; SearchBox())</c>; <see langword="null"/> for none.</param>
    public static ListViewNode<T, TKey> Header<T, TKey>(this ListViewNode<T, TKey> list, ContentSlot? header)
        where TKey : notnull
    {
        list.Items.HeaderNode = header?.ToNode();
        return list;
    }

    /// <summary>Puts a text or any content after a list view's last item, scrolling with the items; see <see cref="ListNode.FooterNode"/>.</summary>
    /// <param name="list">The list view.</param>
    /// <param name="footer">The content; <see langword="null"/> for none.</param>
    public static ListViewNode<T, TKey> Footer<T, TKey>(this ListViewNode<T, TKey> list, ContentSlot? footer)
        where TKey : notnull
    {
        list.Items.FooterNode = footer?.ToNode();
        return list;
    }

    /// <summary>Puts a text or any content before a list's first item, scrolling with the items; see <see cref="ListNode.HeaderNode"/>.</summary>
    /// <param name="list">The list.</param>
    /// <param name="header">The content: <c>Slot(() =&gt; SearchBox())</c>; <see langword="null"/> for none.</param>
    public static T Header<T>(this T list, ContentSlot? header)
        where T : ListNode
    {
        list.HeaderNode = header?.ToNode();
        return list;
    }

    /// <summary>Puts a text or any content after a list's last item, scrolling with the items; see <see cref="ListNode.FooterNode"/>.</summary>
    /// <param name="list">The list.</param>
    /// <param name="footer">The content; <see langword="null"/> for none.</param>
    public static T Footer<T>(this T list, ContentSlot? footer)
        where T : ListNode
    {
        list.FooterNode = footer?.ToNode();
        return list;
    }

    /// <summary>
    /// Calls <paramref name="configure"/> with each row the list makes, to put any modifier on the whole row: a context
    /// menu, a tooltip, a test identifier, a drag of its own, <c>.Enter(...)</c> and <c>.Exit(...)</c>.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="configure">
    /// Called once for each row made (rows are made as they come into view), after its own modifiers, with the item and the
    /// row; not tracked. A group's header is a row too.
    /// </param>
    /// <remarks>
    /// The menu key and <c>Shift</c>+<c>F10</c> open the current row's menu, and its tooltip opens for the keyboard as for
    /// the pointer. A <c>.DragSource(...)</c> takes the place of the drag of <c>.OnReorder(...)</c>.
    /// </remarks>
    public static ListViewNode<T, TKey> ItemContainer<T, TKey>(this ListViewNode<T, TKey> list, Action<T, Node> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(configure);
        list.SetItemContainer(configure);
        return list;
    }

    /// <summary>
    /// Sets which items can be used. A disabled one is drawn so, and clicks, the keyboard, ranges and <c>Control</c>+<c>A</c>
    /// pass over it, whether its row is in view or not.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="isEnabled">Whether an item can be used; tracked for the rows there are.</param>
    public static ListViewNode<T, TKey> ItemEnabled<T, TKey>(this ListViewNode<T, TKey> list, Func<T, bool> isEnabled)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(isEnabled);
        list.SetItemEnabled(isEnabled);
        return list;
    }
}
