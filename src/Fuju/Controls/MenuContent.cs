using Fuju.Theming;

namespace Fuju;

/// <summary>What a <see cref="MenuLevel"/> needs of the menu it belongs to.</summary>
internal interface IMenuOwner
{
    MenuPresenter Look { get; }

    /// <summary>The scope the entries' actions run in; null for the one of the menu's nodes.</summary>
    Scope? OwnerScope { get; }

    /// <summary>For a menu of a menu bar: moves to the menu beside it.</summary>
    Action<int>? OnHorizontalSwitch { get; }

    /// <summary>For the arrow past the first (-1) or the last (1) item: whether the focus went elsewhere, rather than round.</summary>
    Func<int, bool>? Leave { get; }

    void Close();
}

/// <summary>The owner of entries shown inside another popup.</summary>
internal sealed class MenuContentOwner(Action close, Scope? scope, Func<int, bool>? leave, MenuPresenter? presenter) : IMenuOwner
{
    public MenuPresenter Look => presenter ?? AppTheme.Design.Menus;

    public Scope? OwnerScope => scope;

    public Action<int>? OnHorizontalSwitch => null;

    public Func<int, bool>? Leave => leave;

    public void Close() => close();
}

public static partial class UI
{
    /// <summary>
    /// The entries of a menu as a node, for a popup that shows a menu beside something else: the commands below a
    /// flyout's row of buttons, the actions under a preview. It has what a menu has inside its surface: the items as the
    /// design draws them, the arrows, <c>Home</c>, <c>End</c> and type-ahead, submenus, and the menu's semantics.
    /// </summary>
    /// <remarks>
    /// The popup around it is the application's or the control's: it draws the surface, pads and scrolls the entries, takes
    /// the focus to the first of them, and closes on <c>Escape</c>, which the entries leave to it, as they do <c>Tab</c>. For
    /// a menu on its own use <see cref="Modifiers.MenuFlyout{T}(T, MenuEntry[])"/>.
    /// </remarks>
    /// <param name="items">The entries.</param>
    /// <param name="close">Closes the popup; called after an entry is chosen, in a submenu too.</param>
    /// <param name="scope">
    /// The scope the entries' actions run in: the one that declares the popup (<see cref="Scope.Current"/> there), which
    /// outlives it. Without it they run in the scope of the popup's content, which ends as it closes.
    /// </param>
    /// <param name="leave">
    /// Called when an arrow goes past the first item (-1) or the last (1): moves the focus to what is beside the entries
    /// and returns <see langword="true"/>, or returns <see langword="false"/> to go round to the other end, as without it.
    /// </param>
    /// <param name="presenter">What draws the entries and their submenus instead of the design's <see cref="Design.Menus"/>.</param>
    public static Node MenuContent(MenuEntry[] items, Action close, Scope? scope = null, Func<int, bool>? leave = null, MenuPresenter? presenter = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(close);
        return new MenuLevel(new MenuContentOwner(close, scope, leave, presenter), null, items).BuildEntries();
    }
}
