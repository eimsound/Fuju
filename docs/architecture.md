# Architecture

This document and the files under [`architecture/`](architecture/) state the design that implementation work must follow. Where code and these documents disagree, fix one of them in the same change. The XML documentation of the contracts in `src/Fuju/Platform/`, `src/Fuju/Graphics/IRenderer.cs` and `src/Fuju/Typography/ITextSystem.cs` is their specification; these documents summarise it.

This file holds what every change must respect: the principles, the assemblies, how the repository builds, the coding rules with the table of constructs that bloat a Native AOT binary. The rest of the design is in seven files, listed in [Where each part of the design is described](#where-each-part-of-the-design-is-described). How to build and test on each system is in [the contributor's guide](contributing.md); the analyzers' diagnostics are in [diagnostics.md](diagnostics.md); the guide for application authors is [`guide/`](guide/README.md) and the generated API reference [`reference/`](reference/README.md).

## Principles

1. **Native AOT first.** Everything ships as Native AOT. No reflection, no runtime code generation, no members resolved by name at run time. Trim and AOT analyzer warnings are errors. Development runs on the JIT runtime so that Hot Reload works; the same code must behave identically in both.
2. **No waste, judged by attribution.** There is no size target. The rule is that nothing unused is linked in, and that for any build we can say which component each part of the binary comes from and why it is needed. An application pays only for what it uses: no global registries, no style engine that roots every theme, no package that drags in every platform.
3. **Speed over size** wherever the two trade off (`OptimizationPreference=Speed` in `Directory.Build.props`). Release publishes take every option that buys run-time speed with build time, however slow that makes them; development builds and Hot Reload stay fast. On x64 (win-x64, linux-x64) release builds require AVX2: the managed code and the native library are compiled for x86-64-v3 (`src/Fuju/build/Fuju.ReleaseOptimisation.props`, `native/build.sh`), and the executable does not start on a processor without it (a windowed Windows program shows a message box saying so).
4. **Only the latest OS releases are guaranteed.** Tests run on the current major release of each system. No second code path is ever written for an older release.
5. **Dependencies are chosen one by one.** Latest stable releases only. Long-established "old guard" libraries are avoided. Whatever the .NET base class library can do is not done with a third-party package. The core has no managed third-party dependencies.
6. **English everywhere** in the repository: identifiers, comments, documentation, commit messages, issues.

## Layers and assemblies

| Assembly | Contents | May depend on |
|---|---|---|
| `Fuju` | State tracking, nodes and components, layout, input routing and focus, styling, themes, designs and animation, the controls every design needs (menus, flyouts, tooltips, text fields, links, images, scroll bars, tables, trees, grid views, split panels) with the core's plain look, text layout and editing, the scene, paint and the atlases, vector paths, images and SVG, the semantic tree, the Unicode algorithms and the glyph rasteriser, the asynchronous model, and the contracts below | the BCL; the native library for SVG (resvg) and accessibility (AccessKit) |
| `Fuju.Apple` | macOS windowing and input, the Metal renderer, Core Text, ImageIO | `Fuju`, system frameworks |
| `Fuju.Windows` | Win32 windowing and input, the Direct3D 11 renderer, DirectWrite, WIC | `Fuju`, system libraries |
| `Fuju.Linux` | Wayland and X11 windowing and input, the wgpu renderer (`Fuju.Wgpu.WgpuRenderer`), the text system (fontconfig, HarfRust, the core's rasteriser), image decoding, a D-Bus client, the desktop portal (appearance, file pickers), notifications, tray icons (StatusNotifierItem), IBus, AT-SPI through AccessKit | `Fuju`, system libraries opened at run time, the native library (`native/`) |
| `Fuju.Fluent` | Fluent Design 2: the Fluent tokens with WinUI's values, `FluentDesign` (the Fluent look of what the core draws) and the Fluent controls; the usings and the design's installation before `Main` for an application that references it (`build/Fuju.Fluent.targets`). `Fuju.Sdk` references it unless `FujuFluent` is false | `Fuju` |
| `Fuju.Icons.Fluent` | Microsoft's Fluent UI System Icons as `VectorPath`s, generated (`tools/icons/fluent-icons.cs`); an application keeps only the icons it reads | `Fuju` |
| `Fuju.Testing` | The testing library for applications: `UITest`, the test platform, the software renderer, the test text system; public API of the core only | `Fuju` |
| `Fuju.Sdk`, `Fuju.Templates`, `Fuju.Native.<rid>` | The project SDK that selects the platform package, the `dotnet new fuju` template, the native library per target (see [delivery](architecture/delivery.md)) | none at run time |
| `Fuju.Generators` | The source generators and analyzers; runs only inside the compiler (see "Source generators") | Roslyn |

`Fuju` contains no platform code and no `#if` on the operating system. A platform assembly implements three contracts defined in `Fuju`:

- `Fuju.Platform.IPlatform` / `IPlatformWindow` / `IWindowEvents` (`src/Fuju/Platform/IPlatform.cs` and the files beside it) — windows, the event loop, input, the clipboard and the system appearance.
- `Fuju.Graphics.IRenderer` (`src/Fuju/Graphics/IRenderer.cs`) — drawing a `Scene` and managing textures. A window that delegates drawing to the host instead of GPU shaders returns an `IPlatformWindow.PaintSink` (`Fuju.Graphics.IPaintSink`, `src/Fuju/Graphics/IPaintSink.cs`) and has no renderer (its `Renderer` throws `NotSupportedException`), and can optionally implement `Fuju.Platform.IPlatformNativeTextFields` (`src/Fuju/Platform/NativeTextFields.cs`).
- `Fuju.Typography.ITextSystem` (`src/Fuju/Typography/ITextSystem.cs`) — font matching, shaping, glyph rasterisation.

The XML documentation of these files is the specification of the contracts; this document summarises it and does not replace it. A platform package built outside this repository implements these contracts without changes to `Fuju`: it registers its `[Main]` target with `[assembly: PlatformEntry]` (`src/Fuju/Platform/PlatformEntry.cs`), is selected by applications via `FujuPlatformPackage` and `FujuPlatformPackageVersion` in `Fuju.Sdk`, and can set `FujuSceneRendering=false` to trim away `Scene` rendering when every window uses an `IPaintSink`.

The namespace of the text contracts is `Fuju.Typography`, not `Fuju.Text`: a namespace called `Text` would hide the `UI.Text(...)` factory from code inside any `Fuju.*` namespace. Platform assemblies follow (`Fuju.Apple.Typography`, `Fuju.Windows.Typography`). `using static Fuju.UI;` works at the top of a file in any namespace.

Platform APIs are called directly through hand-written bindings: function pointers, blittable structs and, for COM, vtable structs. No binding packages. System libraries count as part of the platform, not as dependencies. Native dependencies written in Rust are built into one static library in `native/` (see [The native library](architecture/platforms.md#the-native-library)).

Graphics backends: Metal on macOS and Direct3D 11 on Windows, both hand-written, and wgpu (wgpu-native from the native library) on Linux. The platforms being finished are the three desktop systems. The web and the mobile platforms are deferred, but the contracts must not block them later: nothing new may deepen the assumptions the web cannot meet: that start-up is synchronous and windows can be created before the platform is ready, that `App.Run` may block, that there is a background thread that can wait for the UI thread, that every window is a separate system window with a close button, that files and system fonts can be read directly, or that textures are never lost (the clipboard is asynchronous for this reason). Today's `App.Run` blocks and `IRenderer` has no notice of lost textures. [Constraints the contracts must not deepen](architecture/platforms.md#constraints-the-contracts-must-not-deepen) lists them in full. The entry-point generator already knows the deferred platforms' types (`src/Fuju.Generators/EntryPoint/PlatformTargets.cs`), so `[Main]` reports FUJU0012 for every platform whose assembly does not exist.

### Building

- `Fuju.slnx` is the macOS solution: the core, `Fuju.Apple`, the generators, the icons, the testing library, the SDK, template and native packages, the samples and every test project except `Fuju.Windows.Tests` and `Fuju.Linux.Tests`. `Fuju.Apple` compiles its Metal shaders at build time (`src/Fuju.Apple/Metal/Shaders.targets`) and can only be built on macOS with Xcode and its Metal toolchain installed (`xcodebuild -downloadComponent MetalToolchain`); the build stops with that instruction otherwise.
- `Fuju.Linux.slnx` is the Linux solution: the core, `Fuju.Linux`, the generators, `Fuju.Tests`, `Fuju.Generators.Tests`, `Fuju.Linux.Tests`, the samples, the native tests and the packaging projects. `Fuju.Linux` embeds its WGSL as source (`src/Fuju.Linux/Wgpu/Shaders.targets`) and links the native library (`native/build/Fuju.Native.targets`, imported by `src/Fuju.Linux/build/Fuju.Linux.targets`), which must have been built for the target first (`sh native/build.sh <triple>`; the build stops with that instruction otherwise).
- `Fuju.Windows.slnx` is the Windows solution: the core, `Fuju.Windows`, the generators, `Fuju.Tests`, `Fuju.Generators.Tests` and `Fuju.Windows.Tests`. It contains nothing that needs macOS. `Fuju.Windows` compiles its HLSL with the Windows SDK's `fxc` at build time (`src/Fuju.Windows/Direct3D/Shaders.targets`) and can only be built on Windows.
- An application in this repository imports `src/Fuju.Platform.targets`, which references the platform assembly of the system the build targets, by the same rule the entry-point generator uses: `FujuPlatform` if set, else the runtime identifier (`linux-*` except `linux-bionic`, which is Android, selects `Fuju.Linux`), else the operating system that builds. Any other platform is a build error. An application outside the repository gets the same rule from `Fuju.Sdk` (`src/Fuju.Sdk/Sdk/Fuju.Platform.Selection.targets`, shared with `src/Fuju.Platform.targets`; see [Fuju.Sdk and platform selection](architecture/delivery.md#fujusdk-and-platform-selection)).
- Every Fuju application's `OutputType` is `WinExe`: a GUI-subsystem executable on Windows without a console, the same as `Exe` elsewhere. The samples follow it; the test harnesses are `Exe`.

## Where each part of the design is described

| Section | File |
|---|---|
| One frame | [architecture/ui-model.md](architecture/ui-model.md#one-frame) |
| State tracking | [architecture/ui-model.md](architecture/ui-model.md#state-tracking) |
| Nodes (factories, modifiers, `Show`, `For`, `Dynamic`, components, enter and exit, behaviours, and the rule that a node property may not share a name with a modifier) | [architecture/ui-model.md](architecture/ui-model.md#nodes) |
| Source generators; Migrating a hand-written modifier | [architecture/ui-model.md](architecture/ui-model.md#source-generators) |
| Asynchronous work | [architecture/ui-model.md](architecture/ui-model.md#asynchronous-work) |
| Hot Reload | [architecture/ui-model.md](architecture/ui-model.md#hot-reload) |
| Layout (The protocol; Invalidation and relayout boundaries; Direction; Sizing limits; Row, Column and Stack; Grid; Wrap; ScrollView; The lazy List; The hierarchy list) | [architecture/layout-and-input.md](architecture/layout-and-input.md#layout) |
| Input routing and focus; Selection in tables and trees | [architecture/layout-and-input.md](architecture/layout-and-input.md#input-routing-and-focus) |
| Accessibility (the semantic tree) | [architecture/layout-and-input.md](architecture/layout-and-input.md#accessibility) |
| Styling, themes and animation (Styles; Themes and tokens; Animation) | [architecture/styling.md](architecture/styling.md#styling-themes-and-animation) |
| Controls (How controls are built; Control tokens; Adding a control; Design values and their sources) | [architecture/styling.md](architecture/styling.md#controls) |
| Text (The text system contract; Paragraph layout; Rich text and links; Selection; Text effects; Text editing; Unicode algorithms; The glyph rasteriser; The text stack of each system) | [architecture/text.md](architecture/text.md) |
| Scene | [architecture/graphics.md](architecture/graphics.md#scene) |
| Painting and retained paint | [architecture/graphics.md](architecture/graphics.md#painting-and-retained-paint) |
| Textures, atlases and images | [architecture/graphics.md](architecture/graphics.md#textures-atlases-and-images) |
| Vector paths and icons | [architecture/graphics.md](architecture/graphics.md#vector-paths-and-icons) |
| Renderers; The software renderer; Adding a renderer primitive | [architecture/graphics.md](architecture/graphics.md#renderers) |
| The platform contract (Input; Optional members; Windows and window features; Popups; Materials and backdrops; File pickers and drag and drop; The system appearance and its settings; Accessibility adapters) | [architecture/platforms.md](architecture/platforms.md#the-platform-contract) |
| Apple platform bindings | [architecture/platforms.md](architecture/platforms.md#apple-platform-bindings) |
| Windows platform bindings | [architecture/platforms.md](architecture/platforms.md#windows-platform-bindings) |
| Linux platform bindings | [architecture/platforms.md](architecture/platforms.md#linux-platform-bindings) |
| The native library | [architecture/platforms.md](architecture/platforms.md#the-native-library) |
| Packages and Fuju.Sdk; The template; The packaging command; Release optimisation; Fuju.Testing's design; Licence and notices | [architecture/delivery.md](architecture/delivery.md) |

## Coding rules

[Rules checked by tools and rules that are not](contributing.md#rules-checked-by-tools-and-rules-that-are-not) in the contributor's guide says how each rule below is enforced.

- One target framework (`net11.0`, `Directory.Build.props`), no package beyond those already referenced, no reflection; everything trim- and AOT-safe. Warnings are errors, the FUJU analyzers' included (`docs/diagnostics.md`).
- File-scoped namespaces; `internal` unless a type is part of the public API; XML documentation on everything public.
- No LINQ, no `string.Format`-style formatting and no allocation in per-frame paths. Idle, hover, animation and scrolling frames allocate nothing; a frame that changes a text allocates the new string and its shaped line. Every such guarantee has an allocation test, and an allocation test warms every call site before it measures (a whole cycle of any motion it drives; see [Renderers](architecture/graphics.md#renderers)).
- An application that does not use a feature must not pay for it: no global registries, no static constructor that roots every control or theme.
- Anything that changes what is painted invalidates exactly the right node and is tested against a full repaint (see [Painting and retained paint](architecture/graphics.md#painting-and-retained-paint)). Anything that changes pixels without changing the scene (texture contents) reports it to the window's damage tracker, and a renderer that draws only the damage is tested against drawing everything (see [Damage](architecture/graphics.md#damage-drawing-only-what-changed)). Anything added to layout works mirrored and is tested in right-to-left layout.
- No `[DllImport]` that binds lazily: system functions are either listed for direct binding or resolved once and called through function pointers. Lazy binding pulls reflection code into the binary.
- **Value types are plain `readonly struct`s, not record structs**, with hand-written `IEquatable<T>`, `Equals`, `GetHashCode` and `==`/`!=`, and no `ToString` override. A record struct's generated `ToString` and `PrintMembers` are kept for every boxed instance whether or not anything calls them, and they format every member (floats, enums). Constructor parameters keep the property names, so named arguments and `with` work as they did.
- Keep generic code over value types small; put shared logic in non-generic helpers.
- Native struct layouts, COM vtable slots and function signatures are written by hand from the system headers. Few are checked by a test: the Objective-C selectors listed in `Fuju.Apple.Tests`' `*SignatureTests`, against the runtime's type encodings; the Wayland protocol tables, against wayland-scanner's (`ProtocolTableTests`); the AccessKit structs and some of its enum values, against `accesskit.h` (`AccessKitTests.TheBindingsMatchTheHeader`); and the shader structs (each renderer's `LayoutTests`). The rest (Win32, COM, DirectWrite, Core Text, ImageIO, X11, libc, HarfRust and wgpu) is checked by reviewers against the headers.
- Tests are MSTest and must pass both on the JIT runtime (`dotnet test`) and inside a Native AOT executable (`dotnet publish` the test project, then run it). CI runs the core's tests (`tests/Fuju.Tests`) as a Native AOT executable on every system and under the JIT on Linux and Windows, and the other test projects under the JIT only. The tests verify rendering numerically from read-back pixels, never by eye (how a renderer's result looks is judged once, by looking, when the renderer or the primitive is written): each renderer's tests read back what it drew and check the pixels against the values the scene must produce, exactly or within a stated range, and the Direct3D 11 and wgpu device-loss tests check that a renderer draws the same pixels again on a new device; no test compares one renderer's pixels (or one wgpu back end's) with another's or with a reference image. Windows a test opens are small, brief, closed, and do not take the focus.

### Constructs that pull large runtime components into a binary

These are the constructs found so far that make a Native AOT executable carry large parts of the base library it does not use. Most of them come down to three mechanisms: something boxes an enum, which keeps `Enum`'s formatting and the reflection metadata it reads; something boxes a `TimeSpan` or `DateTime`, which keeps their culture-aware formatting and the calendars; or a delegate's `Invoke`, which Native AOT always keeps reflectable, takes a shared generic type that needs the run-time type builder.

| Construct | Instead | Analyzer |
|---|---|---|
| Range slicing of an array, `values[a..b]` (`RuntimeHelpers.GetSubArray`) | `Array.Copy` or `AsSpan(a, b - a)`; slicing a span is free | FUJU0201 |
| A record struct as a value type: its generated `ToString`/`PrintMembers` are kept for every boxed instance, and formatting an enum member keeps `Enum` formatting and reflection metadata | Plain `readonly struct` with hand-written equality (see the rule above) | FUJU0200 |
| An array of an enum type, or a span of one over stack or native memory (`stackalloc`): the runtime's field and array helpers box the enum | Store the underlying type (`byte[]`, `ushort[]`) and cast at the use (`Win32Window.cs`, `Win32Window.Input.cs`); APIs take and return bytes or views of static tables (`LineBreaker.GetOpportunities`, `OutlineRasterizer.Append`, `UnicodeProperties.GetScriptExtensions`) | None |
| A `TimeSpan` field in a struct kept in an array: ILC's field helper for the struct boxes the `TimeSpan`, which keeps its formatting, the calendar and `DateTimeFormat` code and, through a boxed calendar enum, all of `Enum`'s formatting and reflection | Store ticks as a `long` (`Motion._ticks` in `src/Fuju/Animation/Easing.cs`) | None |
| `IReadOnlyList<string>` read over a `string[]` | Read the array where the code runs (`FontFamily.NameArray` in `src/Fuju/Theming/Values.cs`); expose the interface only as a public view | None |
| A cast to, or calls through, a covariant interface: `IReadOnlyList<T>`, `IReadOnlyCollection<T>`. The cast keeps the interfaces' type data for every list and array type | Test for `T[]`, `List<T>` and `StateList<T>`; keep `List<T>` internally | None |
| `Math.Round(x, MidpointRounding)`: it validates the enum and formats its name on failure | `Math.Round(x)` (already to-even) or explicit arithmetic | None |
| A `[DllImport]` or `[LibraryImport]` that binds lazily (the library is not listed for direct binding): it keeps the runtime's library loading and reflection | List the library as a `DirectPInvoke` item in the assembly's `build/*.targets`, or resolve the function once (`dlopen`/`dlsym`, `LoadLibraryExW`/`GetProcAddress`) and call it through a function pointer | FUJU0202 |
| `Array.Sort(keys, items)` over value types | A purpose-built sort over a key array (`Scene`'s `KeySort`) | None |
| A delegate whose `Invoke` takes or returns a `ValueTuple` holding a reference type: a lambda for `List<(Node, int)>.Sort`, `string.Create(n, (this, start), …)`, `List<(…)>.RemoveAll`. Over the shared tuple the reflectable `Invoke` needs a type loader template, whose `EqualityComparer<T1>` keeps the run-time type builder and `Enum` formatting | A named struct, separate arrays or a loop; tuples of value types only, `KeyValuePair` and generic structs of one's own cost nothing | FUJU0203 |
| Calling `SynchronizationContext.Post` on the base class, which queues a `(SendOrPostCallback, object)` tuple to the thread pool | Fuju's dispatcher contexts override `Post` (`UIContext` and `ScopeContext` in `src/Fuju/Async/UIDispatcher.cs`) | None (the tuple delegate is created in the base library) |
| A delegate whose `Invoke` takes or returns an enum, a `TimeSpan`, a `DateTime` or a `DateTimeOffset` (`Func<CursorShape>`, `Action<NodeStyle, ThemeVariant>`): the reflectable `Invoke` boxes it | Pass the underlying integer, ticks or a `bool`; for a public API, a form that takes a condition (`Cursor(Func<bool>, CursorShape, CursorShape)`). The first boxed enum is paid once per application, and an application that awaits a task already pays it (next rows) | FUJU0205, for delegates written in source; not for the forms `[Modifier]` generates (generated code is not analysed); `Cursor(Func<CursorShape>)` is suppressed |
| An enum compared through `EqualityComparer<TEnum>.Default`: `Observable.Set` on an enum field, a `Dictionary` or `HashSet` keyed by an enum, `List<TEnum>.Contains`, `Signal<TEnum>`. The comparer is an `EnumEqualityComparer`, which keeps the boxed enum | Store the underlying type in the field and cast at the use (`PopupNode._side` in `src/Fuju/Hosting/Popup.cs`, `ImageNode`); the `[State]` generator compares enums with `!=` | FUJU0204 |
| Hashing, formatting or boxing an enum (`HashCode.Combine(kind)`, `kind.GetHashCode()`, `$"{kind}"`, `object o = kind`) | Hash and compare the underlying integer | FUJU0204 |
| `ArgumentOutOfRangeException.ThrowIf…` over a `TimeSpan` (or any type that is not a primitive number), which boxes it for the message | A comparison and `throw` | FUJU0206 |
| `double.Parse` / `float.Parse` | Hand-written parsing (`src/Fuju/Graphics/PathData.cs`, `src/Fuju.Linux/X11/X11Display.cs`) | None |
| A `TaskCompletionSource<TEnum>`: the enum becomes reflectable inside the task | A struct result type (`ContentDialogResult`) | None |
| A `CancellationTokenSource` whose callbacks run: CoreLib's `Interlocked.Exchange<States>` makes its enum reflection-visible, hence 32.5 KB of `Enum` formatting | None in Fuju; paid once by any application that cancels, and an async handler already does | None (inside the base library) |
| The first `Task` (an async handler, an image, a file dialog): its completion queues to the thread pool when a continuation cannot run inline, which keeps the thread pool, `ExecutionContext`, `AggregateException` and the `CancellationTokenSource` enum | None within the async model; shared by every later async feature. `Dialog.Show` returns its own awaitable rather than a `Task` | None |
| `HttpClient` | The system's own client (not yet a platform contract) | None |
| Any `float[]`, or any array of a struct with `float` fields: ILC generates a field or array helper that boxes `float`, which keeps float formatting | Not avoidable from our side, and paid once: every program that renders already has it through `Scene`. | None (unavoidable) |

Two constructs cost allocations rather than size:

| Construct | Cost | Instead |
|---|---|---|
| A `ReadOnlySpan<T>` over static data (`static ReadOnlySpan<ushort> Table => [...]`) with `T` wider than a byte | Compiles to `RuntimeHelpers.CreateSpan`, which the unoptimised JIT (Debug builds, Hot Reload) calls instead of expanding: 72 bytes allocated on every access; optimised code expands the call | Store the data as `ReadOnlySpan<byte>` and read it with `PackedData` (`src/Fuju/Typography/Unicode/PackedData.cs`), at least for data read per frame or per event |
| Thousands of static members on one class read through `field ??=` (an icon set): reading one runs the class's static constructor, which allocates statics for all of them | Start-up allocation 189 KB instead of 21.6 KB for an application reading one of 21,847 icons | One private holder class per member, as the generated `FluentIcons` in `src/Fuju.Icons.Fluent/Generated` does |
