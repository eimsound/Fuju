using Fuju;
using static Fuju.UI;

namespace ControlsBasic;

public static class Slots
{
    // snippet: slot-control
    public static Node Tile(ContentSlot label, IconSlot? icon = null, Action? onClick = null)
    {
        RowLayout row = Row().Gap(8).Padding(12, 8);
        if (icon is not null)
            row.Add(Icon(icon).Width(20).Height(20));
        row.Add(label.ToNode(static text => text.MaxLines(1))); // Only for a text; content is shown as it is.
        row.Clickable(onClick ?? (() => { }));
        return label.IsText ? row : row.AccessibleName(label);  // A text inside names the row by itself.
    }
    // endsnippet: slot-control

    // snippet: slot-item
    public sealed class Place(ContentSlot label) : IItemEntry
    {
        public ContentSlot Label { get; } = label;

        public Action<Node>? ConfigureContainer { get; set; }
    }

    public static Node Places(params Place[] places)
    {
        ColumnLayout column = Column();
        foreach (Place place in places)
        {
            Node container = Tile(place.Label);
            place.ApplyItemContainer(container); // Last, so that the application has the final word.
            column.Add(container);
        }

        return column;
    }
    // endsnippet: slot-item
}

public sealed partial class SlotExamples : Component
{
    [State] public partial int Unread { get; set; } = 3;
    [State] public partial bool IsOpen { get; set; }

    protected override Node Build() =>
        Column(
            // snippet: slots
            Slots.Tile("Inbox", Glyphs.Search),                               // a text and a path, as they are
            Slots.Tile(Slot(() => $"Inbox ({Unread})")),                      // a text that follows state
            Slots.Tile(Slot(() => Row(Text("Inbox"), Text(() => $"{Unread}")).Gap(4))), // any content
            Slots.Tile(Slot(() => Text(() => $"{Unread}"), "Unread mail")),   // content with a name
            Slots.Tile("Folders", Slot(() => IsOpen ? Glyphs.ChevronDown : Glyphs.ChevronEnd), () => IsOpen = !IsOpen),
            Slots.Tile("Party", Slot(() => Text("🎉")))
            // endsnippet: slots
            ,
            // snippet: slot-item-use
            Slots.Places(
                new Slots.Place("Home").ItemContainer(c => c.TestId("home").ToolTip("Your files")),
                new Slots.Place("Archive").ItemContainer(c => c.Enabled(() => Unread == 0)))
            // endsnippet: slot-item-use
        );
}
