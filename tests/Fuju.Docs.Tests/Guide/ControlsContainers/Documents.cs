using Fuju;
using static Fuju.UI;

namespace ControlsContainers;

// snippet: keyed-tabs
public sealed class Document(int id, string name)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
}

public sealed partial class Documents : Component
{
    private int _nextId = 3;

    public StateList<Document> Open { get; } = [new(1, "Notes"), new(2, "Plans")];

    [State] public partial int SelectedId { get; set; }

    public Documents() => SelectedId = 1;

    protected override Node Build() =>
        TabView(() => Open, d => d.Id,
            d => TabViewItem(d.Name, () => Text($"Editing {d.Name}"), onClose: () => Open.Remove(d)),
            () => SelectedId, id => SelectedId = id,
            move: (d, index) => Open.Move(Open.IndexOf(d), index),
            add: () =>
            {
                var d = new Document(_nextId++, "Untitled");
                Open.Add(d);
                SelectedId = d.Id;
            });
}
// endsnippet: keyed-tabs

// snippet: keyed-tabs-tear-out
public sealed partial class DetachableDocuments : Component
{
    public StateList<Document> Open { get; } = [new(1, "Notes"), new(2, "Plans"), new(3, "Budget")];

    [State] public partial int SelectedId { get; set; }

    public DetachableDocuments() => SelectedId = 1;

    protected override Node Build() =>
        TabView(() => Open, d => d.Id,
                d => TabViewItem(d.Name, () => Text($"Editing {d.Name}").Padding(12)),
                () => SelectedId, id => SelectedId = id,
                move: (d, index) => Open.Move(Open.IndexOf(d), index))
            .TearOutToWindow(d => Open.Remove(d), defaultWindowSize: new Size(420, 280));
}
// endsnippet: keyed-tabs-tear-out

// snippet: keyed-tabs-between-strips
public sealed class TwoStrips : Component
{
    public StateList<Document> Left { get; } = [new(1, "Notes"), new(2, "Plans")];
    public StateList<Document> Right { get; } = [new(3, "Budget")];

    protected override Node Build() =>
        Row(new Strip(Left).Grow(), new Strip(Right).Grow());
}

public sealed partial class Strip : Component
{
    private readonly StateList<Document> _open;

    [State] public partial int SelectedId { get; set; }

    public Strip(StateList<Document> open)
    {
        _open = open;
        SelectedId = open[0].Id;
    }

    protected override Node Build() =>
        TabView(() => _open, d => d.Id,
                d => TabViewItem(d.Name, () => Text($"Editing {d.Name}")),
                () => SelectedId, id => SelectedId = id,
                move: (d, index) => _open.Move(_open.IndexOf(d), index))
            .TearOutToWindow(d => _open.Remove(d))
            .OnTabStripDrop(e =>
            {
                _open.Insert(e.Index, e.Item);
                SelectedId = e.Item.Id;
            });
}
// endsnippet: keyed-tabs-between-strips
