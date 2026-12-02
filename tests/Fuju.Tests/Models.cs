using static Fuju.UI;

namespace Fuju.Tests;

// Components and models shared by the tests, ported from the reactive-core prototype's demo.

/// <summary>A plain model: not a component, just an object with state properties.</summary>
internal sealed class Person : Observable
{
    public string First { get => Get(ref field); set => Set(ref field, value); } = "";

    public string Last { get => Get(ref field); set => Set(ref field, value); } = "";

    public bool Formal { get => Get(ref field); set => Set(ref field, value); }

    public int Age { get => Get(ref field); set => Set(ref field, value); }

    // A derived property is an ordinary getter.
    public string Full => First + " " + Last;
}

internal sealed class Todo(int id, string title) : Observable
{
    public int Id => id;

    public string Title => title;

    public bool Done { get => Get(ref field); set => Set(ref field, value); }
}

internal sealed class NamedCounter(string name) : Component
{
    public int Count { get => Get(ref field); set => Set(ref field, value); }

    public string Name => name;

    protected override Node Build() =>
        Row(
            Text(() => name + ": " + Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            Button("+", () => Count++));
}

internal sealed class CounterPanel : Component
{
    public int Total { get => Get(ref field); set => Set(ref field, value); }

    protected override Node Build() =>
        Column(
            Text(() => "Total " + Total.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new NamedCounter("A"),
            new NamedCounter("B"));
}

internal sealed class TodoList : Component
{
    public static readonly Color DoneColor = Color.Rgb(0x99, 0x99, 0x99);
    public static readonly Color OpenColor = Color.Black;

    private int _nextId = 1;

    public string Draft { get => Get(ref field); set => Set(ref field, value); } = "";

    public bool HideDone { get => Get(ref field); set => Set(ref field, value); }

    public StateList<Todo> Todos { get; } = [];

    public bool CanAdd => Draft.Length > 0;

    private IEnumerable<Todo> VisibleTodos => Todos.Where(t => !HideDone || !t.Done);

    public void Add()
    {
        Todos.Add(new Todo(_nextId++, Draft));
        Draft = "";
    }

    protected override Node Build() =>
        Column(
            Row(
                Text(() => Draft),
                Button("Add", Add).Enabled(() => CanAdd)),
            For(() => VisibleTodos, t => t.Id, t =>
                Row(
                    Text(t.Title).Color(() => t.Done ? DoneColor : OpenColor),
                    Button("Done", () => t.Done = true))),
            Show(() => Todos.Count == 0, () => Text("Nothing to do")));
}

/// <summary>The application the first milestone converges on.</summary>
internal sealed class Counter : Component
{
    public static readonly Color PlentyColor = Color.Hex(0xD08030);

    public int Count { get => Get(ref field); set => Set(ref field, value); }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times").FontSize(24),
            Row(
                Button("-", () => Count--),
                Button("+", () => Count++)
            ).Gap(8),
            Show(() => Count >= 10, () => Text("That is plenty").Color(PlentyColor))
        ).Padding(16).Gap(12);
}

internal sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", () => new Counter());
}
