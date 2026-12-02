using Fuju;
using static Fuju.UI;

namespace MentalModel;

// The examples of the mental-model page. The wrong forms are real code so that a test can show what they do; the
// analyzer warnings they raise are suppressed here only for that reason.

// snippet: build-once
public sealed partial class Clicks : Component
{
    public static int Builds;

    [State] public partial int Count { get; set; }

    protected override Node Build()
    {
        Builds++;                                       // runs once, when the component is mounted
        return Column(
            Text(() => $"Clicked {Count} times"),       // this lambda runs again on every change of Count
            Button("+", () => Count++));
    }
}
// endsnippet: build-once

// snippet: local-wrong
public sealed class LocalCounter : Component
{
    protected override Node Build()
    {
        int count = 0;                                   // a local: nothing tracks it
        return Column(
            Text(() => $"Clicked {count} times"),       // reads it once and never again
            Button("+", () => count++));
    }
}
// endsnippet: local-wrong

// snippet: everything-dynamic-wrong
public sealed partial class Composer : Component
{
    [State] public partial int Count { get; set; }
    [State] public partial string Draft { get; set; } = "";

    // Every change of Count destroys the text field and creates a new one: the text being typed keeps its value
    // (it is state), but focus, selection and undo history are lost.
    protected override Node Build() =>
        Dynamic(() => Column(
            Text($"{Count} unread"),
            TextField(() => Draft, v => Draft = v).TestId("draft"),
            Button("Receive", () => Count++)));
}
// endsnippet: everything-dynamic-wrong

// snippet: everything-dynamic-right
public sealed partial class BetterComposer : Component
{
    [State] public partial int Count { get; set; }
    [State] public partial string Draft { get; set; } = "";

    // Built once; only the label's text changes when Count does.
    protected override Node Build() =>
        Column(
            Text(() => $"{Count} unread"),
            TextField(() => Draft, v => Draft = v).TestId("draft"),
            Button("Receive", () => Count++));
}
// endsnippet: everything-dynamic-right

// snippet: model
public sealed partial class TodoItem : Observable
{
    [State] public partial string Title { get; set; } = "";
    [State] public partial bool IsDone { get; set; }
}

public sealed class TodoRow(TodoItem item) : Component
{
    protected override Node Build() =>
        Row(
            CheckBox(() => item.IsDone, done => item.IsDone = done),
            Text(() => item.Title)
        ).Gap(8);
}
// endsnippet: model

#pragma warning disable FUJU0104 // the mistake this page shows
// snippet: foreach-wrong
public sealed class WrongTodoList(StateList<TodoItem> items) : Component
{
    protected override Node Build()
    {
        var column = Column();
        foreach (TodoItem item in items)                // FUJU0104: the list is read once, at mount
            column.Add(new TodoRow(item));
        return column;
    }
}
// endsnippet: foreach-wrong
#pragma warning restore FUJU0104

// snippet: foreach-right
public sealed class TodoList(StateList<TodoItem> items) : Component
{
    protected override Node Build() =>
        Column(
            For(() => items, item => item, item => new TodoRow(item))
        ).Gap(4);
}
// endsnippet: foreach-right
