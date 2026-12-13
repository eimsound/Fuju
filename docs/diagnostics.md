# Diagnostics

Fuju's source generators and analyzers (`src/Fuju.Generators`) report these diagnostics, and `Fuju.Sdk`'s build targets the `FUJU1xxx` ones. The ids are stable: an id is never reused for a different check. Every analyzer diagnostic is defined in `src/Fuju.Generators/Shared/Descriptors.cs`, listed in `src/Fuju.Generators/AnalyzerReleases.Shipped.md` under the release that first carried it, or in `AnalyzerReleases.Unshipped.md` until a release does, and links to its section here (`docs/diagnostics.md#fujunnnn`). Each project that references Fuju gets them automatically: in this repository through the root `Directory.Build.targets` (every project under `src/`, `samples/` and `tests/` that does not set `FujuGenerators=false`), from the package through `analyzers/dotnet/cs`. Warnings are errors in this repository. To silence one occurrence on purpose, use `#pragma warning disable FUJUnnnn` with a comment that says why. The analyzers' tests are in `tests/Fuju.Generators.Tests` and those of the `FUJU1xxx` diagnostics in `tests/Fuju.Packaging.Tests`; each section names the ones that pin it.

| Id | Severity | Title |
|---|---|---|
| [FUJU0001](#fuju0001) | Error | `[State]` property must be partial |
| [FUJU0002](#fuju0002) | Error | `[State]` property must be declared in an `Observable` |
| [FUJU0003](#fuju0003) | Error | `[State]` property must not be static |
| [FUJU0004](#fuju0004) | Error | `[State]` property has unsupported accessors |
| [FUJU0005](#fuju0005) | Error | Type containing a `[State]` property must be partial |
| [FUJU0006](#fuju0006) | Error | `[State]` property already has an implementation |
| [FUJU0010](#fuju0010) | Error | `[Main]` class must be a concrete `App` |
| [FUJU0011](#fuju0011) | Error | More than one `[Main]` class |
| [FUJU0012](#fuju0012) | Error | The target platform is not referenced |
| [FUJU0013](#fuju0013) | Error | No entry point for the target |
| [FUJU0014](#fuju0014) | Warning | The target platform is not complete |
| [FUJU0015](#fuju0015) | Warning | `[Main]` in a project that is not an application |
| [FUJU0016](#fuju0016) | Error | The platform cannot be created |
| [FUJU0017](#fuju0017) | Error | More than one platform registered for the target |
| [FUJU0018](#fuju0018) | Error | The platform registration is invalid |
| [FUJU0020](#fuju0020) | Error | `[Modifier]` method has an unsupported shape |
| [FUJU0021](#fuju0021) | Error | Class containing a `[Modifier]` method must be partial |
| [FUJU0022](#fuju0022) | Warning | Modifier form already written by hand |
| [FUJU0100](#fuju0100) | Warning | Delegate-typed node member shares a name with a modifier |
| [FUJU0101](#fuju0101) | Warning | State property accessors are not the canonical pair |
| [FUJU0102](#fuju0102) | Warning | State accessor passes a field that is not its own |
| [FUJU0103](#fuju0103) | Warning | Tracked state is read once instead of tracked |
| [FUJU0104](#fuju0104) | Warning | `Build()` decides from tracked state |
| [FUJU0105](#fuju0105) | Warning | `Build()` writes tracked state |
| [FUJU0106](#fuju0106) | Warning | `Dynamic` block is a simple condition |
| [FUJU0107](#fuju0107) | Warning | Transition of a property that cannot animate |
| [FUJU0108](#fuju0108) | Warning | Cleanup that encloses an await in a component |
| [FUJU0200](#fuju0200) | Warning | Record struct in a framework assembly |
| [FUJU0201](#fuju0201) | Warning | Range slicing an array in a framework assembly |
| [FUJU0202](#fuju0202) | Warning | Native import that binds lazily in a framework assembly |
| [FUJU0203](#fuju0203) | Warning | Delegate over a tuple that holds a reference in a framework assembly |
| [FUJU0204](#fuju0204) | Warning | Enum compared through EqualityComparer in a framework assembly |
| [FUJU0205](#fuju0205) | Warning | Delegate over an enum or a time value in a framework assembly |
| [FUJU0206](#fuju0206) | Warning | Generic argument check over a non-primitive type in a framework assembly |
| [FUJU0300](#fuju0300) | Warning | Public type shares its name with an implicitly imported type |
| [FUJU0301](#fuju0301) | Warning | Public type shares its name with another of Fuju's public types |
| [FUJU0400](#fuju0400) | Warning | Design value without a stated source |
| [FUJU0500](#fuju0500) | Warning | Allocations read from the thread's counter in a test |
| [FUJU1001](#fuju1001) | Warning | A platform package setting without the package |

The groups:

- **`FUJU00xx`** (category `Fuju.Usage`) are misuses of the generators' attributes: the generator emits nothing for the declaration and the analyzer says why. Reported in every project.
- **`FUJU01xx`** (`Fuju.Correctness`) are tracking mistakes that compile but silently stop the interface from updating. Reported in every project, applications included.
- **`FUJU02xx`** (`Fuju.NativeAot`) are constructs that make a Native AOT binary larger; **`FUJU03xx`** (`Fuju.Api`) concern the framework's public API names; **`FUJU04xx`** (`Fuju.Design`) concern where the framework's design values come from. All three are checked only in the framework's own assemblies: projects whose build property `FujuFrameworkAssembly` is `true`, which the root `Directory.Build.targets` sets for every project under `src/` unless the project sets it itself. An application never sees them (`ApplicationsAreNotChecked`).
- **`FUJU1xxx`** are reported by `Fuju.Sdk`'s MSBuild targets (`src/Fuju.Sdk/Sdk/Sdk.targets`), not by an analyzer. `<NoWarn>` silences one, as for any MSBuild warning.

Generated code is not analysed by any of the analyzers (each calls `ConfigureGeneratedCodeAnalysis(None)`): in particular the `Func<T>` and `Signal<T>` forms that `[Modifier]` generates are not checked by FUJU0205.

No diagnostic comes with a code fix. A code fix provider needs `Microsoft.CodeAnalysis.CSharp.Workspaces`, which may not be referenced from an assembly the command-line compiler loads (RS1038) and is not one of the packages the project allows; the messages say what to write instead.

## `[State]`

A `[State]` property is a partial property whose implementation the generator writes: `get => Get(ref field); set => Set(ref field, value);` (for a property of an enum or nullable-enum type, a setter that compares with `!=` and calls `Changed`, so that no `EqualityComparer<TEnum>` is needed; `ComparesEnumsWithoutTheGenericSet`). The checks are in `src/Fuju.Generators/State/StateShape.cs`, shared by the generator and `StateAttributeAnalyzer`, in this order: static, not partial, not in an `Observable`, accessors, containing type not partial, already implemented. Only the first problem is reported (`InvalidDeclarationsAreReportedAndNotImplemented`).

```csharp
public sealed partial class TodoList : Component
{
    [State] public partial bool HideDone { get; set; }
}
```

### FUJU0001

The property is not `partial`. Without `partial`, `{ get; set; }` is an auto-property that nothing tracks. Add `partial`; the message gives the declaration to write.

### FUJU0002

The property's class does not derive from `Fuju.Observable` (`Component` and every node do), so there is no `Get`/`Set` to call.

### FUJU0003

The property is `static`. State is tracked per object (a property's identity is its field's offset inside one object), so static state is not supported.

### FUJU0004

The property's accessors are not exactly `get; set;`: it is an indexer, returns by reference, has no getter, has no setter, has an `init` accessor (it could never change after construction), or has no accessor list. The setter may be less accessible (`private set;`).

### FUJU0005

The class, or a class it is nested in, is not `partial`, so the implementing declaration cannot be added beside it. The message names the type.

### FUJU0006

The property already has an implementing declaration written by hand (the declaration itself has accessor bodies, or another part does). Remove it, or remove `[State]` and write `get => Get(ref field); set => Set(ref field, value);` by hand.

## `[Main]`

The one `App` subclass marked `[Main]` gets a generated entry point for the platform the build targets (see "Source generators" in the [architecture document](architecture.md)). The checks are in `src/Fuju.Generators/EntryPoint/MainAttributeAnalyzer.cs`, and they are pinned in `EntryPointGeneratorTests.cs`: FUJU0010 to FUJU0016, except FUJU0014, by `ProblemsAreReported`, FUJU0017 and FUJU0018 by `DuplicateAndInvalidPlatformRegistrationsAreReported`.

```csharp
[Main]
sealed class CounterApp : App
{
    protected override Window MainWindow() => Window("Counter", () => new Counter());
}
```

FUJU0010 is reported on each `[Main]` class as it is analysed. FUJU0011 to FUJU0018 are reported at the end of the compilation (they carry the `CompilationEnd` tag, so an IDE shows them only when it analyses the whole project) and only when some class is marked `[Main]`. FUJU0011 is always checked. `FujuGenerateEntryPoint=false`, which a project with its own entry point sets (a test project that compiles an application's source, say), turns off generation and FUJU0012 to FUJU0018, not FUJU0010 or FUJU0011. Of FUJU0012 to FUJU0018 at most one is reported, checked in this order: FUJU0013, FUJU0015, FUJU0012, FUJU0017, FUJU0018, FUJU0016, FUJU0014.

### FUJU0010

The `[Main]` class does not derive from `Fuju.App`, is abstract, is generic, is (or is nested in) a private or protected type, is file-local, or has no public or internal parameterless constructor.

### FUJU0011

More than one class is marked `[Main]`. The diagnostic is on the attribute of every one but the first in ordinal order of their full names.

### FUJU0012

The build targets a platform whose assembly the project does not reference, for example `-r win-x64` without `Fuju.Windows`. The message names the platform, what selected it, the type the entry point needs and the assembly that declares it. Reference the platform assembly, build for another runtime identifier, or set `FujuPlatform`.

Every target has its platform assembly: `Fuju.Apple` (macOS), `Fuju.Windows`, `Fuju.Linux` (`linux-*`; `linux-bionic-*` is Android), `Fuju.iOS`, `Fuju.Android` and `Fuju.Web` (`browser-wasm`, whose generated entry point calls `WebPlatform.RunAsync`).

### FUJU0013

No Fuju platform builds for the target: the runtime identifier names another system (for example `freebsd-x64`), `FujuPlatform` has a value other than `macos`, `windows`, `linux`, `ios`, `android` or `browser`, or there is no runtime identifier at all. The target is chosen from `FujuPlatform`, else the runtime identifier, else the target framework's platform, else the SDK's own runtime identifier (`EntryPointPlan.Select`).

### FUJU0014

The entry point is generated, but the platform type cannot run on this target yet: the target's `Incomplete` text in `src/Fuju.Generators/EntryPoint/PlatformTargets.cs` says what it still needs. Every target's `Incomplete` is `null`, so no build reports it.

### FUJU0015

`[Main]` is in a project that does not build an executable (`OutputType` other than `Exe` or `WinExe`, or a compilation that is not a console or Windows application) for a platform that needs one; no entry point is generated. Android is exempt: its entry is a shared library's `JNI_OnLoad`.

### FUJU0016

The platform type has no public constructor callable without arguments (every parameter optional or `params`), so the generated `Main` cannot create it. Checked only for platforms whose entry point is a process `Main` (not Android or the web, whose entry points do not construct the platform this way).

### FUJU0017

Referenced assemblies declare `[assembly: PlatformEntry(...)]` for the build target with different platform types. The
message names two of them. Reference only one platform assembly for that target. The same type registered twice with the
same kind counts once; registered with two kinds, it is FUJU0018.

### FUJU0018

A referenced assembly's `[assembly: PlatformEntry(...)]` cannot be used, and the message says why:

- for the build target, the type is registered with more than one `PlatformEntryKind`, or with a value that is neither
  `Main` nor `Async`;
- the type cannot be found (the registering assembly takes it from an assembly the application does not reference);
- the type is not a public non-generic class or struct;
- with `PlatformEntryKind.Main`, the type is abstract or has no public constructor callable without arguments;
- with `PlatformEntryKind.Async`, it has no `public static Task<int> RunAsync(Fuju.App)`;
- for the build target, the registration names no type (`typeof` is `null`);
- the registration names no platform (an empty string), whatever the build target.

Other platform names are compared with the build's platform without regard to case; a name that is not one of
`macos`, `windows`, `linux`, `android`, `ios` or `browser` matches no build and is not reported. A registration with an
argument that does not compile (a platform project being edited) is left out: the compiler reports it in that project.
A registration in a built assembly whose arguments cannot be read is left out the same way.

## `[Modifier]`

A `[Modifier]` method is the fixed-value form of a modifier; the generator adds the `Func<T>` and `Signal<T>` forms of its last parameter beside it. The checks are in `src/Fuju.Generators/Modifiers/ModifierShape.cs` and `ModifierAttributeAnalyzer.cs` (`InvalidMethodsAreReportedAndNotGenerated`, `HandWrittenFormsAreKeptAndReported`).

```csharp
public static partial class Modifiers
{
    /// <summary>Fixes the width, within the parent's constraints.</summary>
    [Modifier]
    public static T Width<T>(this T node, float width)
        where T : Node
    {
        node.FixedWidth = width;
        return node;
    }
}
```

### FUJU0020

The method's shape is not supported. It must be a public or internal static extension method; its receiver (the node) must be a reference type taken by value and returned, and the method must not return by reference; it must take at least one more parameter; no parameter may be `ref`, `in`, `out`, `params` or a ref struct; and its last parameter must not already be a `Func<T>` or a `Signal<T>`. The message says which rule is broken.

### FUJU0021

The static class declaring the method, or a class it is nested in, is not `partial`, so the other forms cannot be generated beside it.

### FUJU0022

A form the generator would add is already written by hand in the same class (same name, same leading parameter types, a `Func<T>` or `Signal<T>` of the last parameter's type). The hand-written form is kept and that form is not generated; delete it to use the generated one. This is the diagnostic that guides migrating hand-written modifiers ("Migrating a hand-written modifier" in the architecture document).

## Tracking mistakes

These analyzers recognise *state* (`src/Fuju.Generators/Analyzers/StateKnowledge.cs`): a `[State]` property; a property declared in source in an `Observable` whose getter calls `Get(ref …)` or `Track(ref …)`; `Signal<T>.Value`; `StateList<T>.Count` and its indexer, and calls of its methods or a `foreach` over it; and derived state, a getter declared in source that reads such a property of the same object (followed up to four levels). Hand-written state properties in referenced assemblies are not visible (their bodies are not in metadata) unless they carry `[State]`.

### FUJU0100

A property or field of a delegate type (or `dynamic`) on a node type (a type deriving from `Fuju.Node`) has the name of a modifier. When C# resolves `card.Sort(...)` it considers only members that can be invoked: a property of an ordinary type is dropped and the extension method is found, but a delegate-typed member is invoked instead, so `.Sort(...)` stops compiling on that type. Modifiers are the extension methods on nodes declared in the Fuju assembly and in the project being compiled. Static members, indexers and overrides are not reported (an override's base is). Rename the member (`OnSort`). When only the modifier is in the project and the member is in a referenced assembly, the diagnostic is on the modifier (`DelegateMemberNamedLikeAModifierIsReported`, `OrdinaryPropertiesNamedLikeModifiersAreNotReported`).

```csharp
public sealed partial class Card : Component
{
    [State] public partial double Width { get; set; } = 120;   // fine: new Card().Width(240) calls the modifier
    public Action? Sort { get; set; }                            // FUJU0100: call it OnSort
    ...
}
```

### FUJU0101

A property whose accessors call `Observable`'s `Get`, `Set`, `Track` or `Changed` with a `ref` argument reads through `Get` or `Track` but its setter does not write through `Set` or `Changed` (writes never update what read it), or writes through one of them while its getter does not read through `Get` or `Track` (reads are not tracked). Static properties are not checked (`AccessorsThatAreNotThePairAreReported`).

```csharp
public int Count { get => Get(ref field); set => field = value; }   // FUJU0101
```

### FUJU0102

A state accessor passes something other than its own backing field to `Get`, `Set`, `Track` or `Changed`: a static field, a field of another object, a local, or a field different from the one the other accessor passes. A property's identity is that field's offset in `this`, so any of these reads one property and notifies another, or none. Pass `ref field`, or an instance field of this object (declared in its class or a base class) that only this property uses, as `Signal<T>` does (`FieldsThatAreNotThePropertysOwnAreReported`).

### FUJU0103

An argument computed from state is passed where the same method has an overload that takes `Func<T>` at that position (same number of parameters, `T` the parameter's type): the value is read once, so the node never follows the state.

```csharp
Text($"Clicked {Count} times")          // FUJU0103: Text(() => $"Clicked {Count} times")
Text("x").Width(Size)                    // FUJU0103: .Width(() => Size)
Button($"Add {Count}", () => Count++)    // fine: Button has no form that takes Func<string>
```

Only the argument's own expression counts, not lambdas inside it, and parameters of a delegate type are skipped. A deliberate snapshot reads the state into a local first (`SnapshotsOfStateWhereAFunctionIsTakenAreReported`, `TrackedFunctionsAndPlainValuesAreNotReported`).

Not reported in a `Dynamic` block's own code, which is tracked: the block runs again when the value changes, so the argument does follow it (by rebuilding). Lambdas nested in the block are still checked (`ASnapshotInTheBlockItselfIsTrackedButOneInANestedLambdaIsNot`).

### FUJU0104

An override of `Component.Build()` decides from state in its own statements: an `if` condition, a `?:`, a `switch` statement or `switch` expression, a `while`, `do` or `for` condition, or the collection of a `foreach` reads state outside any lambda or local function. `Build()` is not tracked and runs once per mount, so the decision is taken once. Use `Show(() => condition, …)` or `For(() => items, …)`.

Chosen because it has essentially no legitimate use: a component that wants a fixed choice takes it from a constructor parameter, not from state. A value that is meant to be taken once from state (the starting width of an animated value) is written inside `Reactive.Untracked(() => …)`, which says so and is not reported (`AOneTimeReadInUntrackedIsNotReported`). Lambdas and local functions in `Build()` (bindings, handlers, `Show` branches) are not inspected (`BuildDecidingFromStateIsReported`, `TrackedFormsAndOtherMethodsAreNotReported`).

### FUJU0105

An override of `Component.Build()` writes a state property in its own statements: an assignment, a compound assignment, `??=`, `++` or `--` whose target is a stored state property (a `[State]` property, a hand-written `Get`/`Track` property, `Signal<T>.Value`, or a `StateList<T>` indexer; derived properties and calls such as `StateList<T>.Add` are not reported). `Build()` runs again on every Hot Reload rebuild, so the write resets the state Hot Reload is meant to keep, and it schedules the bindings created by the same build. Give state its initial value where it is declared or in the constructor: for a `[State]` property, its property initializer (`[State] public partial int Stars { get; set; } = 3;`); for a hand-written one, its backing field's initializer. Write state from handlers or effects (`BuildWritingStateIsReported`).

The message says "Initialise state in a field initializer or the constructor"; for a `[State]` property that means the property initializer above.

### FUJU0106

A `Dynamic` block that is one two-way decision on state (`c ? a : b`, `if (c) return a; else return b;` or `if (c) return a; return b;`) whose two outcomes are fixed. `Dynamic` rebuilds its subtree whenever anything the condition reads changes, even when the choice stays the same; `Show(() => c, () => a, () => b)` rebuilds only when the condition flips. The message names the `Show` to write (`Show(() => !condition, () => node)` when the first outcome is `null`).

```csharp
Dynamic(() => IsBig ? Text("big") : null)   // FUJU0106: Show(() => IsBig, () => Text("big"))
```

An outcome is fixed when, outside the lambdas in it, it reads no state, calls only methods of the Fuju assembly (factories and modifiers) and constructors, reads no property declared outside Fuju, uses no object initializer, assigns nothing and refers to no existing node (a local, field or parameter of a node type: a node returned again is kept, so such a block rebuilds nothing). The condition must read state; a block whose condition reads none runs once and is not reported. Blocks with three or more outcomes (`else if`, `switch`) and blocks of more than one decision are never reported (`src/Fuju.Generators/Analyzers/DynamicAnalyzer.cs`; `ATwoWayChoiceBetweenFixedSubtreesIsReported`, `BlocksShowCannotReplaceAreNotReported` in `DynamicAnalyzerTests.cs`).

Remaining false positives, both rare: a constructor of the application's own that reads state (the analyzer cannot see into it), and a rebuild that is deliberate, to replay an enter animation. Suppress those with a comment.

### FUJU0107

A `.Transition(...)` names a property that no transition can animate: `BackgroundSizing` (which switches between two ways of drawing the background) or a text property (`FontFamily`, `FontSize`, `FontWeight`, `Italic`, `LineHeight`, `TextStyle`, `Text`, which changes layout). Such a property changes at once whatever the transition says, so naming it is a mistake that would otherwise pass silently. `StyleProperties.Paint`, "every paint property", is not reported for the background sizing it includes (`src/Fuju.Generators/Analyzers/TransitionAnalyzer.cs`; `ATransitionOfAPropertyThatCannotAnimateIsReported` in `AnalyzerTests.cs`).

### FUJU0108

A `finally` block, a `using` statement or a `using` declaration in a component (a type deriving from `Fuju.Component`) encloses an `await`: in a handler, in `Build`'s lambdas or in a method of the component. An `await` in a component resumes in the scope it started in, and not at all once that scope is disposed (the component unmounted, its `Show` branch went), so if the component goes while it waits the `finally` block or the disposal never runs. Register cleanup that must happen on the component's token, `Unmounted.Register(...)`, or on the handler's `CancellationToken`; it runs synchronously, on the UI thread, while the scope is disposed. Not reported: an `await` inside a lambda or local function nested in the block (it belongs to another method), and code inside a lambda passed to `Background.Run`, whose continuations run on the thread pool and are not dropped (`CleanupThatEnclosesAnAwaitInAComponentIsReported`, `CleanupWithoutAnAwaitOrOutsideComponentsIsNotReported`; `src/Fuju.Generators/Analyzers/CleanupAfterAwaitAnalyzer.cs`).

```csharp
Button("Save", async ct =>
{
    Busy = true;
    try { await api.SaveAsync(ct); }
    finally { Busy = false; }        // FUJU0108: does not run if the component unmounts during the save
})
```

Where the cleanup only resets the component's own state, as here, the warning can be suppressed: the state goes with the component. Where it releases something outside (a connection, a file), register it on the token instead.

## Native AOT size (framework assemblies only)

The architecture document's table ["Constructs that pull large runtime components into a binary"](architecture.md#constructs-that-pull-large-runtime-components-into-a-binary) lists each construct and says which have a diagnostic. FUJU0200 to FUJU0202 are in `src/Fuju.Generators/Analyzers/NativeAotConstructAnalyzer.cs`, FUJU0203 to FUJU0206 in `SizeTrapAnalyzer.cs` (`NativeAotBloatIsReportedInFrameworkAssemblies`, `SizeTrapsAreReportedInFrameworkAssemblies`, `ApplicationsAreNotChecked`). The other constructs in that table have no diagnostic, because they cannot be told from legitimate uses precisely enough.

### FUJU0200

A record struct. Its generated `ToString` and `PrintMembers` stay in every Native AOT binary that boxes one, and formatting an enum member keeps enum formatting and reflection metadata. Write a plain `readonly struct` with hand-written `IEquatable<T>`, `Equals`, `GetHashCode`, `==` and `!=`.

### FUJU0201

An array indexed with a range (`values[a..b]`, or an index argument of type `System.Range`), which calls `RuntimeHelpers.GetSubArray` (about 200–300 KB). Use `AsSpan(a, b - a)` or `Array.Copy`; slicing a span is free and is not reported.

### FUJU0202

A `[LibraryImport]` or `[DllImport]` written in source whose library is not listed as a `<DirectPInvoke Include="…" />` item in one of the assembly's `build/*.targets` files (the files applications import; the root `Directory.Build.targets` passes them to the analyzer as additional files), so it binds lazily and pulls the runtime's library loading and reflection into the binary (about 50 KB). List the library there with exactly the name the import uses (a Windows name matches with or without `.dll`; an item `library!Function` counts for the library), or resolve the function once and call it through a function pointer. An assembly without any `build/*.targets` file has every import reported.

### FUJU0203

A delegate created (a lambda, an anonymous method or a method group) whose `Invoke` takes or returns a `ValueTuple`, directly or nested in one, holding a reference type or a type parameter that may be one. Native AOT keeps every delegate type's `Invoke` invocable through reflection; over the shared form of such a tuple that needs a type loader template, whose `EqualityComparer<T1>` lookup keeps the run-time type builder and, through it, `Enum` formatting (about 300 KB: a single `For` cost 298,560 bytes while it sorted a `List<(Node, int)>`). Typical entrances are `List<(…)>.Sort(comparison)`, `RemoveAll(predicate)` and `string.Create(length, (…), action)`. Use a named struct, separate arrays or a loop; tuples of value types only, `KeyValuePair` and generic structs of one's own are not affected.

```csharp
items.Sort(static (a, b) => a.Index.CompareTo(b.Index));      // FUJU0203 for a List<(Node Node, int Index)>
string.Create(n, new TextRange(this, start), static (span, r) => r.Document.CopyTo(r.Start, span));   // a named struct: fine
```

### FUJU0204

An enum compared through `EqualityComparer<TEnum>.Default`: `Observable.Set` on a field of an enum type, `EqualityComparer<TEnum>.Default` itself, creating a `Dictionary`, `HashSet` or `ConcurrentDictionary` keyed by the enum or a `Signal<TEnum>` or `StateList<TEnum>`, and `List<TEnum>.Contains`, `IndexOf`, `LastIndexOf` and `Remove`. The comparer is an `EnumEqualityComparer`, which keeps the boxed enum, and a boxed enum keeps `Enum`'s formatting and reflection metadata (about 80 KB in an application that boxes no other enum). It also reports what reaches `Enum`'s virtual methods on a boxed value: `HashCode.Combine` or `HashCode.Add` over an enum, `GetHashCode`, `Equals` or `ToString` called on one, and any conversion of one to a reference type (`object`, `ValueType`, `Enum`, an interface, an interpolated string). Store the underlying integer and cast at the use, or compare and hash the integer. `[State]` properties of an enum type are generated with `!=` and are not affected.

```csharp
private byte _side;                                          // a PopupSide
public PopupSide Side { get => (PopupSide)Get(ref _side); private set => Set(ref _side, (byte)value); }
```

The one suppression in the framework is in `src/Fuju.Testing/UITest.Accessibility.cs`: a test failure's message names a role, and `Fuju.Testing` ships in test executables only.

### FUJU0205

A delegate created whose `Invoke` takes or returns an enum (or a nullable one), a `TimeSpan`, a `DateTime` or a `DateTimeOffset`, or a parameter of such a delegate type in a method visible outside the assembly (public or protected, in types that are too; the application creates that delegate). The reflectable `Invoke` boxes the value, which keeps `Enum`'s formatting (about 80 KB), `TimeSpan`'s (about 100 KB) or the date formatting and calendars (about 350 KB). Pass the underlying integer, ticks or a `bool` instead; for a public API, offer a form that takes a condition, as `Cursor(Func<bool>, CursorShape, CursorShape)` does.

```csharp
ChangeTheme(node, (byte)variant, static (s, v) => s.ForcedVariant = (ThemeVariant)v);   // not an Action<NodeStyle, ThemeVariant>
```

The one suppression in the framework is `Cursor(Func<CursorShape>)` in `src/Fuju/Modifiers.Input.cs`. Generated code is not analysed, so the `Func<TEnum>` and `Signal<TEnum>` forms that `[Modifier]` generates for an enum-valued modifier (`AlignItems`, for one) are not reported; they cost the same.

### FUJU0206

`ArgumentOutOfRangeException.ThrowIfLessThan` and the other generic `ThrowIf…` helpers over a type that is not a primitive number (a `TimeSpan`, a `DateTime`, an enum, `decimal`). They box the value to format their message, which keeps that type's formatting (about 66 KB for a `TimeSpan`). Compare and throw instead.

```csharp
if (debounce.Ticks < 0)
    throw new ArgumentOutOfRangeException(nameof(debounce), "The debounce must not be negative.");
```

## Public API (framework assemblies only)

Both checks are in `src/Fuju.Generators/Analyzers/ImplicitUsingClashAnalyzer.cs`. Only public top-level types are checked: a nested type is always reached through its containing type. When a type has both problems, only FUJU0300 is reported.

### FUJU0300

A public top-level type of a framework assembly with the name and arity of a public type, declared in another assembly, in one of the namespaces that implicit usings import into every application file (`System`, `System.IO`, `System.Linq`, `System.Collections.Generic`, `System.Net.Http`, `System.Threading`, `System.Threading.Tasks`). An application file that imports the type's namespace could name neither type without qualifying it (CS0104): `Fuju.Path` once made `Path.Combine` fail to compile in every file with `using Fuju;`, which is why the vector path type is `VectorPath`. Rename the type (`APublicTypeNamedLikeAnImplicitlyImportedOneIsReported`).

```csharp
namespace Fuju;
public sealed class Timer { }   // FUJU0300: System.Threading.Timer
```

### FUJU0301

A public top-level type of a framework assembly with the name and arity of a public type in another namespace under `Fuju`, in this assembly or one it references. A file that imports both namespaces can name neither without qualifying it. The checked type itself may be in any namespace: a framework assembly's `Other.Glow` clashes with `Fuju.Graphics.Glow` (`TwoOfFujusPublicTypesWithOneNameAreReported`). Rename one of them.

The framework has no FUJU0301 suppression: the scene's shadow primitive is `ShadowPrimitive` (`src/Fuju/Graphics/Primitives.cs`), beside the theme value `Fuju.Theming.Shadow` (`src/Fuju/Theming/Values.cs`).

## Design values (framework assemblies only)

### FUJU0400

Code in a framework assembly writes a duration, an easing curve or a colour as a literal without saying where it comes from. The project's rule is that every appearance and behaviour value has a public source or is plainly marked as Fuju's own; the Fluent tokens (`src/Fuju.Fluent/Theming`) are sourced as a whole in `src/Fuju.Fluent/Theming/FluentTokens.md` and the core's (`src/Fuju/Theming/ThemeTokens.cs`) one by one, so a control that uses a token needs nothing more. A control that writes a value itself must say, in a comment on the declaration or statement that holds it (its XML documentation, a comment before it, or a comment at the end of its line), either `Source:` followed by where the value was read, or `Ours:` followed by why no source applies. Use a theme token, or add such a comment.

```csharp
private static readonly Motion Fade = Motion.Milliseconds(167);                      // FUJU0400
private static readonly Motion Slide = Motion.Milliseconds(250, Easing.FastOutSlowIn); // Source: WinUI, a storyboard.
// Source: WinUI's DEFAULT_SPI_GETMOUSEHOVERTIME.
private const int HoverTimeMilliseconds = 400;
```

Where it applies: every source file of a framework assembly (`FujuFrameworkAssembly=true`). Applications are never checked.

What counts as a written value (`src/Fuju.Generators/Analyzers/DesignValueAnalyzer.cs`):

- a numeric literal (or an expression of literals, a cast or negation of one) among the arguments of `Motion.Milliseconds`, `new Motion`, `TimeSpan.FromMilliseconds`, `TimeSpan.FromSeconds`, `TimeSpan.FromTicks`, `Easing.CubicBezier`, or, with every argument a literal (a colour computed from others is not a written one), among those of `Color.Rgb`, `Color.Rgba`, `Color.Hex` or `new Color`;
- a numeric literal multiplied by `TimeSpan.TicksPerMillisecond` or `TicksPerSecond`;
- a `const` or `static readonly` field initialised with a literal whose name says it is a time (it contains `Millisecond`, `Ticks`, `Delay`, `Duration`, `Interval` or `Timeout`).

Not checked: sizes and offsets (too many, and too often arithmetic, to tell a design value from a computation); a literal that reaches one of these calls through a constant whose name is not a time word (`Motion.Milliseconds(Columns)` with `const int Columns = 4`). Pinned by `LiteralDurationsEasingsAndColoursInTheFrameworkNeedASourceOrOursComment`.

## Tests (projects that reference Fuju.Testing)

### FUJU0500

`GC.GetAllocatedBytesForCurrentThread` called or named in a project that references Fuju.Testing. Read around code under test, it counts the unused rest of the thread's allocation buffer, up to a few kilobytes, when a garbage collection (a background one in particular) retires the buffer meanwhile; whether one does depends on what earlier tests left behind and on time, so the test fails now and then. Measure with `Allocations.AssertNone` or `Allocations.Measure` ([Allocations](guide/testing.md#allocations)), which warm the steps up and then measure them in a region no garbage collection runs in.

```csharp
long before = GC.GetAllocatedBytesForCurrentThread();          // FUJU0500
Allocations.AssertNone(16, i => Frame(i), "frames of the fade"); // measured without a collection
```

The analyzer is `src/Fuju.Generators/Analyzers/AllocationCounterAnalyzer.cs`; Fuju.Testing itself is not checked. Pinned by `TheThreadsAllocationCounterIsReportedWhereFujuTestingIsReferenced`.

## Build (Fuju.Sdk)

### FUJU1001

`FujuPlatformPackageVersion` or `FujuPlatformPackagePlatform` is set in a build for which `FujuPlatformPackage` is not, so
it is not used and the build references Fuju's own platform package (`_FujuCheckPlatformPackageWithoutId`). Set
`FujuPlatformPackage` to the package's id, or `FujuPlatformPackagePlatform` with all three set for every build. A project
that sets `FujuPlatformPackage` only for some runtime identifiers and the version for all gets the warning in the builds
for the others, which no property tells apart from a forgotten package id: it adds `FUJU1001` to `NoWarn`. Pinned by
`PackagingTests.TheSdkAcceptsAThirdPartyPlatformPackageAndRequiresItsVersion`.
