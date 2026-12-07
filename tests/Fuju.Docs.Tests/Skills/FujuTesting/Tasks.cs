using Fuju;
using static Fuju.UI;

namespace Skills.FujuTesting;

// snippet: component
/// <summary>A to-do list: a field and a button add a task; each task is a row with a check box and a delete button.</summary>
public sealed partial class Tasks : Component
{
    private int _nextId = 1;

    [State] public partial string Draft { get; set; } = "";
    public StateList<TaskItem> Items { get; } = [];

    protected override Node Build() =>
        Column(
            Row(
                TextField(() => Draft, v => Draft = v).Header("New task").Grow().TestId("new-task"),
                AccentButton("Add", Add).Enabled(() => Draft.Trim().Length > 0).TestId("add")
            ).Gap(8).AlignItems(Align.End),
            Text(() => $"{Remaining} left").TestId("remaining"),
            Column(
                For(() => Items, t => t.Id, task =>
                    Row(
                        CheckBox(task.Title, () => task.Done, v => task.Done = v).Grow(),
                        Button("Delete", () => Items.Remove(task))
                    ).Gap(8).TestId($"task:{task.Id}"))        // one identifier per item: area:key
            ).Gap(4)
        ).Padding(16).Gap(8);

    private int Remaining => Items.Count(t => !t.Done);

    private void Add()
    {
        Items.Add(new TaskItem(_nextId++, Draft.Trim()));
        Draft = "";
    }
}

public sealed partial class TaskItem(int id, string title) : Observable
{
    public int Id { get; } = id;
    public string Title { get; } = title;
    [State] public partial bool Done { get; set; }
}
// endsnippet: component
