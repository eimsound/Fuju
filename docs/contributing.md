# Contributing to Fuju

This page is for someone about to change Fuju itself. It covers what each system needs, how to build and test
on macOS, Windows and Linux, how to add a control or a renderer primitive,
the commit style, and which of the project's rules a tool checks and which only reviewers do. The design every change
must follow is the [architecture document](architecture.md). The diagnostics of the analyzers are in
[diagnostics.md](diagnostics.md).

Contributions are accepted under the Apache License 2.0. As section 5 of the licence says, anything you submit for
inclusion is licensed under its terms, without additional terms or conditions. Source files carry no licence header;
the licence covers the whole repository.

Three GitHub Actions workflows build, verify and release Fuju, and they are how it is built: what runs there is what
counts. `.github/workflows/build.yml` runs on every push to `main` and every pull request, on GitHub-hosted runners. A
pull request's newer push cancels its older run; on `main` a run always finishes, and of the pushes made meanwhile only
the newest waits to run after it. The native library is built once per target and run: a first job works out its key
from the files it is built from and looks each target up in the cache, a job per target the cache lacks builds it and
runs its smoke test (`native/tests/run.sh`; for `aarch64-apple-ios-sim` it only links), and the jobs below only
take it (`.github/actions/native`). Each of them starts from the build output of the last run on `main` (only what
changed is compiled again, `.github/actions/build-cache`):

- **Linux** (x64 and arm64, in a Fedora container) and **Windows** (x64), each in two jobs: one builds the system's
  solution and runs the core's tests under the JIT, the platform's tests and the solution's other test projects; the
  other runs the core's tests as a Native AOT executable and the system's delivery check. On Linux x64 the core's tests
  run a second time with culture data on, under a German locale (`LANG=de_DE.UTF-8`,
  `FUJU_TESTS_EXPECTED_CULTURE=de-DE`).

- **macOS** (Apple silicon), in two jobs: the solution's tests under the JIT except the core's, which run as a Native
  AOT executable; and the delivery check. Its build runs the analyzers only in `Fuju.Apple` and its tests
  (`FujuAnalyzersOnly`, `Directory.Build.targets`); the Linux and Windows jobs run them on the rest.

- **iOS**: the system's solution is built and the delivery check run, whose three applications (Debug and Native AOT
  for the Simulator, Native AOT for a device) are built in three jobs (`FUJU_E2E_IOS_APP`) and checked without
  launching them. No push boots a simulator.

- **Android**: the system's solution is built and the delivery check run, with both native libraries (`android-arm64`
  and `android-x64`). The job also packs `Fuju.Icons.Fluent`, the one package no delivery check packs, so that CI
  packs every package a release does.

- **The web** (`browser-wasm`): `Fuju.Web` is built and `Fuju.Web.Tests` run in one job; the delivery check runs with
  the Chromium of Playwright, through uv, in two more, one per part (`FUJU_E2E_WEB_PART`: the application, and the
  accessibility probe).

`.github/workflows/ios-simulator.yml` runs what boots an iOS simulator, which no push waits for: the native library's
smoke test in a simulator, and the delivery check's Native AOT application launched in one (`FUJU_E2E_IOS_LAUNCH=1`).
It runs on `main` when the native library or the iOS platform changes (`native/`, `src/Fuju.iOS/` and the sources it
compiles from `src/Fuju.Apple/` and `src/Shared/Input/`, the `fuju-mobile` template, `e2e-ios.sh`), after that
commit's `build.yml` run has finished, and by hand; it gates neither `build.yml` nor a release. So a push does not
show that the iOS Simulator library runs or that an iOS application starts: that run of `ios-simulator.yml` does.

`.github/workflows/release.yml`, started by a version tag of a commit CI passed (or by hand, to pack and check without
publishing), packs every package on the system that can build it, checks the set, and publishes it to nuget.org
through trusted publishing, only from a commit on `main` that `build.yml` passed (see "Releasing"). To run the same
steps on your own machine, read the job for your system and run its steps; the sections below describe them. There
are no git hooks.

`.github/workflows/upstream.yml` builds nothing. Every Monday (and by hand) it runs `native/upstream.sh`, which reports
how the native sources `native/fetch.sh` pins stand against their upstream: the releases after each pin, whether each
patch applies to the newest, and which patch changes can go. It keeps one issue open with the report while something
needs a person, closes it when nothing does, and fails when it cannot check (`native/patches/README.md`, "Upstream").

## Prerequisites

### macOS

- **System.** macOS 27 on Apple silicon. Only the current release of each system is supported.
- **.NET.** The .NET 11 SDK: `global.json` pins 11.0.100 with `latestFeature` roll-forward and the
  Microsoft.Testing.Platform runner, which is why tests run with `dotnet test --project <path>`.
- **Xcode with its Metal toolchain**, for `Fuju.Apple`: `xcodebuild -downloadComponent MetalToolchain` (see "The Metal
  toolchain" below).
- **Rust through rustup**, for the native library. `native/rust-toolchain.toml` pins the release (1.100.1) and lists
  the targets. `native/build.sh` stops with the `rustup target add` command when a target is missing.
- **A path without a symbolic link.** Build from the real path (`/private/tmp/x`, not `/tmp/x`; `cd "$(pwd -P)"`):
  through a link MSBuild resolves a solution's relative project references to the real path, finds them nowhere in
  the solution, and builds each referenced project a second time at once, which fails on files both builds write.

### Windows

A Windows 11 machine with:
- the .NET 11 SDK;
- the Visual Studio C++ build tools (found with `vswhere`; MSVC compiles the instruction-set message,
  and Native AOT links with it);
- the Windows SDK 10.0.26100 (`fxc` compiles the HLSL at build time).

### iOS, Android and the web

- **iOS** (on macOS): the `ios` workload (`dotnet workload install ios`), Xcode with an iOS Simulator runtime, and the
  Rust targets `aarch64-apple-ios` and `aarch64-apple-ios-sim`.
- **Android** (on macOS or Linux): the `android` workload (`dotnet workload install android`), the Android SDK with
  the NDK and an emulator or a device (`ANDROID_HOME`), and the Rust targets `aarch64-linux-android` (and
  `x86_64-linux-android` for an x64 emulator).
- **The web** (on any of the three): the `wasm-tools` workload (`dotnet workload install wasm-tools`), the Rust target
  `wasm32-unknown-emscripten`, and `llvm-ar` (from LLVM, or from the workload's Emscripten pack). The delivery
  script's browser steps need uv and Playwright's Chromium (see "Packaging and the end-to-end scripts").

## Building

### The solutions

Each solution contains only what can be built on its system:

| Solution | Where | Contents |
|---|---|---|
| `Fuju.slnx` | macOS | The core, `Fuju.Fluent`, `Fuju.Apple`, the generators, `Fuju.Testing`, `Fuju.Icons.Fluent`, `Fuju.Sdk`, `Fuju.Templates`, `Fuju.Native`, `Fuju.Web`, the Gallery, and every test project that runs on macOS (`Fuju.Apple.Tests` and `Fuju.Web.Tests` among them) |
| `Fuju.Windows.slnx` | Windows | The core, `Fuju.Windows`, the same shared projects (`Fuju.Web` among them), the Gallery and tests, `Fuju.Windows.Tests`. Nothing in it needs macOS |
| `Fuju.Linux.slnx` | Linux | The core, `Fuju.Linux`, the same shared projects, the Gallery, `Fuju.Linux.Tests`, `Fuju.Native.Tests`, and `Fuju.Web` with its tests (`Fuju.Web.Tests`, which need no browser) |
| `Fuju.iOS.slnx` | macOS | The core, `Fuju.Fluent`, the generators, `Fuju.iOS` and `Fuju.Native` |
| `Fuju.Android.slnx` | macOS or Linux | The core, `Fuju.Fluent`, the generators, `Fuju.Android` and `Fuju.Native` |

All build output goes to `artifacts/` (`UseArtifactsOutput`). Published executables land in
`artifacts/publish/<project>/release_<rid>/`.

### The native library

Fuju's Rust dependencies are built into one static library per target by `native/build.sh` (`native/README.md`
documents the components, the pinned sources and the build profile). `native/out/` is not tracked by git, so **a fresh
checkout has none**.

- **What needs it.** Every project that imports a platform's build file (the samples, the platform test suites) stops with the build command when the library is missing. On macOS and Windows that holds
  while accessibility is on, which is the default (`FujuNativeRequired`, set in `src/Fuju/build/Fuju.targets`); on
  Linux and Android always, and on the web unless `FujuNativeEnabled` is `false` (`Fuju.Android.targets`,
  `Fuju.Web.targets`). `tests/Fuju.Tests` does not need it.
- **Building it.** Build the library for each target you need:

```sh
sh native/build.sh aarch64-apple-darwin          # macOS; result in native/out/aarch64-apple-darwin/
sh native/build.sh aarch64-unknown-linux-gnu     # Linux arm64
sh native/build.sh x86_64-unknown-linux-gnu      # Linux x64
sh native/build.sh x86_64-pc-windows-msvc        # Windows
sh native/build.sh aarch64-apple-ios-sim         # the iOS Simulator (aarch64-apple-ios for a device)
sh native/build.sh aarch64-linux-android         # Android arm64 (x86_64-linux-android for an x64 emulator)
sh native/build.sh wasm32-unknown-emscripten     # the web
sh native/tests/run.sh aarch64-apple-darwin      # link a C program against it and call every component
```

- **The `-notext` variant** (SVG without `<text>`, used with `FujuSvgText=false`) is a second build:
  `sh native/build.sh <target> notext`, into `native/out/variants/<target>-notext/`. The build error names the command for the target that is missing.
- **The x64 baseline.** Both x64 targets are compiled for x86-64-v3 (AVX2). Packing `Fuju.Native.win-x64` or
  `Fuju.Native.linux-x64` refuses a library whose manifest does not say so; rebuild an older copy.

### The Gallery on a phone

The Gallery builds for iOS and Android with a property; `-t:Run` installs and starts it. On iOS `Run` does not build
the app first, so the command names `Build` too; on Android `Run` builds:

```sh
dotnet build samples/Gallery/Gallery -t:Build,Run -p:GalleryIos=true  # the booted iOS Simulator
dotnet build samples/Gallery/Gallery -t:Run -p:GalleryAndroid=true    # the connected device or emulator
dotnet build samples/Gallery/Gallery -c Release -p:GalleryIos=true -p:_IsPublishing=true   # Native AOT, for the Simulator
```

A Release build for Android is Native AOT already. The touch, keyboard and popup behaviour that unit tests cannot see
(the on-screen keyboard, the input method, the system's back gesture) is checked there by hand.

### The Metal toolchain

`Fuju.Apple` compiles its Metal shaders at build time (`src/Fuju.Apple/Metal/Shaders.targets`). It builds only on
macOS with Xcode selected (`xcode-select`) and the Metal Toolchain component installed. The build checks for `metal`
and `metallib` and stops with this instruction if either is missing:

```sh
xcodebuild -downloadComponent MetalToolchain
```

## Testing

Keep one regression test for each behaviour, where the code responsible for it lives. For example, cover focus
traversal in the focus tests. A control with its own arrow-key navigation needs a test for that navigation.
Before adding a test, name a change elsewhere in Fuju that would break the behaviour and check whether an existing
test would catch it. When a feature goes away, remove its tests. CI fails if any test is skipped.

Tests are MSTest. Every test project except the generators' runs both under the JIT (`dotnet test`) and inside a
Native AOT executable, which is the form that ships. A change is not tested until both pass on every system it
touches. CI runs the core's tests (`tests/Fuju.Tests`) as a Native AOT executable on macOS, Windows and Linux and
under the JIT on Linux and Windows (on Linux x64 also under a German locale), and the other test projects under the
JIT only.

### On macOS

```sh
dotnet test --solution Fuju.slnx                      # every test project, several at once: under a minute
dotnet test --project tests/Fuju.Apple.Tests          # one project (this one opens small windows that do not take the focus)
dotnet run --project samples/Gallery/Gallery
dotnet publish samples/Gallery/Gallery -c Release -r osx-arm64
```

`tests/Fuju.Native.Tests` needs `native/out/aarch64-apple-darwin`; `tests/Fuju.Docs.Tests` is described under "The
documentation examples".

The Native AOT test executable is the same project, published and then run:

```sh
dotnet publish tests/Fuju.Tests -c Release -r osx-arm64
artifacts/publish/Fuju.Tests/release_osx-arm64/Fuju.Tests
artifacts/publish/Fuju.Tests/release_osx-arm64/Fuju.Tests --filter "FullyQualifiedName~DirectionTests"
```

**Run it from inside the repository**, where the publish put it; do not copy it elsewhere:
- `Fuju.Tests` reads its data (the Unicode conformance files and the PNG corpora) from `data/` next to the executable,
  which the publish copies there.
- Other suites find the repository by walking up from the executable: the documentation examples to the directory
  that holds `docs/guide` and `tests/Fuju.Docs.Tests`, the packaging tests and `Fuju.Web.Tests` to `Fuju.slnx`.

### On Windows

On Windows, with the prerequisites above, the solution is `Fuju.Windows.slnx`:

```sh
dotnet test --solution Fuju.Windows.slnx
dotnet publish samples/Gallery/Gallery -c Release -r win-x64
```

### On Linux

The solution is `Fuju.Linux.slnx`. The native library must have been built for the target first (see "The native
library").

- **What a published executable needs.** The glibc it was published with, or later, and the system's Wayland or X11 libraries, which it
  opens at run time. `FUJU_LINUX_BACKEND=wayland|x11` forces the window system.

### Allocation tests

A test that something allocates nothing once warm (a steady frame, an event, a renderer's frame, a shaping call)
measures with `Fuju.Testing`'s `Allocations`, in every test project, the platforms' included:

```csharp
Allocations.AssertNone(16, i => Frame(i % 2), "frames of the fade");
```

- **The step runs twice**, with indices 0 to `steps - 1`: once to warm up, then measured. The warm-up pays for every
  first call the measured steps make (buffers that grow, caches, and under Native AOT the dispatch cache an interface
  call site allocates on its first call), so write no warm-up loop of your own; let the index cover each state the
  step alternates between. A test that counts what its step does counts it twice.
- **Assert zero, or a bound with `Allocations.Measure`.** A failure names each step that allocated and its bytes.
  Do not divide by the number of steps or take the lowest of several runs: either hides an allocation.
- **Never read `GC.GetAllocatedBytesForCurrentThread` around the code** ([FUJU0500](diagnostics.md#fuju0500) reports
  it in every project that references Fuju.Testing). A garbage collection running meanwhile, a background one in
  particular, makes it count the unused rest of the thread's allocation buffer, up to a few kilobytes nothing
  allocated, so such a test fails now and then. `Allocations` measures in a region no garbage
  collection runs in, after waiting for one in progress. The test projects run with background collection on, as
  applications do; do not switch it off.

### The documentation examples

Every code block of a guide page under `docs/guide/` is a region of a source file, mostly in `tests/Fuju.Docs.Tests`.
A page names a region with `<!-- snippet: path#name -->` … `<!-- endsnippet -->`, and the source marks it with
`// snippet: name` … `// endsnippet: name` (the shared extraction and formatting rules are in
`samples/Gallery/Gallery.Generators/CodeSnippets.cs`, used by both the gallery generator and
`tests/Fuju.Docs.Tests/Snippets/SnippetSync.cs`). The build compiles the examples, and the tests run them through
Fuju.Testing, so they need no window.

```sh
sh tools/docs/snippets.sh            # copy every region into the pages that name it (FUJU_UPDATE_SNIPPETS=1)
sh tools/docs/snippets.sh --check    # fail, naming each page, if a block differs from its source
dotnet test --project tests/Fuju.Docs.Tests   # everything: the snippet check and the examples themselves
```

Both forms of `snippets.sh` run only `SnippetTests` (its one test, `EveryPageMatchesItsSources`). Edit the source, never the block in
the page.

### Packaging and the end-to-end scripts

`tests/Fuju.Packaging.Tests` evaluates the build files with MSBuild. It checks the platform rule, the SDK's
references (desktop, mobile, web and a third-party platform package), what is packable, the versions, the publish
defaults and the testing switch, the x64 baseline, the Windows manifest, where each platform takes the native library
from, the Linux package (application id, icons, Flatpak manifest, desktop entry), document types, the templates, the
licence and notices, and who may see the core's internals. It runs on every system.

The scripts in `tools/delivery/` pack the packages an application on the system uses, create an application from the
template outside the repository and build, test, publish, package and launch it. Run them when you change build files,
packages, the template or packaging:

```sh
sh tools/delivery/e2e-macos.sh [--keep]
powershell -NoProfile -File tools\delivery\e2e-windows.ps1 [-Keep]
sh tools/delivery/e2e-linux.sh [--keep]
sh tools/delivery/e2e-android.sh [--keep]      # macOS or Linux, with ANDROID_HOME; needs the -notext variant
sh tools/delivery/e2e-ios.sh [--keep]          # macOS, with Xcode; needs native/out/aarch64-apple-ios-sim; FUJU_E2E_IOS_LAUNCH=1 boots a simulator to launch the app
sh tools/delivery/e2e-web.sh [--keep]          # the wasm-tools workload; needs native/out/wasm32-unknown-emscripten and its -notext variant
```

`e2e-web.sh` runs its browser steps (the first frame, and the accessibility tree read back from Chromium) with uv and
Playwright's Chromium (`uv run --no-project --with playwright==1.65.3 playwright install chromium`), found in
Playwright's cache on Linux or macOS or named by `PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH`. Without them it skips those
steps, unless `FUJU_E2E_REQUIRE_BROWSER=1`, which CI sets, makes it fail.

[delivery.md](architecture/delivery.md#the-end-to-end-scripts) says what each one checks.

## Adding a control

A control is composed from basic nodes, styles and behaviour modifiers; there is no template mechanism. How
controls are built, and where their design values come from, is in [the styling document](architecture/styling.md#controls).
In short:

- **Write it** in `src/Fuju.Fluent/Controls/` if it is a Fluent control, or in `src/Fuju/Controls/` if every design
  needs it, drawn with the core's tokens and the design's presenters. Take measurements, colours and motion from the
  theme's tokens, whose sources are recorded in `src/Fuju.Fluent/Theming/FluentTokens.md`.
- **Source every value you write yourself.** A duration, easing or colour written in a control must have a comment
  `Source:` (where it was read) or `Ours:` (why no source applies), or FUJU0400 reports it.
- **Test it** in `tests/Fuju.Tests/Controls/`. Cover the control's own behaviour, state contracts and edge cases.
  Leave retained-paint replay, focus traversal, steady-state allocation, mirroring and theme switching to their
  [own tests](#testing). Do not write read-back pixel or cross-renderer tests in CI.
- **Document it** on its guide page under `docs/guide/controls/`, with the example as a snippet.

## Adding a renderer primitive

The scene, its primitives and the renderers' contract are in [the graphics document](architecture/graphics.md). A new
primitive kind, or a change to an existing one, touches every renderer at once:

- **Define the layout.**
  - Write the blittable struct in `src/Fuju/Graphics/Primitives.cs` and the kind in `PrimitiveKind`. Every four-float
    member starts at a multiple of 16 bytes.
  - Add it to `Scene`: insertion, ordering, culling, batching and retained-paint replay.
  - Record the layout and the entry points in `shaders/metal/PORTING.md`.
- **Implement it in every shader and renderer.** `shaders/metal/Fuju.metal` first (it is written to port line by
  line), then `shaders/hlsl/Fuju.hlsl`, `shaders/wgsl/` and the web's `shaders/wgsl/web/` (from which
  `tools/web/GenerateShaders.cs` generates `src/Fuju.Web/Graphics/Shaders.g.cs`), recording every place the WGSL differs
  in `shaders/wgsl/README.md`. Then the Metal, Direct3D 11, wgpu, WebGPU and WebGL 2 renderers.
- **Port it to `SoftwareRenderer`** in `src/Fuju.Testing/Rendering/` (`Shading.cs`). Fuju.Testing's captures depend on
  it.
- **Test it.**
  - The layout tests: `SceneTests.PrimitiveLayoutsMatchTheShaderContract`,
    `SceneOrderingTests.NewPrimitiveLayoutsMatchTheShaderContract`, each renderer's `LayoutTests` (Metal, Direct3D,
    wgpu), and `WebGraphicsSupportTests`.
  - A steady-state allocation check in `RendererBehaviourTests` (see "Allocation tests").
- **Verify visually on every system**: macOS, Windows and Linux (Vulkan and GL, each
  with storage buffers and data textures), rather than adding pixel comparison tests to CI.
  Blend modes, layer operators and every other rendering formula (gradients, blurs, sampling, colour conversion) are
  verified this way, by eye on each system; CI verifies only behaviour: what the scene records, what a paint sink
  receives, counters, layouts against the shader contract, and steady frames that allocate nothing.

## Licence and third-party notices

Run `dotnet run --file tools/licenses/ThirdPartyNotices.cs` from the repository root after changing
`native/Cargo.lock` or adding third-party material (a file in `tools/licenses/components/`). Run `cargo fetch --locked`
in `native/` first; `build.sh` does it.

- After changing the Rust release (`native/rust-toolchain.toml`), bring `tools/licenses/components/rust-std-*.txt`
  (the crates of the standard library linked into the native library) and their licence files in
  `tools/licenses/texts/` to that release's `library/Cargo.lock`.
- `Fuju.Packaging.Tests` fails while `THIRD-PARTY-NOTICES` is stale.
- The generator fails on a licence outside its allow-list. Widen the list only with the maintainers' agreement.
- `-- --check` compares without writing.

## Releasing

A version is released from a commit on `main` that CI passed, by pushing its tag: `v<prefix>` for a release or
`v<prefix>-<suffix>` for a preview (`v0.1.0-preview.11`), where the prefix is `FujuVersionPrefix` in
`Directory.Build.props`. `.github/workflows/release.yml` packs every package, checks the set and publishes it to
nuget.org (its header says how the version is worked out).

1. **Move the analyzers' new rules to the shipped file**, and push that commit to `main`. The rules in
   `src/Fuju.Generators/AnalyzerReleases.Unshipped.md` go under a new `## Release <version>` header in
   `AnalyzerReleases.Shipped.md`, and the unshipped file keeps its header and an empty table. The header takes a
   `System.Version`: a preview's number is its fourth part (`0.1.0.11` for `0.1.0-preview.11`), a release has three. A
   rule whose category or severity changed goes under `### Changed Rules`, a removed one under `### Removed Rules`
   (the format is in the link at the top of each file).
2. **Wait until "Build and test" is green on the commit.** Its delivery checks pack every package the release packs
   (the Android job also packs `Fuju.Icons.Fluent`), so a package that fails to pack fails CI first. Of the pushes to
   `main` made while a run is going, only the newest is run after it, so a commit superseded meanwhile has no run: tag
   the commit whose run passed.
3. **Push the tag**: `git tag v0.1.0-preview.12 <commit>` and `git push origin v0.1.0-preview.12`.

The tag's run publishes only through a job, `gate`, that the publishing job needs: it fails unless the commit is
`main` or an ancestor of it and `build.yml` has a successful run for exactly that commit. It takes the native library
CI kept for the commit (and builds it, without keeping it, only if the cache has lost it). What it checks that CI does
not: the set of packages against the list of every package Fuju publishes, and in each package the version, the
commit, the licence files and source link to the commit. If it fails, nothing is published: delete the tag (`git push
origin :v0.1.0-preview.12`), fix the cause on `main`, and tag the commit whose CI passed.

A run started by hand (Actions > Release > Run workflow) packs and checks any commit without publishing, and keeps
the packages as the run's artifact; it is not part of releasing. With `publish` ticked it publishes as a tag does,
through the same gate. To complete a release with missing packages, run the current workflow on `main` with
`source_tag` set to the existing version tag, `publish` ticked, `suffix` empty and `release` unticked. The tagged
commit supplies the version and sources and must pass the same gate. NuGet skips packages already published.

## Commit style

Commits are small and logical, with English messages. Look at `git log` for the form:

- one line;
- a sentence in the imperative, starting with a capital letter and ending without a full stop;
- no prefixes or tags;
- it says what changed and, where it is not obvious, why. For example: "Watch the scroll-bar setting only once
  something shows a scroll bar".

## Rules checked by tools and rules that are not

The rules come from "Coding rules" in [the architecture document](architecture.md#coding-rules) and from the project's
working rules. "Enforced" means that a build or a test fails on a violation. Many rules are enforced only for what
exists: a test guards today's features, but nothing checks that a new feature brings its own test. A reviewer checks
that part.

| Rule | How it is enforced |
|---|---|
| One .NET version, .NET 11 | `net11.0` in `Directory.Build.props`; `Fuju.iOS` and `Fuju.Android` name their system with it (`net11.0-ios`, `net11.0-android`). Nothing fails if a project sets another version: reviewers check it |
| No packages beyond those already referenced | Not checked: reviewers check it. The only package references are the compiler in the generators (`src/Fuju.Generators` and the Gallery's), the generators' tests, and the test SDK in `global.json` |
| No reflection; trim- and AOT-safe | `IsAotCompatible` (`Directory.Build.props`, every project, executables included, except the generators (Fuju's and the Gallery's) and their tests) turns on the trim and AOT analyzers, whose warnings are errors (`TreatWarningsAsErrors`). Native AOT publishes pass `--warnaserror` to ILC (`IlcTreatWarningsAsErrors` follows `TreatWarningsAsErrors`), so publishing the test executables checks the whole program. Reflection that raises no warning is not checked: reviewers check it |
| Warnings are errors | `TreatWarningsAsErrors` in `Directory.Build.props` |
| XML documentation on everything public | `GenerateDocumentationFile` in every library's project, with warnings as errors (CS1591). Generated Wayland protocol bindings are exempt |
| File-scoped namespaces | `.editorconfig` (`csharp_style_namespace_declarations = file_scoped:warning`), shown only in the editor: the build does not enforce code style. Reviewers check it |
| `internal` unless a type is part of the public API | Not checked: reviewers check it. FUJU0300 and FUJU0301 check the names of public types |
| The FUJU analyzers | `src/Fuju.Generators`, ids in [diagnostics.md](diagnostics.md). Errors and warnings alike fail the build. FUJU02xx, FUJU03xx and FUJU0400 apply to framework assemblies only (`FujuFrameworkAssembly`, everything under `src/`) |
| A node member of a delegate type does not take a modifier's name | FUJU0100 |
| Value types are plain structs, not record structs | FUJU0200. Hand-written `IEquatable<T>`, `==`/`!=` and no `ToString` override: reviewers check them |
| Size traps | FUJU0201 (array range slicing), FUJU0203 (delegates over tuples holding references), FUJU0204 (enums through `EqualityComparer`, hashed, formatted or boxed), FUJU0205 (delegates over enums or time values), FUJU0206 (generic `ThrowIf…` over non-primitives). No analyzer for arrays or stack spans of an enum type, a `TimeSpan` field in a struct, `IReadOnlyList<T>` casts, `Math.Round` with a rounding mode, `Array.Sort(keys, items)`, `double.Parse`, or wide `ReadOnlySpan` static data |
| Direct binding of native imports | FUJU0202 (an import whose library is not a `DirectPInvoke` item of the assembly's `build/*.targets`) |
| Design values have a stated source | FUJU0400: durations, easings and colours written as literals anywhere in framework assemblies. Sizes and offsets are not checked: reviewers check them against `FluentTokens.md` |
| An application pays only for what it uses | Not checked: reviewers check it |
| No LINQ, formatting or allocation in per-frame paths; steady frames allocate nothing | Mechanism-level allocation tests, measured with `Allocations` (FUJU0500 reports the thread's allocation counter read in a test instead) (for example `tests/Fuju.Tests/Hosting/AllocationTests.cs`, `Input/InputAllocationTests.cs`, `Async/AsyncAllocationTests.cs`, and the renderers' `RendererBehaviourTests`). That a new per-frame path allocates nothing: reviewers check it |
| What changes the paint invalidates exactly its node, tested against a full repaint | Mechanism-level replay tests (`RetainedPaintTests`, `RetainedStyleTests`, and `ControlTestSupport.AssertSameAsFullRepaint`). Reviewers check new painting mechanisms against full repaint |
| Layout works mirrored | Mechanism-level direction tests (`tests/Fuju.Tests/Layout/DirectionTests.cs` and container-specific RTL tests where a container arranges asymmetrically). Reviewers check it |
| Hand-written native signatures and tables match what they call | macOS: `SignatureTests` and the other `*SignatureTests` (the Objective-C type encodings of the selectors they list, against the runtime; a selector not listed is not checked). Linux: `ProtocolTableTests` (the Wayland protocol tables, against wayland-scanner's). AccessKit: `AccessKitTests.TheBindingsMatchTheHeader` (struct sizes, the action request's offsets and some enum values, against `accesskit.h`). Shader structs: each renderer's `LayoutTests`. Every other hand-written layout, slot and signature (Win32, COM, DirectWrite, Core Text, X11, HarfRust, wgpu): reviewers check it against the headers |
| Tests pass under the JIT and inside a Native AOT executable | CI runs the core's tests as a Native AOT executable on macOS, Windows and Linux and under the JIT on Linux and Windows, and every other test project under the JIT on its systems, for every push (`.github/workflows/build.yml`). The other test projects' Native AOT form is not run by CI |
| Every test runs and passes; zero skipped tests | CI streams each test log cleanly and fails if any test is skipped or zero tests run (`.github/actions/run-tests`, `.github/actions/core-tests`, and `.github/workflows/build.yml`) |
| Native static library links cleanly and exercises each target's components | `.github/actions/native/action.yml` runs `sh native/tests/run.sh <target>` after building each desktop, mobile and WebAssembly target, before the library is kept in the cache; for the iOS Simulator it only links there, and `.github/workflows/ios-simulator.yml` runs it in a simulator when the native library changes on `main` |
| The core's internals are seen only by the framework's own tests | `InternalsAccessTests` (`Fuju.Testing` and every package an application uses get no `InternalsVisibleTo`) |
| Third-party licences are on the allow-list and the notices are current | `LicenceTests.TheThirdPartyNoticesAreCurrent`; `ThirdPartyNotices.cs -- --check` in `e2e-macos.sh`, which fails on a licence outside the allow-list |
| Documentation examples match their sources and run | `SnippetTests.EveryPageMatchesItsSources` (`sh tools/docs/snippets.sh --check`); the other tests of `tests/Fuju.Docs.Tests` run the examples |
| English everywhere: identifiers, comments, documentation, commit messages | Not checked: reviewers check it |
| Only the newest OS releases are supported; an older one may run an application, and nothing is promised there. Code asks the system for a capability, never for its version, and takes the older route where the capability is missing (`src/Fuju.Windows/Win32/SystemFallbacks.cs` lists Windows' routes) | Build defaults only: `AppleMinOSVersion` 27.0 (`src/Fuju.Sdk/Sdk/Sdk.props`), the native library's deployment target 27.0 for macOS and iOS (`native/build.sh`) and the Windows manifest's `supportedOS`. No check of a system's version: reviewers check it |
| Windows a test opens are small, brief, closed, and do not take the focus | Not checked: reviewers check it |
| Generic code over value types stays small | Not checked: reviewers check it |
