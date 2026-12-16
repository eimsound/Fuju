# State and structure

This page covers where an application keeps its state, how values computed from state follow it, and the
nodes that create and destroy parts of the tree when state changes: `Show`, `For` and `Dynamic`. It ends with
components, their lifetime and the rule about threads. It assumes you have read [the mental model](mental-model.md):
nodes are created once, `Build()` runs once, and a lambda passed to a node runs again when state it read changes.

## State properties

State is a property of an object whose class derives from `Observable`. `Component` derives from it, so a
component's own properties can be state; so can those of any class of yours that derives from `Observable`
directly (a model object, a list item). There are two ways to declare one, and they compile to the same code.

The usual way is the `[State]` attribute on a partial property, in a partial class:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/StateProperties.cs#state-attribute -->
```csharp
public sealed partial class Profile : Observable
{
    [State] public partial string Name { get; set; } = "";
    [State] public partial int Age { get; set; }
}
```
<!-- endsnippet -->

The source generator writes the accessors. They are what you would write by hand with the C# `field` keyword:
`Get(ref field)` records that whatever computation is running read the property, and `Set(ref field, value)`
stores the value and, if it differs from the old one, schedules every computation that read it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/StateProperties.cs#state-handwritten -->
```csharp
public sealed class Draft : Observable
{
    public string Text { get => Get(ref field); set => Set(ref field, value); } = "";
}
```
<!-- endsnippet -->

Some things to know about both forms:

- `Set` compares with `EqualityComparer<T>.Default`. Writing the value a property already has does nothing.
- A write runs nothing at once. The computations that read the property are marked, and they run at the start
  of the next frame, parents before children, each once, or before the window's next event if one comes first: a
  key typed after a button cleared a field edits the cleared text. A computation that writes state it also reads, and so
  keeps marking itself, is stopped after 100 runs in one frame with an `InvalidOperationException`.
- Mutating an object in place (adding to a `List<T>` held in a state property, say) is not a write: the
  property still holds the same object. Use a [`StateList<T>`](#statelistt) or assign a new value.
- Observable objects do not implement `INotifyPropertyChanged`.
- A component is a node, but its state may take the name of a modifier: `[State] public partial double Width`
  leaves `new Panel().Width(240)` calling the modifier, because C# looks only at members that can be invoked
  when it resolves a call. Only a member of a delegate type (`public Action? Sort`) hides the modifier of the same
  name, and the analyzer reports that (FUJU0100). The node's own members are the other limit: a component cannot
  declare `IsEnabled`, `IsVisible`, `IsFocused`, `Bounds`, `Parent` or `Children` of its own (C# reports
  CS0108); use the inherited member (`.Enabled(() => …)` on the content, or `IsEnabled` itself).
- Give a state property its starting value with an initializer: `[State] public partial string Status { get; set; }
  = "Not saved";`. The initializer may read a primary constructor's parameter, and it schedules nothing.
- The analyzers check both forms: FUJU0001 to FUJU0006 the `[State]` form, FUJU0101 and FUJU0102 the hand-written
  one (see [the diagnostics](../diagnostics.md)).

## Derived values

A value computed from state is an ordinary getter. A binding that reads it reads the state properties inside it,
so it follows them:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/StateProperties.cs#derived -->
```csharp
public sealed partial class Basket : Component
{
    [State] public partial int Apples { get; set; }
    [State] public partial int Pears { get; set; }

    // A derived value: an ordinary getter. Whoever reads Total depends on Apples and Pears.
    public int Total => Apples + Pears;

    protected override Node Build() =>
        Column(
            Text(() => $"{Total} pieces of fruit").TestId("total"),
            Button("Add an apple", () => Apples++),
            Button("Add a pear", () => Pears++)
        );
}
```
<!-- endsnippet -->

A derived getter is not cached: each read computes it again. That is right for cheap expressions like this one.
For an expensive computation read in several places, store its result in a state property and update it where
its inputs change (or from an [`Effect`](#effect)).

## `Signal<T>`

`Signal<T>` is one tracked value as an object of its own. Use it when a single piece of state has to be passed
around, to a component that should not know the object the state belongs to:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Signals.cs#signal -->
```csharp
// One piece of state shared by two components that know nothing else of each other.
public sealed class Player : Component
{
    private readonly Signal<bool> _muted = new(false);

    protected override Node Build() =>
        Column(
            new MuteButton(_muted),
            Text("Muted").Visible(_muted).TestId("muted")
        );
}

public sealed class MuteButton(Signal<bool> muted) : Component
{
    protected override Node Build() =>
        Button("Mute", () => muted.Value = !muted.Value);
}
```
<!-- endsnippet -->

`Value` reads (tracked) and writes it; `Peek()` reads it without recording a dependency. Every modifier whose value
can change accepts a signal as well as a fixed value and a lambda (`.Visible(_muted)` above). `Text` has no signal
form; write `Text(() => $"{signal.Value}")`. Most state does not need a signal: a property of an observable object
is the normal place for it.

## `StateList<T>`

`StateList<T>` is a list that reports its changes. It has the usual members (`Add`, `AddRange`, `Insert`, `InsertRange`,
`Remove`, `RemoveAt`, `RemoveRange`, `Clear`, `ReplaceAll`, `Move`, `Sort`, the indexer, `Count`, `IndexOf`,
`Contains`) and can be enumerated.

The list is observed as a whole: every read (the count, the indexer, an enumeration) is one dependency, and every
change re-runs every computation that read any part of it. State that belongs to one item belongs in the item,
as a property of an observable object:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Lists.cs#item -->
```csharp
public sealed partial class TodoItem(int id, string title) : Observable
{
    public int Id { get; } = id;
    public string Title { get; } = title;
    [State] public partial bool Done { get; set; }
}
```
<!-- endsnippet -->

The next section shows such a list displayed with `For`.

## Effect

An effect is code that runs now and again whenever state it read changes. It is for work outside the tree:
saving a setting, writing to a log, talking to a service. Values shown in the interface are bindings, not
effects.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Effects.cs#effect -->
```csharp
public sealed class Preferences
{
    public string LastSearch { get; set; } = "";
}

public sealed partial class SearchBox(Preferences preferences) : Component
{
    [State] public partial string Query { get; set; } = "";

    protected override Node Build()
    {
        // Runs now and again whenever Query changes; stops when the component unmounts.
        Effect.Start(() => preferences.LastSearch = Query);

        return TextField(() => Query, v => Query = v).TestId("query");
    }
}
```
<!-- endsnippet -->

An effect started while a component builds belongs to that component and stops when it unmounts. `Effect.Start`
returns the effect; `Dispose()` stops it earlier.

## Show

`Show(when, then, otherwise)` creates a subtree while a condition holds and destroys it when the condition stops
holding. Only the condition is tracked. Each branch is built in a scope of its own; when the condition flips,
that scope is disposed with everything in it (bindings, effects, components and their state, pending
asynchronous work), and the other branch, if there is one, is built:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/ShowAndVisible.cs#show -->
```csharp
public sealed partial class Details : Component
{
    [State] public partial bool IsExpanded { get; set; }

    protected override Node Build() =>
        Column(
            Button("Details", () => IsExpanded = !IsExpanded),
            Show(() => IsExpanded,
                then: () => new Notes(),
                otherwise: () => Text("Collapsed"))
        );
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/ShowAndVisible.cs#notes -->
```csharp
public sealed partial class Notes : Component
{
    [State] public partial string Text { get; set; } = "";

    protected override Node Build() =>
        TextField(() => Text, v => Text = v).TestId("notes");
}
```
<!-- endsnippet -->

Text typed into the notes is gone after the branch is hidden and shown again: the second `Notes` is a new
component. To hide a node and keep it, with its state, use the `.Visible(...)` modifier instead:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/ShowAndVisible.cs#visible -->
```csharp
new Notes().Visible(() => IsExpanded)
```
<!-- endsnippet -->

A hidden node takes no space, is not painted and is not hit by the pointer, but it exists: its bindings keep
running. Choose `Show` for content that is expensive or rarely shown, and `.Visible` for content that is toggled
often and should keep what the user did in it. A branch whose root has an exit animation stays on screen while it
plays (see [Animation](animation.md)).

## For

`For(source, key, template)` shows one node per item of a sequence. The source is a lambda, tracked like any
other; the key identifies an item across changes; the template creates the node of an item.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Lists.cs#for -->
```csharp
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
```
<!-- endsnippet -->

When the source changes, `For` matches the new items to the old ones by key:

- An item whose key was there before, with an equal value (the same instance of a class, or a record with equal
  members), keeps its node, with its state.
- An item whose key was there before but whose value is not equal (a record replaced with `with { Done = true }`)
  is built again from the new value in the same place, without an exit or an entrance: the old node's template
  captured the old value. State inside that item starts afresh, focus included. To keep an item's node while its
  data changes, put the changing data in observable properties of the item (`Done` above), which the item's own
  bindings follow, and keep the same instance in the source.
- A new key gets a node from the template, built in a scope of its own.
- A key that is gone has its node removed and its scope disposed. If it comes back later, it gets a new node.
- Surviving nodes that keep their relative order stay where they are; the others are moved. The moves are the
  fewest possible (the survivors that stay are a longest increasing subsequence of their old positions).
- Keys must be unique; a key that appears twice throws `InvalidOperationException`.

The source may be a LINQ query. It is enumerated inside the tracked computation, so what its filters read is
tracked too: above, the source depends on the list, on `HideDone` and on every item's `Done`, and checking an item
while "Hide done" is on removes it. Any such change evaluates the whole query again and matches the keys again;
nodes of surviving keys are not recreated. When the source returns a `StateList<T>` directly (not wrapped in a LINQ
query), `For` and `List` apply its recorded inserts, removals, moves and replacements directly without calling the key
selector on surviving items, falling back to key matching on `Clear`, `ReplaceAll`, `Sort` or large multi-edit batches.

`For` creates a node for every item, visible or not. For long lists use the lazy `List`, which takes the same
parameters and creates nodes only for the items in view: see [Layout](layout.md#the-lazy-list).

## Dynamic

`Dynamic(() => ...)` runs a block of ordinary code (`if`/`else`, `switch`) that returns the subtree to show, and runs
it again whenever state the block read changes. Use it to choose between several different subtrees by one coarse
piece of state, such as the current page:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Pages.cs#dynamic -->
```csharp
public sealed partial class Shell : Component
{
    [State] public partial Page Page { get; set; }

    protected override Node Build() =>
        Column(
            Row(
                Button("Home", () => Page = Page.Home),
                Button("Settings", () => Page = Page.Settings),
                Button("About", () => Page = Page.About)
            ),
            Dynamic(() => Page switch
            {
                Page.Home => new HomePage(),
                Page.Settings => new SettingsPage(),
                _ => Text("Fuju, version 1"),
            })
        );
}
```
<!-- endsnippet -->

What it costs: each run destroys the subtree the previous run returned and creates the new one, even when the block
takes the same branch as before. Everything the block itself reads counts, in conditions and in arguments alike:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Pages.cs#dynamic-cost -->
```csharp
Dynamic(() => Unread switch
{
    0 => Text("No new messages"),
    1 => Text("One new message"),
    _ => new MessageList(Unread), // built again on every change of Unread, from 5 to 6 as well
});
```
<!-- endsnippet -->

Each change of `Unread` above builds a new `MessageList`, and focus, scroll position, text being edited,
component state and running animations inside the subtree are lost each time. `Show` tracks only its condition and
rebuilds only when it flips, so prefer `Show` for a simple condition (the analyzer suggests the `Show` to write for
a two-way `Dynamic`, FUJU0106) and `For` for lists. Reads made later by the nodes the block created (their
bindings, a component's `Build`) belong to those nodes, not to the block. A block that reads no state runs once.
Returning `null` shows nothing.

To switch between subtrees without rebuilding them, create them outside the block, in `Build`, and return them from
its branches:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Pages.cs#dynamic-kept -->
```csharp
public sealed partial class Workbench : Component
{
    [State] public partial int Tab { get; set; }

    protected override Node Build()
    {
        // Created once, outside the block, so every run returns the same instances.
        var editor = new Editor();
        var preview = new Preview(editor);

        return Column(
            Row(
                Button("Edit", () => Tab = 0),
                Button("Preview", () => Tab = 1),
                Button("Help", () => Tab = 2)
            ),
            Dynamic(() => Tab switch
            {
                0 => editor,
                1 => preview,
                _ => Text("Press Edit to write."),
            })
        );
    }
}
```
<!-- endsnippet -->

If a run returns the very instance the previous run returned, it is kept and nothing is rebuilt. A node created
outside the block belongs to the component's scope, not to a run, so it survives being switched away from and can
be returned again. While it is not shown its bindings keep running. A component returned this way keeps its
instance and its state (the text in `editor` above survives a visit to the preview), but builds its subtree again
each time it is shown, as every component does when it is mounted again.

The rule for a node returned by more than one run: create it outside the block. A node created inside the block
belongs to the run that created it and is disposed with that run, even if you keep a reference to it:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Pages.cs#dynamic-cached-inside -->
```csharp
Editor? editor = null;
return Dynamic(() => Tab switch
{
    0 => editor ??= new Editor(), // wrong: created by one run, returned by later ones
    1 => Text("Preview"),
    _ => Text("Help"),
});
```
<!-- endsnippet -->

Its bindings were disposed with the run that created it, so switching to another tab and back would show an
editor that no longer follows its state. `Dynamic` refuses it instead: the run that returns it again throws
`InvalidOperationException` from the frame, saying to create the node outside the block, and the previous content
stays.

If the block throws on a later run, the previous subtree stays and the exception propagates from the frame; if it
throws on its first run, the exception propagates from `Dynamic(...)`. A returned node already elsewhere in the
tree throws `InvalidOperationException`.

## Components

A component is a class derived from `Component`: state in its properties, its subtree in `Build()`, its inputs
as constructor parameters.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Components.cs#component -->
```csharp
public sealed partial class Greeting(string name) : Component
{
    [State] public partial int Waves { get; set; }

    protected override Node Build() =>
        Row(
            Text($"Hello, {name}"),
            Button("Wave", () => Waves++),
            Text(() => $"{Waves} waves").TestId("waves")
        ).Gap(8);
}
```
<!-- endsnippet -->

- **Inputs.** A constructor parameter is a fixed value for the life of the instance (`name` above). To give a
  component something that changes, pass the observable object that holds it, a `Signal<T>` or a `Func<T>`.
- **`Build()` runs once per mount**, when the component enters a window's tree, not when it is constructed. Reads
  in `Build` itself are not tracked: a decision taken there from state is taken once (the analyzer warns,
  FUJU0104), and a state write there is reported too (FUJU0105). Clicking "Wave" changes the text of one node;
  `Build` does not run again.
- **Unmounting** (its `Show` branch goes, its `For` item is removed, a `Dynamic` run replaces it, its window
  closes) disposes the component's scope and everything created in it while it built: bindings, `Show`, `For` and
  `Dynamic` nodes, effects, resources, inboxes. Their subscriptions are removed, the scope's cancellation token is
  cancelled, and ordinary asynchronous methods can still finish. Pass the token to work that should stop
  with this mount (see [Cancellation](async.md#cancellation)).
- **Mounted again**, the same instance keeps its properties, and so its state, and builds a new subtree. Most
  components are not mounted again, though: one created in a `Show` branch, a `For` template or a `Dynamic` run is
  a new instance each time, and its state starts over. Keeping an instance across unmounts means creating it
  outside the branch, as `Workbench` does above.
- A component sizes itself to its content.

`Rebuild()` discards a mounted component's subtree and builds it again, keeping the instance; Hot Reload uses it
(see [Hot Reload](hot-reload.md)).

### Stateless fragments

A piece of interface with no state of its own is not a component. It is a plain function that returns a node:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Components.cs#fragment -->
```csharp
public static class Fragments
{
    // A piece of interface with no state of its own: a plain function that returns a node.
    public static Node Labeled(string label, Node input) =>
        Column(Text(label).FontSize(12), input).Gap(4);
}

public sealed partial class SignUp : Component
{
    [State] public partial string Email { get; set; } = "";

    protected override Node Build() =>
        Fragments.Labeled("Email", TextField(() => Email, v => Email = v));
}
```
<!-- endsnippet -->

The function runs once, inside the `Build` that calls it, and what it creates belongs to that component.

## Values handed down a subtree

Some values are needed far below where they live: the signed-in account, a document's settings, a density. Passing
them through every constructor in between is noise. A `ContextKey<T>` hands a value down instead: a node provides
it with `.Provide(key, value)`, and code anywhere below reads it with `key.Get()`.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Context.cs#context-key -->
```csharp
public sealed partial class Account : Observable
{
    [State] public partial string Name { get; set; } = "";
}

public static class Session
{
    // The key: what is handed down, and the value where nothing provides it.
    public static readonly ContextKey<Account?> Account = new(null);
}

public sealed partial class MailShell : Component
{
    [State] public partial Account? SignedIn { get; set; }

    protected override Node Build() =>
        Column(new Header(), new MailList())
            .Provide(Session.Account, () => SignedIn);
}

public sealed class Header : Component
{
    // No parameter to thread through: the header reads what its ancestors provide.
    protected override Node Build() =>
        Text(() => Session.Account.Get()?.Name ?? "Signed out").TestId("who");
}
```
<!-- endsnippet -->

- **The key** is an ordinary object, usually a `static readonly` field, created with the value read where nothing
  provides one. Its identity is what is looked up; there is no registry, and the type of the value is the key's.
- **Providing.** `.Provide(key, value)` gives a fixed value, `.Provide(key, () => …)` one that follows state (as
  above, where signing in changes what every reader sees), and `.Provide(key, signal)` a signal's. A nearer
  provider of the same key wins. Provide on the node when you create it; providing a new key on a node that is
  already shown throws, because the nodes below have already looked for it.
- **Reading.** `key.Get()` reads from where your code runs: the component being built, or whose binding, `Show`
  branch, `For` item, effect or asynchronous handler is running. A read inside a binding follows the provided value
  (the header's text changes when `SignedIn` does); a read in `Build` itself takes it once, like any read there.
  It sees what is provided on that component and above it, not what the same `Build` provides on the nodes it is
  creating: those values are for the components below, and the `Build` that provides them has them in hand.
- **Popups and windows.** The content of a popup, flyout, menu or second window reads what is provided where it
  was declared. Items of a lazy `List`, created as they scroll into view, read what is provided above the list.
- **With a node.** `key.Get(node)` reads from a node of your choice that is already in a window's tree. Called on
  a node that is not yet in one (a node just created in `Build`), it throws rather than return the default; use
  `key.Get()` there. `key.Get()` outside any scope throws too, saying to pass a node.
- **Cost.** A node that provides nothing carries nothing. A read walks up the tree once per run of the code that
  reads it, without allocating.

## Threads

State belongs to the UI thread: the thread the application's event loop runs on. Code in event handlers, bindings, effects and
`Build` runs on it, and code after an `await` in them resumes on it. Work that is slow goes to the thread pool with
`Background.Run`, which receives its inputs and returns its output, and the state is written after the `await`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/State/Components.cs#threading -->
```csharp
public sealed partial class Report : Component
{
    [State] public partial string Summary { get; set; } = "";

    protected override Node Build() =>
        Button("Summarise", async () =>
        {
            // The lambda runs on a thread-pool thread: it receives its input and returns its output, and touches no state.
            string summary = await Background.Run(() => Summarise(42));
            Summary = summary; // after the await, back on the UI thread
        });

    private static string Summarise(int rows) => $"{rows} rows";
}
```
<!-- endsnippet -->

Data produced on other threads comes in through an `Inbox<T>` (see [Asynchronous work](async.md#data-from-other-threads)).

In development builds (the Debug configuration, which `dotnet run`, `dotnet watch` and `dotnet test` use by
default) reading or writing state on another thread while an application runs throws an
`InvalidOperationException` whose message says what to do instead. Every other configuration, and so every
published application, contains no check: the trimmer removes it, so reading and writing state costs the same as
without it, and a mistake there is not detected. The check is active while the application runs (`App.Run`, or the session
that `App.Start` begins on iOS, Android and the web), on the thread that started it, and while a window opened without an application is open (a test's `UITest.Mount`), on the thread that opened it.
Before the application starts and after it ends, with no such window open, state may be used from any thread without
an error. Tests under `UITest.Mount` and `UITest.Run` are both checked (see [Testing](testing.md)).

Next: [Layout](layout.md), [Asynchronous work](async.md).
