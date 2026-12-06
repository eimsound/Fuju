# Troubleshooting

This page lists what can go wrong while you write a Fuju application and how to put it right: every diagnostic the
compiler reports from Fuju's analyzers, the errors the framework throws at run time, a checklist for a label that does
not update, and the few problems specific to a system. It assumes you know state, `Build()` and tracked lambdas
([The mental model](mental-model.md), [State and structure](state.md)).

## Diagnostics

Fuju's source generators and analyzers run inside the C# compiler, so their diagnostics appear in the build output
and in your editor with an id `FUJUnnnn`. The template sets `TreatWarningsAsErrors`, so a warning stops the build
as an error does. Each entry below says what you see, why and what to write instead; the link goes to the full text
in [Diagnostics](../diagnostics.md). To keep a deliberate exception, put `#pragma warning disable FUJUnnnn` around it
with a comment saying why.

`FUJU02xx`, `FUJU03xx` and `FUJU04xx` are checked only in Fuju's own assemblies (projects built with
`FujuFrameworkAssembly=true`), never in an application; the size traps they catch are under
[How to keep an application small](publishing.md#how-to-keep-an-application-small).

### `[State]`: FUJU0001 to FUJU0006

A `[State]` property is a `partial` property whose body the generator writes. When the declaration has the wrong
shape, the generator writes nothing and the error says why.

| Id | You see | Why | Fix |
|---|---|---|---|
| [FUJU0001](../diagnostics.md#fuju0001) | "[State] property must be partial" | Without `partial`, `{ get; set; }` is an ordinary auto-property that nothing tracks | `[State] public partial int Count { get; set; }` |
| [FUJU0002](../diagnostics.md#fuju0002) | "[State] property must be declared in an Observable" | Only a class derived from `Observable` (every `Component` and node is one) can track a property | Derive the class from `Observable` or `Component` |
| [FUJU0003](../diagnostics.md#fuju0003) | "[State] property must not be static" | State is tracked per object | Make it an instance property; share one object instead |
| [FUJU0004](../diagnostics.md#fuju0004) | "[State] property has unsupported accessors" | It is get-only, has `init`, is an indexer or returns by reference | Exactly `get; set;`; the setter may be `private` |
| [FUJU0005](../diagnostics.md#fuju0005) | "Type containing a [State] property must be partial" | The class, or a class it is nested in, is not `partial` | Add `partial` to each enclosing class |
| [FUJU0006](../diagnostics.md#fuju0006) | "[State] property already has an implementation" | You wrote the body as well | Remove the body, or remove `[State]` and write `get => Get(ref field); set => Set(ref field, value);` |

FUJU0001 is the one that can hide: if the error is suppressed, the property compiles and simply never updates what
reads it.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#not-partial -->
```csharp
public sealed partial class WrongToggle : Component
{
    [State] public bool On { get; set; }              // FUJU0001: not partial, so a plain auto-property

    protected override Node Build() => Text(() => On ? "on" : "off");
}
```
<!-- endsnippet -->

### `[Main]`: FUJU0010 to FUJU0018

The one `App` class marked `[Main]` gets a generated entry point for the system you build for.

| Id | You see | Why | Fix |
|---|---|---|---|
| [FUJU0010](../diagnostics.md#fuju0010) | "[Main] class must be a concrete App" | The class does not derive from `App`, is abstract, generic or file-local, or has no parameterless constructor | `[Main] public sealed class MyApp : App { … }` |
| [FUJU0011](../diagnostics.md#fuju0011) | "More than one [Main] class" | Two classes are marked | Keep `[Main]` on one |
| [FUJU0012](../diagnostics.md#fuju0012) | "The target platform is not referenced" | You build for a system (`-r win-x64`, say) whose platform package the project does not reference | With `Fuju.Sdk` this is automatic; otherwise reference the platform package the message names |
| [FUJU0013](../diagnostics.md#fuju0013) | "No entry point for the target" | No Fuju platform exists for the runtime identifier, or `FujuPlatform` has an unknown value | Build for macOS (`osx-arm64`), Windows (`win-x64`), Linux (`linux-x64`, `linux-arm64`), iOS (`ios-arm64`, `iossimulator-arm64`), Android (`android-arm64`, `android-x64`) or the web (`browser-wasm`) |
| [FUJU0014](../diagnostics.md#fuju0014) | "The target platform is not complete" (a warning) | The platform builds an entry point but cannot run on the target; none of Fuju's platforms is marked so | Build for a supported system |
| [FUJU0015](../diagnostics.md#fuju0015) | "[Main] in a project that is not an application" (a warning) | `[Main]` is in a library, so no `Main` is generated | Set `OutputType` to `WinExe`; in a project that has its own entry point and compiles your application's files (a test project), set `FujuGenerateEntryPoint=false` |
| [FUJU0016](../diagnostics.md#fuju0016) | "The platform cannot be created" | The platform class has no public parameterless constructor | Not something an application causes; report it |
| [FUJU0017](../diagnostics.md#fuju0017) | "More than one platform registered for the target" | Two referenced assemblies register different platforms (`[assembly: PlatformEntry(...)]`) for the system you build for | Reference one platform package for that system |
| [FUJU0018](../diagnostics.md#fuju0018) | "The platform registration is invalid" | A referenced platform package's `PlatformEntry` cannot be used; the message says why | Not something an application causes; report it to the package's author |

### `[Modifier]`: FUJU0020 to FUJU0022

You meet these only if you write your own modifiers: a `[Modifier]` method is the fixed-value form, and the
generator adds the `() => …` and `Signal<T>` forms beside it.

| Id | You see | Why | Fix |
|---|---|---|---|
| [FUJU0020](../diagnostics.md#fuju0020) | "[Modifier] method has an unsupported shape" | It is not a static extension method that takes the node and at least one value and returns the node, or a parameter is `ref`, `in`, `out`, `params`, a ref struct, or already a `Func<T>` | `public static T Rounded<T>(this T node, float radius) where T : Node { …; return node; }` |
| [FUJU0021](../diagnostics.md#fuju0021) | "Class containing a [Modifier] method must be partial" | The generated forms go beside it | `public static partial class MyModifiers` |
| [FUJU0022](../diagnostics.md#fuju0022) | "Modifier form already written by hand" (a warning) | You wrote a `Func<T>` or `Signal<T>` form yourself, so that one is not generated | Delete yours to use the generated one |

### Tracking mistakes: FUJU0100 to FUJU0108

These compile, run, and silently stop the interface from following your state (FUJU0107 and FUJU0108: from doing
what the code says). Where an example is given, the wrong form is next to the right one.

#### FUJU0100: a delegate-typed member shares a name with a modifier

[FUJU0100](../diagnostics.md#fuju0100). A property or field of your node class has a delegate type and the name
of a modifier, such as `public Action? Sort`. C# invokes the delegate instead of the extension method, so
`.Sort(...)` stops compiling on that class. Rename the member (`OnSort`). A member of any other type may share a
modifier's name: `[State] public partial double Width` does not stop `.Width(240)` from calling the modifier.

#### FUJU0101: state accessors that are not the canonical pair

[FUJU0101](../diagnostics.md#fuju0101). A hand-written state property reads through `Get` but writes past `Set`
(writes notify nothing), or the other way round (reads are not tracked).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#accessor-wrong -->
```csharp
public sealed class WrongDocument : Observable
{
    public int Pages { get => Get(ref field); set => field = value; }   // FUJU0101: the write notifies nothing
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#accessor-right -->
```csharp
public sealed class Document : Observable
{
    public int Pages { get => Get(ref field); set => Set(ref field, value); }
}
```
<!-- endsnippet -->

Or let the generator write it: `[State] public partial int Pages { get; set; }` in a `partial` class.

#### FUJU0102: a state accessor passes a field that is not its own

[FUJU0102](../diagnostics.md#fuju0102). A property's identity is its own backing field, so passing a static field,
another object's field, a local or another property's field to `Get` or `Set` reads one property and notifies
another, or none. Pass `ref field`.

#### FUJU0103: state read once instead of tracked

[FUJU0103](../diagnostics.md#fuju0103). A value computed from state is passed where the method also takes a
function. The value is read once, when the node is created, and never again.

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

The same goes for modifiers: `.Width(() => Size)`, not `.Width(Size)`. A deliberate snapshot reads the state into a
local first.

#### FUJU0104: `Build()` decides from tracked state

[FUJU0104](../diagnostics.md#fuju0104). An `if`, `?:`, `switch` or loop in `Build()` itself reads state. `Build()`
runs once, when the component mounts, so the decision never changes.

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

Use `Show(() => …)` for a condition, `For(() => items, …)` for a sequence, and `Dynamic(() => …)` for anything more
complicated. When taking the value once is what you mean (an animated value's starting point, say), write it as
`Reactive.Untracked(() => IsOpen ? 240f : 48f)`: that states the intent, and the analyzer does not report it.

#### FUJU0105: `Build()` writes tracked state

[FUJU0105](../diagnostics.md#fuju0105). `Build()` assigns a state property. Without Hot Reload you may not notice,
but `Build()` runs again after every edit under [Hot Reload](hot-reload.md), and each time it resets what the user
had reached.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#write-wrong -->
```csharp
public sealed partial class WrongVolume : Component
{
    [State] public partial int Level { get; set; }

    protected override Node Build()
    {
        Level = 5;                                    // FUJU0105: every rebuild resets it
        return Column(
            Text(() => $"Volume {Level}"),
            Button("Louder", () => Level++));
    }
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#write-right -->
```csharp
public sealed partial class Volume : Component
{
    [State] public partial int Level { get; set; }

    public Volume() => Level = 5;                     // once, when the instance is created

    protected override Node Build() =>
        Column(
            Text(() => $"Volume {Level}"),
            Button("Louder", () => Level++));
}
```
<!-- endsnippet -->

Write state from handlers and effects; give it its first value in the constructor or an initializer.

#### FUJU0106: a `Dynamic` block that is a simple condition

[FUJU0106](../diagnostics.md#fuju0106). A `Dynamic` block chooses between two fixed subtrees. `Dynamic` rebuilds its
subtree whenever anything its function reads changes, here every time a mail arrives, even when the choice stays
the same; `Show` rebuilds only when the condition flips.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#dynamic-wrong -->
```csharp
public sealed partial class WrongBadge : Component
{
    [State] public partial int Unread { get; set; }

    protected override Node Build() =>
        Dynamic(() => Unread > 99 ? Text("99+") : Text("New mail"));   // FUJU0106
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/Tracking.cs#dynamic-right -->
```csharp
public sealed partial class Badge : Component
{
    [State] public partial int Unread { get; set; }

    protected override Node Build() =>
        Show(() => Unread > 99, () => Text("99+"), () => Text("New mail"));
}
```
<!-- endsnippet -->

The message names the `Show` to write. A rebuild on purpose (to replay an entrance animation) is a reason to
suppress it.

#### FUJU0107: a transition of a property that cannot animate

[FUJU0107](../diagnostics.md#fuju0107). A `.Transition(...)` names `StyleProperties.BackgroundSizing` or a text
property (`FontFamily`, `FontSize`, `FontWeight`, `Italic`, `LineHeight`, `TextStyle`, `Text`). Such a property
changes at once whatever the transition says. Remove it from the transition.

#### FUJU0108: cleanup that encloses an `await` in a component

[FUJU0108](../diagnostics.md#fuju0108). A `finally` block or a `using` in a component encloses an `await`. An
`await` in a component does not resume once the component has unmounted, so if it goes while it waits, the
`finally` block or the disposal never runs. Register cleanup that must happen on the component's
`Unmounted` token (`Unmounted.Register(...)`) or on the handler's `CancellationToken`. Where the cleanup only resets
the component's own state, suppress the warning: that state goes with the component.

## Errors at run time

These throw an `InvalidOperationException` whose message says what to do. In a test the exception fails the test;
in a running application the first one stops the event loop and `App.Run` rethrows it.

### A `List` needs a bounded height

"A List needs a bounded height: give it .Grow() in a column, a fixed size, or put it where its size is limited."
A lazy `List` creates only the items that fit in its viewport, so it must know how tall the viewport is. A column
lets its children be as tall as they like:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#list-unbounded -->
```csharp
Column(
    Text("Inbox"),
    List(() => Subjects, s => s, s => Text(s)))   // throws: a column gives it unlimited height
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#list-bounded -->
```csharp
Column(
    Text("Inbox"),
    List(() => Subjects, s => s, s => Text(s)).Grow())   // takes the column's remaining height
```
<!-- endsnippet -->

`.Grow()` works when the column itself has a limited height (a window's content does). A horizontal `List` needs a
bounded width in the same way, and a `List` that also scrolls across its axis needs both.

### The same key twice

"For received the same key twice: Ada" (or `List`, or `TabView`). `For` and `List` match items to nodes by key across
changes, so keys must be unique among the items:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#duplicate-key -->
```csharp
For(() => People, p => p.Name, p => Text(p.Email))     // throws: two people are called Ada
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#unique-key -->
```csharp
For(() => People, p => p.Email, p => Text(p.Email))    // the e-mail address is unique
```
<!-- endsnippet -->

Use an identifier that belongs to the item and does not change while it lives. An index is unique but not stable:
removing the first item would give every node another item's key.

### A node already in the tree

"The node already has a parent." A node is one object in one place, so it cannot appear twice:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#node-twice -->
```csharp
TextNode star = Text("*");
return Row(star, Text("Favourites"), star);            // throws: a node has one parent
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#node-factory -->
```csharp
static TextNode Star() => Text("*");
return Row(Star(), Text("Favourites"), Star());        // a new node for each place
```
<!-- endsnippet -->

The same applies to a node kept in a field and returned again by a `Show` branch or a `For` template that is already
showing it elsewhere; `Dynamic` reports it as "A Dynamic block returned a node that is already in the tree
elsewhere."

### State used from another thread

"State was read or written on a thread other than the UI thread. …" State belongs to the UI thread. Code after an
`await` in a handler already runs there; `Task.Run` does not:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#thread-wrong -->
```csharp
public sealed partial class Clock : Component
{
    [State] public partial string Time { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(() => Time),
            Button("Refresh", () => Task.Run(() => Time = DateTime.Now.ToString("T"))));   // throws on the pool thread
}
```
<!-- endsnippet -->

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#thread-right -->
```csharp
public sealed partial class AsyncClock : Component
{
    [State] public partial string Time { get; set; } = "";

    protected override Node Build() =>
        Column(
            Text(() => Time),
            Button("Refresh", async () =>
            {
                string now = await Background.Run(() => DateTime.Now.ToString("T"));   // work off the UI thread
                Time = now;                                                            // back on the UI thread
            }));
}
```
<!-- endsnippet -->

Run slow work with `await Background.Run(…)` and use its result after the `await`; do not use
`ConfigureAwait(false)` in code that touches state; send data produced on another thread through an `Inbox<T>`
([Asynchronous work](async.md)). The check exists only in Debug builds (`dotnet run`, `dotnet watch`, `dotnet test`):
a published build does not check, so there the same mistake can corrupt state without any error. The check also
needs a UI thread to compare with: `App.Run` claims the thread it runs on, and a window opened without it (a test's
`UITest.Mount`) claims the thread that opened it while it is open, so the check fires under both `UITest.Run(app, …)`
and `UITest.Mount`.

### A child measured twice in your own container

"A node was measured twice in one layout pass. A container must measure each child at most once." A container (a
class derived from `Layout`) whose `Arrange` calls `Measure` twice on one child causes it, but only a Debug build of
Fuju reports it, as in the Fuju repository; with the Fuju packages, which are Release builds, nothing does:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Troubleshooting/RuntimeErrors.cs#measure-twice -->
```csharp
public sealed class FirstFits : Layout
{
    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        for (int i = 0; i < children.Count; i++)
        {
            Size size = children[i].Measure(constraints);
            if (size.Width <= constraints.MaxWidth)
            {
                Size again = children[i].Measure(Constraints.Tight(size));   // Debug: throws, measured twice
                children[i].Place(0, 0);
                return again;
            }
        }
        return default;
    }
}
```
<!-- endsnippet -->

Measure each child once, keep the size it returns (or read `children[i].Size` later) and place it. The check is
compiled into Fuju only when Fuju itself is built in Debug, which is the case inside the Fuju repository but not for
the Fuju package an application references: there, measuring twice is not reported and makes layout slower or
wrong. See [Layout](layout.md) for writing containers.

## My label does not update

Go through these in order:

1. **Is the value passed as a function?** `Text(() => $"{Count}")`, not `Text($"{Count}")`; `.Width(() => W)`, not
   `.Width(W)`. The analyzer reports the second as FUJU0103, but only where the method has a function form.
2. **Is the property tracked?** A `[State]` property must be `partial` in a `partial` class (FUJU0001, FUJU0005); a
   hand-written one must read with `Get(ref field)` and write with `Set(ref field, value)` (FUJU0101, FUJU0102). A
   plain property, a field or a local is not state.
3. **Is the decision in `Build()`?** An `if` on state in `Build()` runs once (FUJU0104). Use `Show`, `For` or
   `Dynamic`.
4. **Did you change a collection in place?** Adding to a `List<T>` notifies nothing. Use a `StateList<T>`, or assign
   a new collection to a state property.
5. **Did you change an object inside a state property?** Setting `Person.Name` on the object a `[State] Person`
   holds changes nothing that state tracks, unless `Name` is itself a state property of an `Observable` `Person`.
   Make the inner class `Observable` with state properties, or assign a new object.
6. **Is the write reaching the same object?** A component created twice (once in a field, once in `Build()`) has two
   instances; the one on screen is the one that was mounted. In a test, `ui.Find<MyComponent>()` returns it.
7. **Is the write on the UI thread?** In Debug a write from another thread throws (above). If something swallows the
   exception (a `Task` nobody awaits), nothing updates.
8. **Is anything shown at all?** A node with zero size or behind another shows nothing even when its text is right:
   in a test, read the node's content (`ui.FindByTestId<TextNode>("count").Content`) to tell the two apart.

## Size

A published application is larger than you expected: see [How to keep an application small](publishing.md#how-to-keep-an-application-small). The usual causes are the
first `Task` (about 250 KB), a tracked value of an enum type (about 83 KB), `HttpClient` (3.6 to 3.9 MB) and SVG
`<text>` (1.2 to 1.4 MB, removed with `FujuSvgText=false`).

## System-specific problems

| System | Problem | What to do |
|---|---|---|
| Windows and Linux on x64 | The published program does not start; on Windows a message box says "Processor not supported" | The processor has no AVX2. Publish with `<IlcInstructionSet>x86-64-v2</IlcInstructionSet>` to support it ([x64 processors need AVX2](publishing.md#x64-processors-need-avx2)) |
| macOS | macOS refuses to open a downloaded application, saying that Apple cannot check it | The bundle has only an ad-hoc signature. Sign with a Developer ID (`FujuCodesignIdentity`) and notarise it ([macOS](publishing.md#macos)) |
| Windows 10 | The window has no Mica or Acrylic, emoji look flat, or corners are square | Windows 10 lacks those features and the application leaves them out; Windows 11 is the supported system ([Windows 10](what-is-fuju.md#windows-10)) |
| Windows | SmartScreen warns on first launch | The executable is not signed: set `FujuSignCommand` ([Windows](publishing.md#windows)) |
| Windows | Tests that open real windows fail when run over SSH or as a service | They need the interactive desktop session; a service or SSH login runs in session 0, which has no visible desktop. Tests written with `Fuju.Testing` open no real window and run anywhere. This matters only for tests, never for an application users start |

Next: [Diagnostics](../diagnostics.md), the full text of every diagnostic.
