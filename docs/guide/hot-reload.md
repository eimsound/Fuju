# Hot Reload

Hot Reload applies an edit of your source to the running application without restarting it, and keeps the state
your components hold. This page says what survives an edit and what does not. It assumes you know what a component
and its `Build()` are ([The mental model](mental-model.md), [State and structure](state.md)).

## Running with Hot Reload

Start the application with `dotnet watch` instead of `dotnet run`, in the application's project directory:

```sh
dotnet watch
```

Save a file and the edit is applied in the next frame. An edit that .NET cannot apply to a running program (a
"rude edit": changing a class's base type or a method's signature, for instance) makes `dotnet watch` offer to
restart, and the restart loses all state. An IDE's Hot Reload uses the same .NET mechanism, so it should behave the
same, but only `dotnet watch` has been tested with Fuju.

## What survives an edit

When .NET applies an edit, Fuju finds every mounted component whose class was edited, and runs its `Build()` again
on the same instance. The old subtree is discarded and the new one takes its place.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/HotReload/Survives.cs#survives -->
```csharp
public sealed partial class Tally(string name) : Component
{
    [State] public partial int Count { get; set; }          // state: kept by an edit of Build()

    protected override Node Build() =>                      // runs again after every edit
        Row(
            Text(() => $"{name}: {Count}"),
            Button("+", () => Count++)).Gap(8);
}
```
<!-- endsnippet -->

Change the text, the layout or the lambda in `Build()`, save, and the window shows the new `Build()` with the count
the user had reached: the instance and every field of it are the same.

- **The component keeps its instance**, so its state properties, its other fields and its constructor parameters
  keep their values.
- **Every node inside it is new.** What lives in nodes rather than in your state starts again: the scroll offset of a
  `ScrollView`, the focus, the caret, a running animation, text typed into a field that is not bound to your state. Keep in
  state what should survive.
- **An edit outside any component** (a static helper that `Build()` calls, say) cannot be traced to one, so every
  mounted component is rebuilt.
- **A component inside an edited one is rebuilt by its parent**, not on its own.

## Child components

When a parent's `Build()` runs again, it creates new child components. Fuju moves the old children's state into the
new ones, by position:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/HotReload/Survives.cs#panel -->
```csharp
public sealed partial class Panel : Component
{
    protected override Node Build() =>
        Column(
            new Tally("Apples"),                            // after an edit of Panel: a new Tally,
            new Tally("Pears"));                            // with the old one's Count copied in
}
```
<!-- endsnippet -->

Before the rebuild, the components inside the parent are listed by class, in tree order. Each new component of a
listed class, as it mounts and before its own `Build()` runs, takes the field values of the next old one of the
same class.

- **Every instance field is copied**, the ones `[State]` generates and your own, from the class and its bases up to
  `Component`. The one exception is a primary constructor parameter (`name` above): it is an input, and the new
  component keeps the value the new `Build()` gave it. A constructor parameter that you copy into a field of your own
  is copied from the old instance, so a changed argument does not reach it.
- **Pairing is by position within a class.** Swap two `Tally`s in an edit and Apples gets Pears' count. Insert a new
  `Tally` before the others and every count moves down one; the last one starts from zero.
- **A child of a class that was not there before** starts with its constructor's state; an old child with no new
  counterpart is discarded.
- **Children inside `Show`, `For` and `Dynamic`** are paired the same way when those nodes create them while the
  parent rebuilds. A lazy `List` creates its items during layout, after the rebuild, so components inside list items
  start afresh.

`Component.Rebuild()` is public and re-runs `Build()` the same way, but it does not move child state: called outside
Hot Reload, the children start afresh. The tests in `tests/Fuju.Docs.Tests/Guide/HotReload` use it to show the first
half of this page; the migration of child state is tested by Fuju's own tests (`tests/Fuju.Tests/Hosting/HotReloadTests.cs`).

## What does not survive

- **Writes in `Build()`.** `Build()` runs again after every edit, so a state property it assigns is assigned again,
  and the value the user reached is lost. The analyzer reports this as
  [FUJU0105](../diagnostics.md#fuju0105); give state its first value in the constructor or a field initializer, which
  run once per instance ([Troubleshooting](troubleshooting.md#fuju0105-build-writes-tracked-state) shows both).
- **Constructors and field initializers of existing instances.** They ran when the instance was created and do not
  run again, so an edited initial value appears only in components created after the edit.
- **State added in an edit.** A field or `[State]` property added to a class while the application runs is stored by
  .NET outside the existing objects, starts at its type's default (its initializer does not run for existing
  instances), and Fuju does not promise to track it. If one does not update, restart.
- **Anything a rude edit restarts**, which is everything.

## In a published application

Hot Reload exists only in Debug builds. All of it sits behind a feature switch that the .NET SDK turns off, with
trimming, in every configuration other than Debug, so in a Release build the switch is the constant `false` and
Native AOT removes Hot Reload's code, its tracking of mounted components and the reflection it uses to copy state.
A published application carries none of it, and its components are not tracked. The same switch removes the
development check that state is used only on the UI thread ([Troubleshooting](troubleshooting.md#state-used-from-another-thread)).

Next: [Troubleshooting](troubleshooting.md).
