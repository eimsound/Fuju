# The UI model

This file states how Fuju's user-interface layer works inside the core assembly `Fuju`: what one frame does,
how state is tracked, what nodes, components, `Show`, `For` and `Dynamic` are, what the source generators emit,
how asynchronous work is tied to the tree, and how Hot Reload keeps state. It is part of the architecture
document; the principles, the layers, the coding rules and the map of every section title are in
[`../architecture.md`](../architecture.md). Layout, input and accessibility are in
[`layout-and-input.md`](layout-and-input.md); styles, themes and controls in [`styling.md`](styling.md); the scene
and painting in [`graphics.md`](graphics.md). The guide pages [State and structure](../guide/state.md),
[Asynchronous work](../guide/async.md) and [Hot Reload](../guide/hot-reload.md) teach the same model to application
authors; this file states the rules a contributor must keep.

## One frame

The operating system owns the event loop. A window asks for a frame with `IPlatformWindow.RequestFrame`, or for one
after a delay with `IPlatformWindow.RequestFrameAfter(TimeSpan)`; the platform answers with `IWindowEvents.OnFrame`.
In that callback `WindowHost.OnFrame` (`src/Fuju/Hosting/WindowHost.cs`), in this order:

1. **Wakes the window's waits** (`WindowDelays.Wake`, `src/Fuju/Hosting/WindowDelays.cs`): every animator whose
   delayed moment has come (a caret blink, a scroll bar's fade) goes back on the clock. Window extensions hear of
   the frame here too (`WindowExtension.OnFrameStart`).
2. **Advances the window's animation clock** to the frame's timestamp (`AnimationClock.Advance`; see "Animation" in
   [`styling.md`](styling.md)).
3. **Applies a pending Hot Reload update**, in builds where Hot Reload exists (see "Hot Reload" below).
4. **Flushes state changes** (`Reactive.Flush`): computations whose inputs changed run again and write new property
   values into nodes. Each write marks the node as needing layout, paint, or neither.
5. **Lays out** the root if it, its constraints or the window size changed, then the window's overlay layers, then
   each relayout boundary that was scheduled (`WindowHost.Layout`; see "Layout" in
   [`layout-and-input.md`](layout-and-input.md)).
6. **Updates the window's popups and secondary windows** (`PopupLayer.Update`): opens those whose condition now
   holds, closes those whose condition stopped holding, and moves popups after their anchors. Then, if layout moved
   content under a pointer that stayed still, hovers what is under it now (`WindowHost.RehoverAfterLayout`).
7. **Paints**, if anything is marked. If the marked nodes paint ranges of the shape they had, they paint alone and are
   written over the last scene in place, which reports what changed. Otherwise nodes emit primitives into the next of
   two scenes, replaying the recorded paint of unchanged subtrees; `Scene.Finish` orders and batches them; and the
   window's `DamageTracker` compares the frame with the last one. `IRenderer.Render` draws the frame over the window's
   background (`Window.Background`, else what the window's backdrop leaves, else the theme's
   `ThemeColors.WindowBackground`, which Fluent names `SolidBackgroundFillColorBase`): only inside the rectangles that
   changed, all of it, or nothing when no pixel changed. A window that paints into an `IPaintSink` builds no scene:
   nodes paint into the sink instead. See "Painting and retained paint", "Patched frames" and "Damage: drawing only
   what changed" in [`graphics.md`](graphics.md).
8. **Reports the caret** of a focused text target to the platform (`WindowInput.AfterFrame`), only when it changed.
9. **Sends the accessibility changes** of the frame, while an assistive technology is attached
   (`SemanticTree.AfterFrame`; see "Accessibility" in [`layout-and-input.md`](layout-and-input.md)).

Rules:

- **Everything that becomes dirty during the frame, before painting, is handled by the same frame.** `RequestFrame`
  is ignored while the frame runs (`WindowHost.RequestFrame` checks `_inFrame`). After step 9 the window asks for
  another frame only if work is pending (a computation, paint, layout) or an animation is running; otherwise no
  frame is requested and nothing runs, except one delayed frame that lowers the platform's frame-rate hint a second
  after the need for frames fell (`WindowHost.UpdateFrameRateHint`). Test: `AnIdleWindowRequestsNoFrames`
  (`tests/Fuju.Tests/Hosting/WindowHostTests.cs`).
- **An event applies to what the application last set.** An event the window receives from the platform between
  frames (pointer, keys, text input, scrolling, a drop, an assistive technology's action, focus, a close request,
  a native text field's report), while no other is handled, first runs the computations that are pending
  (`WindowHost.Handle`), as the next frame would have: a key typed after a button cleared a field edits the cleared
  text, not the text still shown. Layout and painting wait for the frame. With nothing pending this does nothing.
  Test: `AnEventTheWindowReceivesIsAppliedAfterWorkTheApplicationLeftPending` (`tests/Fuju.Tests/State/SchedulingTests.cs`).
- **A wait asks for nothing until it is due.** A component that waits (the caret blink, a scroll bar's two-second
  fade delay) puts its animator to sleep in `WindowDelays`, which asks the platform for one delayed frame, at the
  earliest wait; a wait due sooner replaces the pending request. macOS implements `RequestFrameAfter` with a run-loop
  timer (`MacWindow.Delay.cs`), Windows with `SetTimer` (`Win32Window.Delay.cs`; delays of 50 ms or less are waited
  frame by frame, because window timers tick about every 15.6 ms), Linux with a one-shot timerfd on its event loop
  (`LinuxWindow.cs`), iOS with an `NSTimer` (`iOSWindow.Delay.cs`), Android with a runnable posted to the main
  looper (`AndroidWindow.cs`) and the web with `setTimeout` (`WebWindow.cs`); a platform that does not implement it
  gets the default, which waits frame by frame (see "The platform contract" in [`platforms.md`](platforms.md)). A wait counts from now on the clock of frame timestamps
  (`WindowHost.FrameClockNow`): the platform's `FrameClockNow` where it gives one, else the last frame's timestamp and
  the time a stopwatch measured since, and within a frame never earlier than that frame's timestamp, so that a wait
  asked for again as a frame starts after a long stillness counts from this frame. Test:
  `AWaitAskedForAgainAsAFrameStartsCountsFromThatFrameWhereThePlatformHasNoClock`.
- **A popup is a window of its own** with its own `WindowHost` and its own frames; it takes the theme in effect at
  its `PopupNode` in the owner's tree (`OpenedPopup.ResolveTheme`), the owner's reduced-motion setting, and the owner
  window's semantic tree.

## State tracking

State lives in ordinary properties on classes deriving from `Observable` (`src/Fuju/State/Observable.cs`):

```csharp
public int Count { get => Get(ref field); set => Set(ref field, value); }
```

`Get` records, when a computation is currently evaluating, that the computation read this property. `Set` stores
the value and, if it changed (`EqualityComparer<T>.Default`), schedules the computations that read it. A property's
identity is the byte offset of its backing field inside the object: no strings and no generated code are involved.
An object that nothing has observed carries one null field; the first tracked read allocates a small per-object
table, and subscribers live in a shared pool (`src/Fuju/State/DependencyGraph.cs`). A derived value is an ordinary
getter that reads other state properties.

Other state shapes are built on the same two calls: `Signal<T>` (one tracked `Value`), `StateList<T>` (a list
observed as a whole through a version counter: any change schedules every computation that read any part of it),
and `Observable.Track` and `Observable.Changed` for state mutated in place.

The same property can be declared with an attribute, `[State] public partial int Count { get; set; }`, and the
source generator writes the body (see "Source generators"). Writing `Set` on an enum field by hand keeps the boxed
enum's formatting and reflection in the binary; FUJU0204 reports it in Fuju's own assemblies (it runs only with
`FujuFrameworkAssembly=true`), and the generator avoids it.

A *computation* (`Computation`, `src/Fuju/State/Computation.cs`) is a piece of code whose reads are tracked: a
property binding (`Text(() => $"{Count}")`), the condition of a `Show`, the source of a `For`, the block of a
`Dynamic`, an `Effect`, or an element of the semantic tree. Each run re-records what it read, so dependencies follow
control flow.

Computations belong to a *scope* (`Scope`, `src/Fuju/State/Scope.cs`): a window's root, a component, a `Show`
branch, a `For` or `List` item, one run of a `Dynamic` block. Disposing a scope disposes every computation and
nested scope created in it, which removes all their subscriptions, and cancels its `CancellationToken`. Creating and
disposing are O(1) (intrusive linked lists).

**Scheduling** (`Reactive`, `src/Fuju/State/Reactive.cs`):

- Writes never run computations immediately. They mark them dirty and ask for a frame: the window that owns the
  computation's scope is asked directly; a computation outside any window asks through the application
  (`Reactive.WakeRequested`, set by `App.Start`, which `App.Run` calls), which asks one of its own windows for a frame
  or, with none open, posts one flush through `IPlatform.Post`. Tests flush explicitly with `Reactive.Flush`.
- A flush runs each dirty computation once, in creation order, from a heap keyed by creation id. A computation that
  creates others (a `Show`, a `For`, a component's build) always exists before them, so parents run before
  children, and a child that its parent's run disposed is skipped.
- A computation dirtied again during the flush, including by its own run, runs again in the same flush. One that
  runs more than `Reactive.MaxRunsPerFlush` (100) times in one flush throws `InvalidOperationException` (a cycle).
- `Reactive.Untracked` and `Scope.Run` evaluate code without recording its reads; building a subtree inside a
  computation goes through them, so the computation does not depend on what the build reads.

**One UI thread.** State is read and written on the UI thread only. In builds where the check exists (Debug), using
state from another thread while an application runs (from `App.Start`, which `App.Run` calls, until its session
ends) or while a window opened without one is open throws, with a message that says what to do instead
(`ThreadAccess`, `src/Fuju/Async/ThreadAccess.cs`; tests in `tests/Fuju.Tests/Async/ThreadAccessTests.cs`). The
check is a feature switch bound to the same runtime switch as Hot Reload, so published builds contain none of it
and reading or writing state costs the same as without it.

Tests: `tests/Fuju.Tests/State/StateTrackingTests.cs`, `SchedulingTests.cs`.

## Nodes

A node (`Node`, `src/Fuju/Nodes/Node.cs`) is created once and lives as long as it is in a window's tree. Updates
change its properties; they never rebuild it.

- **Factory functions** create nodes. The core's are on the static class `UI`: those in `src/Fuju/UI*.cs`
  (`Column`, `Row`, `Stack`, `Grid`, `Wrap`, `RelativePanel`, `Absolute`, `Viewbox`, `Spacer`, `ScrollView`, `List`,
  `HierarchyList`, `Text`, `Icon`, `Canvas`, `Show`, `For`, `Dynamic`, `Await`, `ShowPopup`, `ShowWindow`) and, as `partial` parts of `UI`, those of the controls in
  `src/Fuju/Controls/`. The Fluent controls' are on `FluentUI` in `Fuju.Fluent` (`src/Fuju.Fluent/Controls/`), since a
  class cannot be split across assemblies (see "Controls" in [`styling.md`](styling.md)). `using static Fuju.UI;` makes
  the core's available unqualified; Fuju.Fluent's build file adds `using static Fuju.Fluent.FluentUI;` to the project
  that references it.
- **Modifiers** are extension methods that change the node and return it: `.Padding(16)`. A modifier whose value
  can change accepts a fixed value, a tracked lambda (`Func<T>`) or a state object (`Signal<T>`), chosen by the
  argument's type with no implicit conversions. Visual modifiers also accept theme tokens. Only the fixed-value form
  is written; the source generator produces the other two (see "Source generators").
- **`Show`** (`src/Fuju/Nodes/ShowNode.cs`) creates a subtree while a condition holds and destroys it when the
  condition stops holding. Only the condition is tracked. Each branch is built in a scope of its own. **`.Visible(...)`**
  keeps the node and only hides it.
- **`For`** (`src/Fuju/Nodes/ForNode.cs`) maps a tracked sequence to nodes by key, creating, removing and moving
  nodes as the sequence changes; each item has its own scope. It always creates a node for every item. **`List`**
  takes the same arguments but creates only the items in or near the viewport, and scrolls (see "The lazy List" in
  [`layout-and-input.md`](layout-and-input.md)). When the source returns a `StateList<T>` directly, both read its
  versioned splice ring (`src/Fuju/State/StateListSplice.cs`, `src/Fuju/Nodes/ListNode.Splice.cs`) so inserts, removes,
  moves and single-item replacements update without calling the key selector on surviving items, falling back to full
  key matching on `Clear`, `ReplaceAll`, `Sort` or batches exceeding the 64-entry ring.
- **`Dynamic`** (`src/Fuju/UI.Dynamic.cs`, `src/Fuju/Nodes/DynamicNode.cs`) runs a block of ordinary code
  (`if`/`else`, `switch`) that returns the subtree to show, or `null`, and runs it again whenever state the block
  read changes. Its rules, all stated in the remarks of `DynamicNode`:
  - **What is tracked.** The whole block is one computation: every state it reads itself, in conditions and in
    arguments alike. Reads made later by the nodes it created (their bindings, a component's `Build`, a nested
    `Show`, `For` or `Dynamic`) are theirs, not the block's (`OnlyTheBlocksOwnReadsAreTracked`). A block that reads
    no state runs once. The block runs before the old subtree is touched; replacing the subtree runs untracked.
  - **The cost.** Every run destroys the previous subtree and creates the new one, even when the block takes the same
    branch: focus, scroll position, text being edited, component state and running animations inside the subtree
    are lost. `Show` tracks only its condition and rebuilds only when it flips. `Dynamic` is for coarse state such as
    the current page; FUJU0106 reports a block that is only a two-way choice `Show` would do, and FUJU0103 is not
    reported in the block's own code (lambdas nested in it are still checked).
  - **Scopes.** Each run builds in a scope of its own; when a run replaces the subtree, the previous run's scope is
    disposed with everything in it, so nothing it created keeps a subscription (`OnlyTheBlocksOwnReadsAreTracked`).
  - **The same instance is kept.** If a run returns the very instance the previous run returned (or `null` again),
    nothing in the tree changes and the first run's scope is kept. The new run's scope is disposed if the run
    created anything in it (`NonEmptyRerunsDisposeTheirScopeInsteadOfReusingIt`); an empty one is kept and reused by
    the next run, so a block that keeps returning `null` allocates nothing
    (`RepeatedNullReturnsReuseTheScopeAndDisposeSpareOnParentAndUnmount`).
  - **A node returned by more than one run must be created outside the block** (in `Build`, say). It then belongs to
    the enclosing scope and survives being switched away from: while it is not shown its bindings keep running, and
    a component held this way keeps its instance and state but builds its subtree again each time it is shown
    (`NodesCreatedOutsideTheBlockSurviveBeingSwitchedAwayFrom`). A node created *inside* the block belongs to that
    run and dies with it: a run that returns one cached there (`cached ??= …`) after another node was shown in
    between throws `InvalidOperationException`, and the previous content stays
    (`ANodeCachedInsideTheBlockIsRefusedWhenReturnedAfterItsRunEnded`).
  - **Errors.** A node that is already in the tree elsewhere is refused with an `InvalidOperationException` and the
    old content stays. If a re-run throws, what it created is disposed, the previous subtree stays and the exception
    propagates from the flush; what it read before throwing is still tracked
    (`ARunThatThrowsKeepsThePreviousContentAndRecoversOnTheNextChange`). If the first run throws, the exception
    propagates from `UI.Dynamic` and the block is disposed.
  - Tests: `tests/Fuju.Tests/State/DynamicTests.cs` (what is tracked, scopes, errors, exits and Hot Reload), and
    `ExitCancelTests` for a `Dynamic` that reverses an exit, against a full repaint.
- **`Show`, `For`, `Dynamic` and `Await` are fragments, transparent** to layout, painting, hit testing and the semantic tree:
  their children are laid out, painted and hit as if they were children of the enclosing container, and the
  fragment itself has no size, decoration or position of its own (`Node.MarkAsFragment`, `Node.IsFragment`;
  `ShowAndForContentIsLaidOutByTheEnclosingContainer`). `List` wraps a fragment returned by its template in a
  stack (`StackLayout`), because its items must be nodes it can measure.
- **Components** (`Component`, `src/Fuju/Nodes/Component.cs`) are classes with state in properties and the UI in
  `Build()`. `Build()` runs each time the component is mounted, not when it is constructed, in a scope of its own
  nested in the scope the component was created in; reads in it are not tracked (FUJU0104 reports a decision taken
  there from state, FUJU0105 a state write there). Constructor parameters are its inputs. Unmounting disposes the
  scope and drops the subtree, so a component mounted again builds afresh with the same instance and state.
  `Component.Rebuild()` discards the subtree and builds it again on the same instance; Hot Reload uses it.
- **Enter and exit.** A node with an `.Enter(...)` style that is mounted into a window already on screen starts from
  its enter values (a popup's content counts as mounted into a window on screen). A node leaving a `Show`, `For`,
  `Dynamic` or `List` that has an `.Exit(...)` style is marked exiting (`Node.TryBeginExit`) and stays, beside its
  replacement, until its exit animation ends; its scope is disposed at once. An exiting node and everything inside it
  is skipped by hit testing, cannot take focus, is not a Tab stop, has no active shortcuts and is left out of the
  semantic tree (`ExitingInputTests`). If the window closes or an ancestor is removed first, the node goes at once,
  and an exit cut short by unmounting does not come back when the fragment is mounted again
  (`AnExitCutShortByUnmountingDoesNotComeBackWhenMountedAgain`).
- **An exit that comes back.** What happens when the node's condition, key or block returns while its exit plays
  depends on whether its bindings are still alive (`tests/Fuju.Tests/Animation/ExitCancelTests.cs`):
  - `Dynamic` returning a node that is still exiting (one created outside the block, whose bindings live) keeps it
    where it is and reverses the exit from its current values (`Node.CancelExit`, `NodeStyle.CancelExit`), with the
    enter's timing if there is one and the exit's otherwise; the exit's done-callback never runs
    (`ANodeReturnedByDynamicWhileExitingReversesItsExitInPlace`).
  - `Show` and `For` have already disposed the exiting branch's or item's scope, so they build a new node, put it in
    the exiting one's place and start it from the exiting one's current values (`Node.ContinueFrom`). It looks like
    a reversal; the state inside is new (`AShowConditionFlippingBackRebuildsTheBranchWhereTheExitHadGot`).
  - Every frame of the `Dynamic` and `Show` cases equals a full repaint (`ExitCancelTests`).
- **`List` items** enter when a source change added them, and not when scrolling creates their node again
  (`ListAnimationTests.AnInsertedItemEntersAndItemsScrolledIntoViewDoNot`). A removed item with an exit style leaves the list's
  items at once (its scope is disposed) and its node stays where it was, out of reach of input, until the exit ends
  (`ARemovedItemExitsWhereItWasThenGoes`).
- **Behaviours** are modifiers that attach input handling, and with it the accessibility semantics, to any node:
  `.Clickable(action)` (pointer and keyboard activation; asynchronous overloads in `src/Fuju/Modifiers.Async.cs`),
  `.Checkable`, `.Adjustable`, `.Selectable`, `.Repeating`, `.Draggable`, `.DragSource`, `.DropTarget` (with
  `.OnDragEnter`, `.OnDragOver`, `.OnDragLeave` and `.OnDrop`), `.Focusable`, `.TabStop`, `.FocusOrder`,
  `.FocusScope`, `.OnFocusChanged`, `.OnKeyDown`, `.OnControlKeyDown`, `.OnKeyUp`, `.Shortcut`, `.OnPointerPressed`,
  `.OnPointerMoved`, `.OnPointerReleased`, `.OnDoubleClick`, `.OnScroll`, `.OnContextRequested`
  and `.Cursor` (`src/Fuju/Modifiers*.cs`, `src/Fuju/Controls/`). Built-in
  controls such as `Button` are composed from basic nodes, styles and behaviours; there is no template mechanism.
  A behaviour that must know when its node enters and leaves a window derives from the internal `NodeBehavior`
  (`src/Fuju/Nodes/NodeBehavior.cs`), so a node without one pays a null check.
- **State styles** such as `.Hover(s => s.Background(...))` list the paint properties to override while an
  interaction state is active (see "Styles" in [`styling.md`](styling.md)).
- **Testing seams in the core.** Fuju.Testing uses only the core's public API, so what it needs is public:
  `.TestId(id)` (`src/Fuju/Modifiers.Testing.cs`) sets `Node.TestIdentifier`, which tests find nodes by and the
  semantic tree reports as the element's automation identifier; `Node.IsHovered`, `IsPressed` and `IsFocusVisible`
  (`src/Fuju/Nodes/Node.Inspection.cs`) read interaction state; `WindowHost.ReadAccessibility` and
  `PerformAccessibilityAction` read and drive the semantic tree; `Background.PendingCount` counts pending background
  work (see "Asynchronous work"). The test projects listed with `InternalsVisibleTo` in `src/Fuju/Fuju.csproj` see the
  core's internals; those that stand in for an application (`Fuju.Testing.Tests`)
  or test Fuju.Web (`Fuju.Web.Tests`) build against the public API only; the design of Fuju.Testing is in [`delivery.md`](delivery.md).

**Per-node data that most nodes do not use is stored out of line** and allocated on first use
(`src/Fuju/Nodes/NodeExtras.cs`): padding, fixed sizes, grow factor, clipping, the test id, the accessibility data
and the attached fragment (a popup a node declares) in `NodeExtras`; size limits, alignment, direction and grid
placement in `LayoutExtras` (`src/Fuju/Layout/LayoutExtras.cs`); visual properties in `NodeStyle`; behaviours,
state styles and interaction state in `Interaction` and `NodeInput`. A node that sets none of them carries one
null field. Anything new that only some nodes use goes there, not into
`Node`'s own fields.

**A node member of a delegate type does not take a modifier's name.** When C# resolves `node.Sort(...)` it leaves out
members that cannot be invoked, so a property of an ordinary type may share a modifier's name and the modifier is
still found; a member of a delegate type is invoked in the modifier's place, and the modifier stops compiling on that
type (FUJU0100). Modifiers take the short name (`Padding`, `Gap`, `Width`, `Grow`, `Background`, `Border`, `CornerRadius`, `Clip`,
`FontSize`, `Color`, `Font`, `AlignItems`, `Justify`, `Visible`, `Enabled`, `Direction`, `Opacity`); the property
they set is a qualified noun (`ContentPadding`, `Spacing`, `FixedWidth`, `GrowFactor`, `BackgroundColor`,
`BorderWidths`, `CornerRadii`, `ClipsContent`, `TextSize`, `TextColor`, `FontDescriptor`, `ItemAlignment`,
`Justification`, `FlowDirection`, `GroupOpacity`), and a Boolean property starts with `Is` (`IsVisible`,
`IsEnabled`).

## Source generators

`src/Fuju.Generators` is one Roslyn component (netstandard2.0, `Microsoft.CodeAnalysis.CSharp` of the SDK's compiler
version) with three incremental generators (`StateGenerator`, `ModifierGenerator`, `EntryPointGenerator`) and the
analyzers listed in [`../diagnostics.md`](../diagnostics.md), whose ids are declared in
`src/Fuju.Generators/Shared/Descriptors.cs`. It runs only inside the compiler; nothing of it reaches an application.
In this repository the root `Directory.Build.targets` gives it to every project under `src/`, `samples/` and
`tests/` (`FujuGenerators=false` opts a project out). The Fuju package carries it under `analyzers/dotnet/cs`, with
the build properties it reads in `buildTransitive/Fuju.Generators.props` (from
`src/Fuju.Generators/build/Fuju.Generators.props`), which `buildTransitive/Fuju.props` imports
(`src/Fuju/build/Fuju.props`, packed by `src/Fuju/Fuju.csproj`).

**The generators read declarations, never method bodies:** a generated file changes only when the declaration it
comes from changes. Editing `Build()`, a modifier's body, a handler or an application's window description leaves
every generated file untouched, so Hot Reload sees only the user's own edit. Output is deterministic and
independent of file order. No generator intercepts calls or rewrites user code. Tests:
`tests/Fuju.Generators.Tests/IncrementalityTests.cs` (`EditingABuildBodyRunsNoPipelineAgain`,
`AddingAStatePropertyRegeneratesOnlyThatProperty`, `OutputIsDeterministicAndIndependentOfFileOrder`).

- **`[State]`** on a partial property of an `Observable` emits `get => Get(ref field); set => Set(ref field, value);`,
  one file per property, keeping the declaration's modifiers and accessor accessibility. For a property of an enum
  type (or a nullable enum) the setter compares with `!=` and reports with `Changed` instead of calling `Set`,
  because `Set` compares through `EqualityComparer<T>.Default`, which keeps the boxed enum and `Enum`'s formatting
  in the binary (`src/Fuju.Generators/State/StateGenerator.cs`; see the constructs table in
  [`../architecture.md`](../architecture.md)).
- **`[Main]`** on the one `App` subclass emits the entry point. The platform is chosen at build time: the property
  `FujuPlatform` if set (`macos`, `windows`, `linux`, `ios`, `android`, `browser`), else the runtime identifier being
  built for, else the target framework's platform (`net11.0-ios`), else the SDK's own runtime identifier (a plain
  `dotnet run` or `dotnet watch` runs on the machine that builds). Each platform has an entry in
  `EntryPoint/PlatformTargets.cs` naming its `IPlatform` type, its assembly and the kind of its entry point, which
  `EntryPointGenerator` renders; only the selected platform's types appear in the output, so a published application keeps one
  platform and nothing probes at run time. The shapes are: on macOS, Windows and Linux, a process `Main` that creates
  the platform and returns `App.Run(app, platform)`, which returns when the event loop ends (on Windows the `Main`
  carries `[STAThread]`); on iOS, a `Main(string[] args)` that calls `iOSPlatform.RunApplication(args, () => new
  App())`, which enters UIKit's event loop (`UIApplication.Main`) and starts the application with `App.Start` when
  the first window scene connects; on Android, a `MainActivity` deriving from `FujuActivity`, marked as the launcher
  activity, whose `CreateApp` creates the application (with intent filters for the application's document types,
  and a `WindowActivity` for its other windows, when it declares any), and the activity starts it with `App.Start`
  when its first surface exists; and on the web, a `Main` returning `WebPlatform.RunAsync(app)`, because the
  browser's event loop must get control back. `App.Start` returns an `AppSession` without entering a loop, for
  platforms whose event loop the system owns. A referenced assembly can register the platform type for a
  `FujuPlatform` value instead, with `[assembly: PlatformEntry(platform, type, kind)]`
  (`src/Fuju/Platform/PlatformEntry.cs`): the generated `Main` then creates that type and calls `App.Run`
  (`PlatformEntryKind.Main`) or returns its `RunAsync(app)` task (`PlatformEntryKind.Async`); FUJU0017 reports two
  registrations for one target and FUJU0018 one that cannot be used. FUJU0012 reports a platform whose assembly the
  project does not reference. `FujuGenerateEntryPoint=false` turns generation off for a project that has its own
  entry point.
- **`[Modifier]`** on the fixed-value form of a modifier (a static extension method of a partial static class that
  takes the node and returns it) emits two overloads in which the last parameter is a `Func<T>` or a `Signal<T>`.
  Each starts a binding through `PropertyBinding` (`src/Fuju/Generation/PropertyBinding.cs`) that calls the
  fixed-value form with every new value, through a static lambda unless earlier parameters must be captured, and
  carries the fixed-value form's documentation with a paragraph on the form. One file is generated per class and
  source file. `PropertyBinding` is public, so modifiers in any assembly can be generated.

### Migrating a hand-written modifier

1. Make the static class `partial` (every file that declares part of it).
2. Put `[Modifier]` on the fixed-value form. The value that can change must be the last parameter; parameters before
   it stay fixed in all three forms. A modifier with two values that change together (such as
   `Padding(horizontal, vertical)`) stays hand-written, or takes one value of a type that holds both.
3. Delete the hand-written `Func<T>` form (and a `Signal<T>` form, if any). Until it is deleted, FUJU0022 reports it
   and the generator leaves that form out, so the project compiles at every step.
4. Move any documentation that only the `Func<T>` form had onto the fixed-value form; the generated forms copy it.
5. Behaviours (`Clickable`), state styles (`Hover`) and modifiers without a value (`Clip`) are not `[Modifier]`
   methods.

A generated form re-applies the fixed-value form with all its arguments, so a fixed-value form that sets several
properties (`Border(width, color)`) sets all of them again on each change, where a hand-written tracked form would
set only the changing one. The setters ignore unchanged values, so the only difference is when another modifier
later changes one of those properties directly.

## Asynchronous work

Asynchronous code is a first-class part of the model: an application author never marshals work to the UI thread
by hand. Implemented in `src/Fuju/Async/`; the guide page is [Asynchronous work](../guide/async.md) and the tests
are in `tests/Fuju.Tests/Async/`.

- **An ordinary UI `await` resumes on the UI thread in its original scope.** `UIDispatcher` (`UIDispatcher.cs`) is a
  first-in, first-out queue on top of `IPlatform.Post`: a burst of continuations costs one platform post, and a drain
  runs only what was queued when it started, so continuations cannot starve input and frames. While a scope is
  current on the UI thread, its own synchronization context (`ScopeContext`) is installed (`Scope.Current`), so a
  continuation runs with its scope current and tracking off. Switching the context costs nothing when the scope does
  not change.
- **Scope disposal requests cancellation.** A `ScopeContext` keeps its originating dispatcher. Disposing a
  scope cancels its token and disposes its subscriptions. A continuation still runs with that scope current,
  even if it was queued before disposal. `Inbox` deliveries and resource debounce callbacks require a live
  scope. A stopped dispatcher drops its queue and rejects posts, including after another application starts.
- **Asynchronous event handlers.** `.Clickable(async () => ...)` and `Button("Save", async () => ...)` start the
  handler in the scope the node was built in, pass it that scope's token, disable the node while the task runs (a
  click that arrives anyway is ignored) and enable it again if the scope is still live. Failures are observed
  even after the node has gone (`AsyncHandler.cs`, `AsyncHandlerTests`).
- **Errors go to one place.** A failure of an asynchronous handler, of a consumed stream or of a cancellation
  callback is queued on the UI thread and handed to `App.OnUnhandledException`, whose default rethrows it from that
  work item, which ends the event loop and makes `App.Run` throw (`AsyncErrors.cs`). An
  `OperationCanceledException` from the work's own scope or command is not an error.
- **Background work** runs on the thread pool. For a UI caller `Background.Run` hands the result, cancellation
  or failure back to the UI thread, even after unmount. Overloads taking a token pass the scope's token to
  the worker. The worker itself must not touch UI state.
- **`Command`** (`Command.cs`) tracks `IsRunning`, `CanExecute` and `Error`. Each execution has a token linked
  to the starting scope and counts as running through the end of its action. A superseded execution cannot
  overwrite the latest error. Other failures set `Error` and stay out of `App.OnUnhandledException`.
- **Loading, failure and content are UI structure.** `Resource<T>` (`Resource.cs`, created with `Resource.Create`)
  reloads when its tracked inputs change, with optional debounce, and cancels the superseded load; only the latest
  load can change it. `UI.Await` (`AwaitNode.cs`) shows one subtree while it loads, one when it failed and one for
  its value, each in a scope of its own.
- **Data pushed from other threads** enters through `Inbox<T>` (`Inbox.cs`), whose `Send` may be called from any
  thread and whose handler runs on the UI thread in the inbox's scope, in send order, one work item per batch.
  `Inbox.Consume` consumes an `IAsyncEnumerable<T>` the same way.
- **Menu actions run in the scope of the code that attached the menu** (`MenuFlyoutItem` actions,
  `src/Fuju/Controls/Menu.cs`, `MenuBehaviour.OwnerScope`), so an action that awaits (a file picker from "Open…")
  resumes in that component after the menu has closed. **A file picker asked for from any other light-dismissed
  popup belongs to the window's scope**. The handler resumes even after light dismissal. A popup without
  light dismissal closes its picker with its scope (`src/Fuju/Desktop/FilePicker.cs`,
  `tests/Fuju.Tests/Desktop/PopupDialogTests.cs`).
- **The threading rule** is stated under "State tracking": state belongs to the UI thread, checked in Debug builds
  only.
- **Test seam.** `Background.PendingCount` counts operations started with `Background.Run` whose results the UI
  thread has not received, so that Fuju.Testing's `UITest.RunUntilIdle` can wait for them
  (`Background.Tracking.cs`). It counts only while the runtime switch `Fuju.Background.TrackPending` is on, which
  `src/Fuju.Testing/build/Fuju.Testing.props` turns on in test projects; every other project gets it off with
  `Trim="true"` (`src/Fuju/build/Fuju.targets`), so a published application contains no counting code.
- `IPlatform.Post` is plumbing for the above, not an application-facing API.

Consequences to keep in mind:

- As long as the event loop runs, methods can finish, run `finally` and dispose `using` resources after
  unmount. A callback registered on the scope's token runs at disposal itself.
- The continuation can address the original top-level window until it closes. A disposed scope has no
  node anchor, so it cannot discover the context of a new mount through the old node.
- An asynchronous handler owns its node's enabled state while it runs; combine conditions through a `Command` rather
  than a separate `.Enabled(...)` binding on the same node.
- The dispatcher is linked into every application, whether or not it awaits anything (`WindowHost.Open` acquires
  it). The first
  `Task` an application uses costs far more (see the constructs table in
  [`../architecture.md`](../architecture.md)), which is why `Dialog.Show` returns an awaitable of Fuju's own rather
  than a `Task`.

## Hot Reload

Hot Reload applies an edit of the source to the running application without restarting it, keeping component
instances and their state. It is implemented in `src/Fuju/HotReload/HotReload.cs` and `Component.Rebuild`; the guide
page [Hot Reload](../guide/hot-reload.md) states what survives an edit for authors.

- **It exists only where an edit can arrive.** Everything is behind `HotReload.IsSupported`, a feature switch bound
  to the runtime's `System.Reflection.Metadata.MetadataUpdater.IsSupported`. The SDK sets that switch to false, with
  trimming, in every configuration other than Debug, so in a published build the property is the constant false and
  the trimmer removes every guarded call, including the reflection that copies state (`HotReload.CopyState`, the
  only reflection in the core). Test: `HotReloadExistsOnlyWhereTheRuntimeSwitchAllowsIt`. Every new call into
  Hot Reload must sit behind `HotReload.IsSupported` for the same reason.
- **The path of an edit.** The runtime calls `HotReloadHandler.UpdateApplication` on a thread of its own; it records
  the edited types and posts a frame request through `IPlatform.Post` (connected by `App.Start`, which `App.Run`
  calls, through `HotReload.Attach`). The first window frame after that applies the update for every
  mounted component at step 3 of "One frame" (`HotReload.ApplyPending` is global), before the flush,
  so the rebuilt subtrees are laid out and painted by the same frame (`AnUpdateFromAnotherThreadIsAppliedInTheNextFrame`).
- **What is rebuilt.** Mounted components are tracked (`HotReload.OnComponentMounting`) only while an edit can
  arrive (`MetadataUpdater.IsSupported`, or `HotReload.ForceEnable` in tests). An update rebuilds every mounted
  component whose type, or a type nesting the edited type (an edited lambda is reported as its closure class), was
  edited; if no component type was edited (a static helper), every mounted component is rebuilt. A component whose
  ancestor rebuilds is rebuilt by that ancestor
  (`SimultaneousParentChildEditDeduplicatesNonComponentOrNullRebuildsAllAndNestedClosureMatchesOwner`). Rebuilding
  keeps the instance and its state and re-runs `Build()` (`EditingAParentMigratesChildStateByPosition`,
  `DynamicTests.HotReloadRebuildsTheBlockWithItsComponentAndMigratesState`).
- **Child state migrates by position.** Before a component rebuilds, its descendant components are listed by type in
  tree order; each new component of a listed type, as it mounts and before it builds, takes every instance field
  declared by its class and its bases below `Component` from the next old one of that type, except the fields of
  primary constructor parameters (inputs). Reordering same-typed siblings in an edit pairs them wrongly; components
  inside `List` items are created during layout, after the rebuild, and start afresh
  (`EditingAParentMigratesChildStateByPosition`). A `Dynamic` block inside an edited holder is created anew and its
  child components migrate the same way (`DynamicTests.HotReloadRebuildsTheBlockWithItsComponentAndMigratesState`).
- **The generators keep edits small:** an edit of a body leaves generated files untouched (see "Source
  generators"), so Hot Reload sees only the user's edit. FUJU0105 reports a state write in `Build()`, which every
  rebuild would repeat.
- **Verification.** The tests above use `HotReload.Simulate`, except `AnUpdateFromAnotherThreadIsAppliedInTheNextFrame`,
  which calls `HotReloadHandler.UpdateApplication` from another thread as the runtime does.
