using System.Text;
using Fuju;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: drop-files
public sealed partial class Attachments : Component
{
    [State] public partial string Names { get; set; } = "Drop files here";

    protected override Node Build() =>
        Text(() => Names).Padding(24).TestId("drop")
            .DropTarget(DragEffects.Copy, DataFormat.Files)
            .DragOver(s => s.Background(FluentColors.SubtleFillColorSecondary))
            .OnDrop(async e =>
            {
                StorageItem[]? files = await e.Data.GetFilesAsync();
                Names = string.Join(", ", files?.Select(f => f.Name) ?? []);
            });
}
// endsnippet: drop-files

public sealed class Card(string title)
{
    public string Title { get; } = title;
}

// snippet: cards
public sealed partial class Board : Component
{
    private static readonly DataFormat CardFormat = DataFormat.Custom("com.example.card");

    public StateList<Card> Todo { get; } = [new Card("Write the guide")];
    public StateList<Card> Done { get; } = [];

    protected override Node Build() =>
        Row(
            Column(For(() => Todo, card => card, card =>
                Text(card.Title).Padding(8).DragSource(
                    () => new DragContent { Text = () => card.Title }
                        .Add(CardFormat, () => card, c => Encoding.UTF8.GetBytes(((Card)c).Title)),
                    result =>
                    {
                        if (result.Effect == DragEffects.Move)
                            Todo.Remove(card);
                    }))).TestId("todo"),
            Column(For(() => Done, card => card, card => Text(card.Title).Padding(8))).Grow().Padding(24).TestId("done")
                .DropTarget(DragEffects.Move, CardFormat)
                .OnDrop(e =>
                {
                    if (e.Data.GetLocal(CardFormat) is Card card)
                        Done.Add(card);
                })
        ).Gap(16);
}
// endsnippet: cards

public sealed partial class TextTarget : Component
{
    public Exception? ReadDuringHover { get; private set; }
    [State] public partial string Received { get; set; } = "";

    protected override Node Build() =>
        // snippet: formats-then-data
        Text(() => Received).Padding(24).TestId("text")
            .DropTarget(DragEffects.Copy, DataFormat.Text)
            .OnDragEnter(e =>
            {
                // While the drag hovers, only its formats are visible.
                if (!e.Data.Contains(DataFormat.Text))
                    e.Effect = DragEffects.None;
            })
            .OnDrop(async e => Received = await e.Data.GetTextAsync() ?? "");
        // endsnippet: formats-then-data

    public Node Hasty() =>
        Text("Hasty").Padding(24).TestId("hasty")
            .DropTarget(DragEffects.Copy, DataFormat.Text)
            // snippet: read-too-early
            .OnDragEnter(e =>
            {
                try
                {
                    _ = e.Data.GetTextAsync(); // Throws InvalidOperationException: nothing is readable before the drop.
                }
                catch (InvalidOperationException error)
                {
                    ReadDuringHover = error;
                }
            });
            // endsnippet: read-too-early
}

public sealed partial class TwoBehaviours : Component
{
    public int Moves { get; private set; }

    protected override Node Build() =>
        Column(
            // snippet: last-wins
            Text("Card").Padding(8).TestId("drag-source-wins")
                .Draggable(e => Moves++)
                .DragSource(() => new DragContent { Text = () => "Card" }), // Applied last: a system drag.
            Text("Handle").Padding(8).TestId("draggable-wins")
                .DragSource(() => new DragContent { Text = () => "Handle" })
                .Draggable(e => Moves++, threshold: 4), // Applied last: moved within the window, no system drag.
            // endsnippet: last-wins
            Text("Bin").Padding(24).TestId("bin").DropTarget(DragEffects.Copy | DragEffects.Move)
        );
}
