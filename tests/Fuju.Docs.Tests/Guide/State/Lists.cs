using Fuju;
using static Fuju.UI;

namespace State;

// snippet: item
public sealed partial class TodoItem(int id, string title) : Observable
{
    public int Id { get; } = id;
    public string Title { get; } = title;
    [State] public partial bool Done { get; set; }
}
// endsnippet: item

// snippet: for
public sealed partial class TodoList : Component
{
    public StateList<TodoItem> Items { get; } = new();
    [State] public partial bool HideDone { get; set; }

    protected override Node Build() =>
        Column(
            CheckBox("Hide done", () => HideDone, v => HideDone = v),
            For(() => Items.Where(item => !HideDone || !item.Done),
                key: item => item.Id,
                template: item => CheckBox(item.Title, () => item.Done, v => item.Done = v))
        );
}
// endsnippet: for
