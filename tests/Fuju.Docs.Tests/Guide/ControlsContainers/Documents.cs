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
            d => TabViewItem(d.Name, () => Text($"Editing {d.Name}"), onClose: () => Close(d)),
            () => SelectedId, id => SelectedId = id,
            move: (d, index) => Open.Move(Open.IndexOf(d), index),
            add: () =>
            {
                var d = new Document(_nextId++, "Untitled");
                Open.Add(d);
                SelectedId = d.Id;
            });

    private void Close(Document d)
    {
        // The tab that takes a closed selected tab's place is selected here, not left to the tabs: see the known bug.
        int index = Open.IndexOf(d);
        Open.Remove(d);
        if (SelectedId == d.Id && Open.Count > 0)
            SelectedId = Open[Math.Min(index, Open.Count - 1)].Id;
    }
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
