using Fuju;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using static Fuju.UI;

namespace ControlsData;

public sealed record Contact(string Name, bool IsHeader = false, bool IsBlocked = false);

// snippet: row-container
public sealed partial class Contacts(StateList<Contact> contacts) : Component
{
    [State] public partial string Filter { get; set; } = "";

    protected override Node Build() =>
        ListView(() => contacts.Where(c => c.IsHeader || c.Name.Contains(Filter)), c => c.Name, c => Text(c.Name))
            .Header(Slot(() => TextField(() => Filter, t => Filter = t)))
            .GroupHeaders(c => c.IsHeader)
            .ItemEnabled(c => !c.IsBlocked)
            .ItemContainer((c, row) =>
            {
                if (!c.IsHeader)
                    row.TestId(c.Name).ContextMenu(MenuFlyoutItem("Remove", () => contacts.Remove(c)));
            })
            .Grow();
}
// endsnippet: row-container

// snippet: list-presenter
public sealed class PillRows : ListPresenter
{
    private static readonly Style s_plain = new Style().CornerRadius(12).Hover(s => s.Background(ThemeColors.HoverFill));
    private static readonly Style s_chosen = new Style().CornerRadius(12).Background(ThemeColors.Accent).Foreground(ThemeColors.OnAccent);

    public override bool ShowsSelectionIndicator => false;
    public override Edges ItemMargin(Orientation orientation) => new(8, 1, 8, 1);
    public override Style ItemStyle(ListItemContext item) => item.IsSelected ? s_chosen : s_plain;
}
// endsnippet: list-presenter

public static class ListPresenterUse
{
    public static Node Build() =>
// snippet: list-presenter-use
ListView(() => Mailboxes, m => m, m => Text(m)).ItemPresenter(new PillRows())
// endsnippet: list-presenter-use
        .Grow();

    private static string[] Mailboxes { get; } = ["Inbox", "Sent"];
}

// snippet: item-navigation
public sealed partial class Sidebar(string[] places) : Component
{
    private readonly ItemNavigator<string> _navigator = new();

    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        List(() => places, p => p, p => Text(p).Padding(12, 8)
                .Background(() => _navigator.IsSelected(p) ? ThemeColors.PressedFill : ThemeColors.WindowBackground)
                .FocusVisible(s => s.FocusVisual()))
            .ItemNavigation(_navigator, invoked: p => Opened = p)
            .Grow();
}
// endsnippet: item-navigation

// snippet: item-navigation-for
public sealed class Tags(string[] tags) : Component
{
    public ItemNavigator<string> Navigator { get; } = new(SelectionMode.Toggle);

    protected override Node Build()
    {
        ForNode<string, string> items = For(() => tags, t => t, t => Text(() => Navigator.IsSelected(t) ? "✓ " + t : t).Padding(8, 4));
        return Wrap(items).Gap(8).ItemNavigation(Navigator, items);
    }
}
// endsnippet: item-navigation-for

public sealed record Card(string Title, string Column);

// snippet: drag-items
public sealed class Board(StateList<Card> cards) : Component
{
    private static readonly DataFormat s_cards = DataFormat.Custom("com.example.cards");

    protected override Node Build() =>
        Row(Lane("To do"), Lane("Done")).Gap(12).AlignItems(Align.Stretch);

    private Node Lane(string name) =>
        DropBetween(
                ListView(() => cards.Where(c => c.Column == name), c => c.Title, c => Text(c.Title))
                    .Selects(SelectionMode.Multiple)
                    .DragItems(items => new DragContent { Text = () => string.Join("\n", items.Select(c => c.Title)) }
                        .Add(s_cards, () => items)),
                s_cards, e => Move((IReadOnlyList<Card>)e.Drop.Data.GetLocal(s_cards)!, name, e.Index))
            .Grow();

    private void Move(IReadOnlyList<Card> moved, string column, int index)
    {
        List<Card> lane = [.. cards.Where(c => c.Column == column)];
        Card? next = lane.Skip(index).FirstOrDefault(c => !moved.Contains(c)); // What they go before.
        foreach (Card card in moved)
            cards.Remove(card);
        int at = next is null ? cards.Count : cards.IndexOf(next);
        cards.InsertRange(at, moved.Select(c => c with { Column = column }));
    }
}
// endsnippet: drag-items
