# The mental model

This page explains how a Fuju interface updates, and the mistakes that follow from expecting it to work like
another framework. It is short, and everything else in the guide builds on it. It assumes you have seen the
counter of [Getting started](getting-started.md).

## Three rules

1. **Nodes are created once.** A *node* is an object in the window's tree: a label, a button, a row. A node is
   created when the code that makes it runs, stays as long as it is on screen, and changes only by having its
   properties set. Nothing ever re-creates a node to show a new value.
2. **`Build()` runs once.** A component's `Build()` runs when the component is added to a window (*mounted*), and
   not again when its state changes. It is a constructor for a piece of the tree, not a render function.
3. **Lambdas re-run.** A lambda you pass to a node (`Text(() => $"Clicked {Count} times")`,
   `.Visible(() => IsOpen)`, the condition of a `Show`, the source of a `For`) is a *tracked computation*. Fuju
   runs it once, records every piece of state it read, and runs it again, just that lambda, whenever one of those
   changes. The new value is written into the node, which repaints or lays itself out again.

*State* is a property that records its reads and reports its writes: one marked `[State]`, or written with
`Get(ref field)` and `Set(ref field, value)`, on a class derived from `Observable` (a component is one, and so can
any model class of yours be). [State and structure](state.md) covers the kinds of state.

Here is all three at once. `Build()` counts how often it runs:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/MentalModel/Examples.cs#build-once -->
```csharp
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
```
<!-- endsnippet -->

After two clicks the label says "Clicked 2 times", `Builds` is still 1, and the label is the same `TextNode`
object as before the clicks, with new content (`MentalModelTests.BuildRunsOnceAndOnlyTheLambdaRunsAgain`).

Writes do not run anything immediately. A write marks the computations that read the property, and the window
runs each of them once at the start of its next frame, parents before children. Ten writes in one click handler
cost one update.

## Why there is no virtual tree

React, SwiftUI, Compose and Flutter re-run a function that describes the whole interface (or a part of it) and
compare its result with the previous one to find what changed. Fuju does not: it knows exactly which node reads
which state, because the lambda that sets each property recorded its own reads. A change of `Count` re-runs one
string interpolation and sets one label's text. Nothing is compared and no description is allocated, so an idle
window does nothing at all and a frame that changes one value costs about as much as that value.

What this means for how you write code:

- **Anything that must change goes in a lambda.** A value computed directly in `Build()` is computed once.
- **Structure that depends on state uses `Show`, `For`, `Dynamic` or `List`.** An `if` or a `foreach` in `Build()`
  decides once. These four create and destroy subtrees when their condition or source changes.
- **Nodes keep their identity.** A text field that is not destroyed keeps its focus, selection, caret, scroll
  position and undo history while the state around it changes. A subtree that *is* destroyed and created again
  loses them, so choose what you rebuild.
- **The analyzers know these rules.** Most code written as if `Build()` re-ran compiles, but the analyzers report
  it as a warning (an error in projects made from the template, which treat warnings as errors). The
  [troubleshooting page](troubleshooting.md) lists them.

## Mistakes, by where you come from

### From React (and other re-rendering frameworks): a value computed in `Build()`

In React a component function runs again on every change, so computing a string from state in its body is right.
In Fuju the body runs once:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#snapshot-wrong -->
```csharp
public sealed partial class SnapshotCounter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text($"Clicked {Count} times"),          // FUJU0103: read once, never updated
            Button("+", () => Count++));
}
```
<!-- endsnippet -->

The label says "Clicked 0 times" forever. The analyzer reports it (FUJU0103). Pass a function instead:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#snapshot-right -->
```csharp
public sealed partial class TrackedCounter : Component
{
    [State] public partial int Count { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => $"Clicked {Count} times"),    // a function: re-runs when Count changes
            Button("+", () => Count++));
}
```
<!-- endsnippet -->

### From React: a local variable as state

`useState` keeps a value between renders; a local variable in `Build()` is just a local. The lambdas capture it,
but nothing tracks it, so changing it updates nothing:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/MentalModel/Examples.cs#local-wrong -->
```csharp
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
```
<!-- endsnippet -->

The button does increment `count`; the label never hears of it and keeps "Clicked 0 times"
(`MentalModelTests.ALocalVariableIsNotState`). No analyzer reports this. State is a property of an `Observable`:
`[State] public partial int Count { get; set; }`.

### From React, SwiftUI or Compose: deciding in `Build()`

An `if` in a render function is re-evaluated on every render; in `Build()` it is evaluated once:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#decide-wrong -->
```csharp
public sealed partial class WrongGreeting : Component
{
    [State] public partial bool SignedIn { get; set; }

    protected override Node Build()
    {
        if (SignedIn)                                 // FUJU0104: decided once, when the component mounts
            return Text("Welcome back");
        return Button("Sign in", () => SignedIn = true);
    }
}
```
<!-- endsnippet -->

Clicking "Sign in" sets `SignedIn`, and the button stays. The analyzer reports it (FUJU0104). `Show` takes the
condition as a lambda and swaps its two branches when it flips:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#decide-right -->
```csharp
public sealed partial class Greeting : Component
{
    [State] public partial bool SignedIn { get; set; }

    protected override Node Build() =>
        Show(() => SignedIn,
            () => Text("Welcome back"),
            () => Button("Sign in", () => SignedIn = true));
}
```
<!-- endsnippet -->

The same holds for loops. A `foreach` over state in `Build()` builds the rows that exist at mount and never
adds another (FUJU0104):

<!-- snippet: tests/Fuju.Docs.Tests/Guide/MentalModel/Examples.cs#foreach-wrong -->
```csharp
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
```
<!-- endsnippet -->

`For` maps a tracked sequence to nodes by key, creating, removing and moving only the rows that changed. Here
the source is a `StateList<T>`, a list that reports its own changes:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/MentalModel/Examples.cs#foreach-right -->
```csharp
public sealed class TodoList(StateList<TodoItem> items) : Component
{
    protected override Node Build() =>
        Column(
            For(() => items, item => item, item => new TodoRow(item))
        ).Gap(4);
}
```
<!-- endsnippet -->

For a long list, `List` takes the same arguments and creates only the rows in view ([Layout](layout.md#the-lazy-list)).

### From Compose or SwiftUI: putting everything in one rebuilding block

`Dynamic` runs a block of ordinary code (with `if`, `switch`, anything) that returns a subtree, and runs it again,
replacing the subtree, whenever state it read changes. It is the closest thing Fuju has to a recomposing
function, and it is tempting to wrap a whole screen in it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/MentalModel/Examples.cs#everything-dynamic-wrong -->
```csharp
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
```
<!-- endsnippet -->

It works, but every change of `Count` destroys the text field and makes a new one. The text survives, because it
is state, but a user who was typing loses the focus (`MentalModelTests.ADynamicAroundEverythingRecreatesTheTextFieldAndLosesFocus`).
Compose would have kept the field because it compares; Fuju does not compare. Use bindings for values and keep
`Dynamic` for coarse choices such as which page is shown:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/MentalModel/Examples.cs#everything-dynamic-right -->
```csharp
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
```
<!-- endsnippet -->

Inside a `Dynamic` block the analyzer does not report snapshots like `Text($"{Count} unread")`, because the block
itself re-runs; it does report a block that is only a two-way choice, which `Show` does better (FUJU0106).
[State and structure](state.md#dynamic) gives the rules.

### From WPF or Avalonia: view models, `INotifyPropertyChanged` and bindings by name

There is no `DataContext`, no binding path and no `INotifyPropertyChanged`. A model class derives from
`Observable` and declares its properties as state; a component takes the model as a constructor parameter and
reads it in lambdas, which then follow it like any other state:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/MentalModel/Examples.cs#model -->
```csharp
public sealed partial class TodoItem : Observable
{
    [State] public partial string Title { get; set; } = "";
    [State] public partial bool IsDone { get; set; }
}

public sealed class TodoRow(TodoItem item) : Component
{
    protected override Node Build() =>
        Row(
            Checkbox(() => item.IsDone, done => item.IsDone = done),
            Text(() => item.Title)
        ).Gap(8);
}
```
<!-- endsnippet -->

A two-way binding is a pair of lambdas, one that reads and one that writes (`Checkbox(() => item.IsDone, done =>
item.IsDone = done)`). Setting `item.Title` from anywhere on the UI thread updates the row
(`MentalModelTests.AModelObjectIsObservedThroughTheLambdasThatReadIt`).

Other habits that do not carry over:

- **Styles and templates.** There are no style selectors, resource dictionaries or control templates. A style is
  modifiers, or a shared `Style` object applied with `.Style(...)`; a control with a different structure is built
  from basic nodes and behaviour modifiers ([Styling and themes](styling.md#building-your-own-control)).
- **Dependency properties.** Properties of a node are plain C# properties. A property you would make a dependency
  property becomes either a constructor parameter of your component (fixed for its lifetime) or a state property.
- **Naming.** A component's state may be called `Width` or `Expanded`; `.Width(...)` on the component still calls
  the modifier. Only a delegate-typed member named like a modifier hides it (FUJU0100), and the node's own members
  (`IsEnabled`, `Bounds`, `Parent`) cannot be redeclared.
- **The dispatcher.** You never marshal to the UI thread: `await` in a handler resumes on it, and
  `Background.Run` comes back to it ([Asynchronous work](async.md)). State belongs to the UI thread; touching it
  from another thread throws in development builds.

### From any of them: writing state in `Build()`

`Build()` also runs again under Hot Reload, so a write there resets the state each time you edit (FUJU0105).
Give state its starting value in the property initializer or the constructor, and change it in handlers.

## Where to go next

- [State and structure](state.md): every kind of state, `Show`, `For`, `Dynamic`, components and their lifetime.
- [Layout](layout.md) and [Styling and themes](styling.md): how the nodes are arranged and how they look.
- [Controls](controls/README.md): what is built in.
