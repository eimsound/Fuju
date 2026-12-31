---
name: fuju-platform-package
description: A Fuju platform package built outside the Fuju repository, what is loosely called a backend, host or port of Fuju to another system. Use when presenting Fuju UI with a system's own elements (render with the DOM or a native toolkit) instead of GPU scenes, when writing, testing, packaging or releasing such a package, when an application should select one, or when a desktop application should also show its windows through one (a remote browser) beside its own platform.
---

# A platform package outside the repository

Fuju's core holds no platform code. A **platform package** implements three contracts defined in `Fuju`: the
platform and its windows (`IPlatform`, `IPlatformWindow`, `IWindowEvents`), drawing (a window's `IRenderer`, or an
`IPaintSink` for a window whose system draws), and text (`ITextSystem`). A package built outside this repository does
it on Fuju's public API alone, registers itself for one of Fuju's platform names, and an application selects it in
`Fuju.Sdk` in place of Fuju's own package for that platform. Fuju's platforms under
[`src`](https://github.com/eimsound/Fuju/tree/main/src) are the examples of each contract; the worked example of a
package outside the repository is [Tryanks.Fuju.Web](https://github.com/Tryanks/Fuju.Web), a browser platform that
paints into DOM, CSS and SVG through a sink and hosts real `<input>` and `<textarea>` elements. A path below that names
Tryanks.Fuju.Web, or is said to be "there", is in that repository; the others are in Fuju's.

Six parts make a platform package. Think in them:

- **platform**: the `IPlatform`: the event loop (`Run`, `Post`, `Quit`), windows, the text system, and the optional
  interfaces for what the system has (settings, files, notifications, ...).
- **window**: an `IPlatformWindow`, which calls the core through `IWindowEvents` (`OnFrame` when a frame was asked
  for, `OnResize`, `OnPointer`, `OnPinch` for a trackpad's pinch and rotation, `OnKey`, text input).
- **sink**: the `IPaintSink` a window returns from `PaintSink`: what the core paints, as commands per node, kept by the
  sink between frames as the system keeps its elements.
- **native field**: `IPlatformNativeTextFields` on a sink window: the system's own text control edits in place of
  Fuju's drawn one.
- **registration**: `[assembly: PlatformEntry]`, which the `[Main]` generator reads to start the platform.
- **selection**: the application's `FujuPlatformPackage`, `FujuPlatformPackageVersion` and
  `FujuPlatformPackagePlatform`, beside its `Fuju.Sdk` pin in `global.json`.

The XML documentation of each contract is its specification; [`reference/contracts.md`](reference/contracts.md) lists
each with where it is documented and guarded. Read it before writing code in any branch.

## 1. Name the branch

| The request | Branch |
|---|---|
| The system draws: DOM elements, a native toolkit's views, any tree of elements the system keeps | **A. Sink platform** (steps 2 to 12) |
| Fuju draws on the GPU through a graphics API of the system | **B. Renderer platform** |
| An application should use a package that exists | **C. Select a package** |
| A desktop application should also show its windows through the package (a remote browser) while it runs on its own platform | **D. A second platform in a session** (after steps 2 to 8) |

Done when the request is assigned to a branch.

## Branch B. Renderer platform

No platform package outside this repository draws through `IRenderer`, so this skill has no procedure for it. The
contract is [`IRenderer.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Graphics/IRenderer.cs) with
[graphics, "Renderers"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/graphics.md#renderers) and the
porting note [`shaders/metal/PORTING.md`](https://github.com/eimsound/Fuju/blob/main/shaders/metal/PORTING.md); the
renderers of `src/Fuju.Apple`, `src/Fuju.Windows`, `src/Fuju.Linux` and `src/Fuju.Web` implement it. Steps 2 and 3,
the first point of step 5, and steps 10 and 11 do not depend on how a window draws and hold for any platform package;
the rest is the sink's. Done when the contract and an in-repo renderer have been read and the steps that hold have
been run.

## Branch C. Select a package

In the application: `global.json` pins `Fuju.Sdk` (`msbuild-sdks`) at the Fuju version the package's README names;
the project sets `FujuPlatformPackage` to the package id and `FujuPlatformPackageVersion` to its version, and, when it
builds for several platforms, `FujuPlatformPackagePlatform` to the one platform the package replaces (`browser`), so the
others keep Fuju's packages. A version or platform without the package id draws FUJU1001; the id without a version
stops the build. Add whatever the package's README asks beyond that (Tryanks.Fuju.Web needs the `wasm-tools`
workload and imports `Fuju.Sdk` explicitly around a `browser-wasm` runtime identifier). Done when the application
publishes with no warnings and starts on the package's platform.

## Branch D. A second platform in a session

The package is not selected in place of a platform (branch C): the application runs on Fuju's own platform for its
system, and the package shows the same application elsewhere at the same time, in sink windows of a platform of its
own. Write the platform, windows, sink, text system and native fields as steps 2 to 8 say, then:

- **No registration, no selection.** The package has no `PlatformEntry` for the application's system (it would compete
  with Fuju's, FUJU0017) and the application does not name it in `FujuPlatformPackage`; it references the package as
  any library, and calls the package from its `OnStarted`.
- **Scene rendering stays on.** The application's own windows draw scenes, so the package's build files do not set
  `FujuSceneRendering=false` for this use (step 9 applies to a package that replaces a platform); a window whose
  `PaintSink` is not null paints into its sink either way.
- **Open the window.** Holding the running `App` (`App.Current`), the package calls `app.OpenMainWindow(platform)`,
  which opens the application's main window description on the package's platform. The windows that window opens stay
  on that platform. They are outside the application's lifetime, are not asked before it quits, and are closed (each
  `IPlatformWindow.Close`, then the core tears its tree down at `OnClosed`) when the application ends; a package
  whose remote user leaves closes its windows itself (`IWindowEvents.OnCloseRequested`, or `OnClosed` from `Close`).
- **The application ending.** Subscribe to `App.Ending` when the package starts. It is raised on the UI thread
  whatever ends the application (`App.Quit`, its last window closing where that ends it, the system's quit request,
  `AppSession.Dispose`), before the windows still open close; the package's windows close next, then the application's own, then
  the application's platform is torn down. A `Close` of a package window that comes after the event is the
  application ending, and one without it is the application's code or the package closing that window. Send a page
  its last message from the handler or from that `Close`, while its connection is open; it reaches pages with no
  window open as well. Under `App.Run` the event loop has ended by then, so work posted to the UI thread from the
  handler does not run.
- **The application's text system and decoder.** For text its own fonts lack (Chinese, Japanese, Korean, emoji), the
  package's text system may measure with `App.TextSystem`, the very instance the application's windows use (on the UI
  thread only, as every text system; its `FontId` numbers are its own, and the core already gives it the
  application's loaded fonts, so do not forward `AddFont` to it). The package's `IPlatform.ImageDecoder` may return
  `App.ImageDecoder`, the application's platform's decoder (called on thread-pool threads; Fuju's platforms never
  dispose it). Read both once from the `App` while it runs (with or without a window open, typically when the
  package starts) and keep the instances: reading them after the application has ended throws
  `InvalidOperationException`, so an `ImageDecoder` that reads `App.ImageDecoder` on every call would fail late. Neither needs the system's own types (`CoreTextSystem`,
  `DirectWriteTextSystem`).
- **Per-page language and formats.** Implement `IPlatformLocale` on the page's platform or its window (the
  window takes precedence). Pass preferred languages in order, the formatting locale and the optional clock choice
  to `UiLocale.FromPreferences`. Include them in the page's initial message, then call `IWindowEvents.OnLocaleChanged`
  on the UI thread when they change. Keep them per connection. The server's process culture belongs to the server.
- **One UI thread.** The package's platform never runs a loop: the core does not call its `Run` or `Quit`. Its `Post`
  forwards to `AppWindow.Post` of the main window, captured when the package starts (`AppWindow.Current` in
  `OnStarted`), which runs the action on the UI thread for as long as the application runs, also after that window has
  closed; whatever the package receives on other threads (a socket's messages) reaches its windows' `IWindowEvents`
  only through that `Post`.
- **Without a screen.** To serve an application from a machine with no desktop (a server), the package also writes
  the application's own platform: `HasWindows` is `false`, `CreateWindow` is never called, `Run(onReady)` posts
  `onReady` and runs what is posted, in order, sleeping while nothing is, until `Quit`. The package's entry point calls
  `App.Run(app, platform)`: the application starts without a main window (`App.OnStarted` runs outside every window),
  runs with no page open, and returns `App.Quit`'s exit code once it quits; the core posts one flush when state outside
  every window changes. With no main window, the pages' platforms forward their `Post` to that platform's `Post`, and
  the package starts serving from inside its `Run` (after posting `onReady`, so that `OnStarted` runs first) or from
  `OnStarted`.
- **Errors.** An exception thrown inside an action posted there, the core's `IWindowEvents` callbacks included, ends
  the application's event loop and `App.Run` throws it, as an exception from a synchronous event handler in the
  application's own windows does (`App.OnUnhandledException` receives asynchronous errors only). The package catches
  the errors of its own work (a dropped connection, a malformed message) before they reach the `Post`; it does not
  catch the application's.
- **Process-wide font settings.** SVG text is drawn once per process for every window, so fonts the package's text
  system gives `SvgFontFamilies.AddFontData` reach the application's SVG text as well, which only adds families; in a
  session the package leaves `SvgFontFamilies.SansSerif`, `Serif` and `Monospace` to the application's platform.
- **Services.** Code in the package's windows that opens a link, shows a notification or restores a remembered item
  is served by the package's platform where it implements `IPlatformUriLauncher`, `IPlatformNotifications` or
  `IPlatformStorageAccess`, and by the application's otherwise; file pickers and drags go through the window as
  always. Settings, tray icons and the menu bar stay the application's.
- **Test it in a session.** A test starts the application on `TestPlatform` (`App.Start`, then
  `OpenMainWindow()` on the session), opens the package's window from `OnStarted`, drives the package's window, and
  disposes the session, after which every window of the package is closed, each after `App.Ending` was raised.

Done when a test opens the package's window from a session on another platform, drives it, and finds it closed once
the session is disposed.

## 2. The package project

- **Fuju from nuget.org, at one version.** The package references the `Fuju` package at the version `global.json` pins
  for `Fuju.Sdk`, read from there so the two cannot differ (Tryanks.Fuju.Web's `Directory.Build.props` reads it with a
  regular expression). No project reference into Fuju's sources: everything a package needs from Fuju must be public.
- **Fuju's rules.** `IsAotCompatible`, `TreatWarningsAsErrors`, `GenerateDocumentationFile` and
  `FujuFrameworkAssembly=true` (`src/Directory.Build.props` there). Fuju passes the package's `build/*.targets` to
  FUJU0202 for its `DirectPInvoke` and [`FujuNativeArchive`](https://github.com/eimsound/Fuju/blob/main/docs/architecture/delivery.md#native-archives-in-a-component-package) items, and `FujuWebScriptLibrary` items of the project.
- **Build files** the application imports go in the package as `buildTransitive/<PackageId>.props` and `.targets`
  (`src/Tryanks.Fuju.Web/Tryanks.Fuju.Web.csproj`), with what the system needs (assets, native archives, defaults),
  each applied only when the build is for the package's platform (step 9).
- **A test project** referencing the package's project and `Fuju.Testing` from nuget.org, run under the JIT and as a
  Native AOT executable, as Fuju's are.

Done when the solution builds with no warnings against the pinned Fuju from nuget.org.

## 3. Platform, windows and registration

1. **Start-up.** Register the platform type for the one platform name it serves:

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuPlatformPackage/SinkPlatform.cs#registration -->
```csharp
[assembly: PlatformEntry("browser", typeof(Skills.FujuPlatformPackage.SinkPlatform), PlatformEntryKind.Async)]
```
<!-- endsnippet -->

   `PlatformEntryKind.Main` suits a system whose loop the process enters: the generated `Main` constructs the platform
   and calls `App.Run`, which returns when `IPlatform.Run` does. `PlatformEntryKind.Async` suits a host that owns the
   loop (a page): `public static Task<int> RunAsync(App app)` calls `App.Start(app, platform)`,
   `session.OpenMainWindow()` once the system can show a window, and completes when `IPlatform.Quit` is called. The
   name is one of Fuju's six (`macos`, `windows`, `linux`, `android`, `ios`, `browser`): a package replaces Fuju's
   platform for a system and cannot add a new system. Two registrations for one target are FUJU0017; one the generator
   cannot use is FUJU0018.
2. **The platform.** `TextSystem`, `CreateWindow`, `Run`, `Quit` and `Post` (from any context; run the posted actions
   on the loop) have no defaults; every other member does, listed with who leaves it in
   [platforms, "Optional members"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/platforms.md#optional-members).
   Implement an optional interface where the system has the feature, and leave it out where it does not: the core
   then does nothing or draws its own.
3. **The window.** Report the size and scale, call `OnFrame` once per frame after `RequestFrame`, `OnResize` when the
   system resizes it, input as `IWindowEvents` describes each callback, and `OnClosed` once, inside `Close`. Give
   pointer, scroll and pinch events the system's own time as `Time` where it has one on the clock of your frame
   timestamps (and `FrameClockNow` if those are not drawn-at times), so that flings keep their speed when events
   arrive late; leave it zero otherwise. If the system ends a scroll gesture without sending momentum, return true
   from `FlingsScrollGestures`. A sink
   window's `PaintSink` returns its sink and its `Renderer` throws `NotSupportedException`.

[`reference/example.md`](reference/example.md) has all of it in one file. Done when the registration names one
platform and the platform's start-up kind matches its loop.

## 4. Test it as the package will run

A test opens the application on the platform itself, with no system behind it: start it, run the loop's turns, read
what the sink holds, play the system's part (a key, typing into a field, closing the window). Building against the
public API is what makes the test honest; a package's test project has no access to Fuju's internals. This runs the
example of [`reference/example.md`](reference/example.md):

<!-- snippet: tests/Fuju.Docs.Tests/Skills/FujuPlatformPackage/FujuPlatformPackageSkillTests.cs#drive -->
```csharp
Task<int> run = platform.RunAppAsync(new HelloApp(name, lit));
platform.Turn(TimeSpan.Zero);
SinkWindow window = platform.Windows[0];
int first = window.Sink.Written;            // The first frame writes everything.
CollectionAssert.Contains(window.Sink.Shown(), "text Hello");
CollectionAssert.Contains(window.Sink.Shown(), "field");

window.Fields[0].UserTyped("Ada");          // The user types into the system's own field.
platform.Turn(TimeSpan.FromMilliseconds(16));
Assert.AreEqual("Ada", name.Value);
CollectionAssert.Contains(window.Sink.Shown(), "text Hello, Ada");

name.Value = "Grace";                       // The application's change reaches the field.
platform.Turn(TimeSpan.FromMilliseconds(32));
Assert.AreEqual("Grace", window.Fields[0].Text);

lit.Value = true;                           // A change of one node's paint:
platform.Turn(TimeSpan.FromMilliseconds(48));
Assert.IsGreaterThan(0, window.Sink.Kept);     // the nodes around it keep their elements,
Assert.IsGreaterThan(0, window.Sink.Retained); // the nodes beside it are not painted,
Assert.IsLessThan(first, window.Sink.Written); // and the frame writes less than the first.
CollectionAssert.Contains(window.Sink.Shown(), "text Hello, Grace");

window.Events.OnCloseRequested();           // The last window closes, and the application ends.
platform.Turn(TimeSpan.FromMilliseconds(64));
Assert.IsTrue(run.IsCompletedSuccessfully);
Assert.AreEqual(0, run.Result);
```
<!-- endsnippet -->

`App.Start` allows one application at a time; dispose each session before the next test starts one. Tryanks.Fuju.Web's
own harness (`DomSinkHarness` in `tests/Tryanks.Fuju.Web.Tests/Presentation/DomPaintSinkTests.cs`) decodes the frames
its sink writes as the page would. Done when a test starts an application on the platform, checks what the sink holds
after a change, and ends it.

## 5. The text system

Every platform supplies an `ITextSystem`: Fuju lays text out with its measurements, and a sink platform's system then
draws the text where Fuju placed it.

- **Choose the text system.** Each of Fuju's platform packages has a public one for its system (`CoreTextSystem`,
  `DirectWriteTextSystem`, `LinuxTextSystem`, `AndroidTextSystem`, `WebTextSystem`), and using it means referencing
  that package with its build files; no package outside the repository is built on one. Tryanks.Fuju.Web carries its
  own: a HarfRust text system derived from Fuju's internal sources (`src/Shared/Typography`, Apache-2.0, credited in
  its `NOTICE`) that calls the HarfRust functions of Fuju's native library (`fuju_native`), which every
  `Fuju.Native` package carries but iOS's: on the web, Linux and Android, and on macOS and Windows for a sink window
  shown beside a desktop application's own (branch D, which also measures what its fonts lack with the
  application's `App.TextSystem`), colour glyph painting included. Those functions are not a
  public contract and can change with any Fuju release, which is one reason such a package is built and released
  against one Fuju version at a time (step 11). `TestTextSystem` (Fuju.Testing) draws boxes, for tests.
- **The system must draw text at the measured widths.** A glyph run carries its source `Text` beside the shaped
  glyphs (`PaintGlyphRun`), so a system that shapes text itself can draw it as text. Draw each run in the same font
  the text system measured, with the run's OpenType features (`PaintGlyphRun.Features`: in a browser,
  `font-feature-settings`) and its stroke (`PaintGlyphRun.Stroke`, under or over the fill: `-webkit-text-stroke` and
  `paint-order`; a run with a transparent colour and a stroke is outlined text), its gradient when `PaintGlyphRun.HasBrush` (`Brush`, in the
  node's coordinates: CSS's `background-clip: text`; `Color` is the first stop's, for a system that does not paint it), and advance by the font's unhinted widths as HarfRust measures them: in a browser,
  `text-rendering: geometricPrecision` on every span, without which Chromium on Linux rounds each glyph's hinted
  advance to a whole pixel and text runs wide. Split a run where the text system's positions diverge from the
  system's, and correct each piece's width to the measured advance (Tryanks.Fuju.Web's `GlyphSegmenter` and
  letter-spacing). Text in fonts the text system cannot read (the system's fallback fonts) is measured by the system
  itself, with the same kerning and widths it draws with.

- **A text system of the package's own keeps the contract** of `ITextSystem`'s remarks: shape each run with its
  `ShapingRun.Features` in every face, fallback faces included; give a description's `Variations` and
  `OpticalSizing` (the optical size following the size unless it is `None`) a face of their own; resolve the generic
  names `sans-serif`, `serif` and `monospace` to the system's family of each kind
  ([text, "Font features, variable axes and letter spacing"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/text.md#font-features-variable-axes-and-letter-spacing)).
  A system that rasterises glyphs for Fuju's renderers says how coverage depends on the text colour
  (`GlyphCorrection`, `GetGlyphTone`); one that wraps another forwards both.
  Letter spacing is the core's: glyph positions arrive with it. Match a description's `StyleName` to a face of that
  name, then a variable face's named instance; answer `HasFamily` from the system's own lookup; and implement
  `AppendGlyphOutline` with the outline the system rasterises, or leave its default (false), and text strokes and
  text-as-path then draw nothing for that system's glyphs
  ([text, "Style names, outlines and strokes"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/text.md#style-names-outlines-and-strokes)).

Done when text the system draws lines up with the layout Fuju made, checked by measuring the system's text against the
text system's advances (`tools/verify/verify_text.py` there).

## 6. The sink

Read the remarks of [`IPaintSink.cs`](https://github.com/eimsound/Fuju/blob/main/src/Fuju/Graphics/IPaintSink.cs) and
[graphics, "Painting into a sink"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/graphics.md#painting-into-a-sink)
first: coordinates are relative to the innermost node, unsnapped; order is back to front; a frame names every node
the window shows, begun or retained.

- **Keep per node what it painted**, as the system's elements. `RetainNode` places what the sink holds and returns
  `false` for a node it does not hold, which the core then paints afresh. A child its parent no longer places is gone,
  and so is a root a frame neither begins nor retains. A full frame (`PaintFrame.IsFull`) starts from nothing.
- **A frame that only paints sends only what changed.** A node begun with `contentChanged` false keeps its own
  elements: only the children that changed inside it are begun, and the sink places the others again. Content whose
  resources did not change (a path, an image, a rasterised run) is not sent again either.
- **Check the promise you rely on.** A sink that reuses a node on `contentChanged` false can run in a mode that
  encodes the node anyway and compares (Tryanks.Fuju.Web's `ContentHintMode.Verify`, which its browser checks run
  with); `RecordingPaintSink` checks the core's side in any test.
- **Bitmaps** are held by version: at `EndFrame`, upload again each held bitmap whose `Bitmap.Version` changed; no
  node is painted again for new pixels.
- **When the system cannot apply a frame**, drop what it holds and ask for a full frame (Tryanks.Fuju.Web's window
  calls `IWindowEvents.OnRendererReset`).
- **Effects.** `SupportsEffect` false makes the core fall back as on a renderer without the shader. A renderer that
  supports `LayerOperators.Shader` draws a final shader pass with `SceneEffectPass.ReplacesBackdrop` without blending,
  as `mix(backdrop, output, opacity · coverage)`.
- **Popups** are windows (`IPlatformPopup` is an `IPlatformWindow`) with sinks of their own.

Done when the sink passes a test that changes one node and finds only that node's chain written again.

## 7. Native text fields

On a sink window, `IPlatformNativeTextFields.CreateTextField` gives the core the system's own control for each text
field, placed with `IPaintSink.PlaceTextField` in paint order; returning `null` keeps Fuju's drawn field. Fuju keeps
the field's frame, placeholder, header, binding, validation, length limit and buttons; the control keeps the text,
caret, selection, input method and clipboard
([text, "Text editing"](https://github.com/eimsound/Fuju/blob/main/docs/architecture/text.md#text-editing)).

Fields over an `InlineDocument` always use the drawn editor. Keep the window's text input and composition
callbacks working even on a sink with native fields. A token takes one UTF-16 position in the input method's text.
Set `IClipboard.SupportsCustomFormats` only when an application-defined MIME type can round-trip separately from
plain text and HTML. Otherwise the drawn editor copies and pastes the token's alternative text. Set
`IClipboard.SupportsImages` and implement `SetImageAsync`/`GetImageAsync` (and `HasImage` where the system knows)
only when the system's clipboard carries images: PNG bytes in and out, other formats converted where the platform
has an image decoder. Set `IClipboard.SupportsFiles` and implement `GetFilesAsync`/`SetFilesAsync` (and `HasFiles`)
when it carries files, and `SupportsCutFiles` with `HasCutFilesAsync` when it says whether they were cut.

- Route every key on the control through `IWindowEvents.OnKey` first and prevent the control's own action when the
  core handled it.
- Report a composition's start and end (`OnCompositionChanged`), so composed text reaches the bound value as one edit
  and one undo step; a composition the core ends (`SetText`, `SetFocused(false)`) is ended in the control without
  being reported back.
- Each report returns whether the core applied it or gave it up. A field in the same process can ignore the result,
  since the core gives it the text it is to hold within the call; one across a connection sends the result back with
  that text, so that the far side keeps or drops the edit it made ahead of the answer.
- While `NativeTextFieldState.ReportsPaste` holds, hold back the control's own paste and call
  `INativeTextFieldClient.OnPaste()` instead: the application may take the paste. The clipboard answers the reads that
  follow with what was pasted. A paste the system starts outside a native field is
  `IWindowEvents.OnTextCommand(TextCommand.Paste)`, and `IWindowEvents.MayPaste` says whether to offer it.
- Report the window's loss of focus (`OnFocusChanged`) before the field's; give focus back when the core asks.
- Style the control from `Update(in NativeTextFieldState)`: its font, size, line height and colours, and its OpenType
  features and letter spacing (`Features`, `LetterSpacing`, in logical pixels) where the control can set them.

Done when typing, an application's change of the value, and a composition each reach the other side once.

## 8. Accessibility

`ConnectAccessibility` returns the window's `IPlatformAccessibility`; read the tree through its neutral members
(`ReadRoot`, `Acknowledge`, `FocusedElementId`, `Perform`) after each `TreeChanged`.

- **Every node is exposed exactly once.** The sink's elements are drawing: hide them from assistive technology
  (`aria-hidden` on every painted element) and let one structure carry the semantics, a mirror with one element per
  `AccessibleElement` (`src/Tryanks.Fuju.Web/WebAccessibility.cs` and the mirror in
  `src/Tryanks.Fuju.Web/js/fuju_domweb.lib.js`).
- **A native field is itself the accessible element.** No mirror element repeats it; it takes the name, role and
  states its mirror element would have, and its place in the tree (Tryanks.Fuju.Web keeps an empty element there that
  owns the field with `aria-owns`). The contract does not say which accessible element a placed field is: match the
  node that placed it (the innermost node begun around `PlaceTextField`) against `AccessibleElement.Node`.
- **Focus** follows Fuju's: the focused field, or the focused element's mirror, has the system's focus; keys reach the
  core from wherever the focus is in the window.

Done when the system's accessibility tree (read through the system, not the mirror's source) shows each control once,
with the native fields in their places.

## 9. Build files and trimming

- **Scene rendering off, for the package's platform only.** The package's `buildTransitive` props set
  `FujuSceneRendering=false` unless the application set it, and only when the build is for the package's platform and
  `FujuPlatformPackagePlatform` is empty or names that platform; an application's other targets keep Fuju's own
  platforms, which need scenes (`src/Tryanks.Fuju.Web/build/Tryanks.Fuju.Web.props`).
- **The core's native imports.** Fuju's assembly imports functions of its native library for every system; where the
  native library for the package's target lacks some (AccessKit and image decoders in the browser), the package links
  stubs for them, and a test reads the list from the referenced Fuju assembly
  (`tests/Tryanks.Fuju.Web.Tests/Build/NativeStubCompletenessTests.cs`).

Done when a published application's output carries none of the scene types (`GlyphAtlas`, `ImageAtlas`,
`ColorGlyphAtlas`, `AtlasAllocator`, `DamageTracker`, `TrackingRenderer`, `PathTriangulator`, `PathStroker`,
`BoundsTree`) and no GPU code, checked by reading the published assemblies.

## 10. Consume it as an application does

A project reference hides what packing loses (a build file not packed, a path that only resolves in the source tree),
so check the package from a feed (`tools/verify/check_package.py` there):

- pack into a temporary feed under a version no cache has seen;
- create an application outside the repository with `global.json` pinning `Fuju.Sdk` and the three properties of
  branch C, and publish it in Release with warnings as errors;
- restore into a packages directory of the check's own, with the package sources and source mappings cleared, so the
  check version never reaches the user's NuGet cache;
- audit the output as in step 9 and start the application.

Done when the check passes from a clean temporary directory.

## 11. CI, release and Fuju's releases

- **CI** of its own (`.github/workflows/build.yml` there): build, tests under the JIT and as Native AOT, the system's
  checks, and step 10's check, on every push.
- **Release** (`.github/workflows/release.yml` there): pack and check the package, consume it as in step 10, and
  publish to nuget.org through trusted publishing (`NuGet/login` exchanges the workflow's OIDC token; there is no API
  key; the account's policy names the repository and the workflow). A run without `publish` packs and checks; publish
  only a commit whose CI passed (Fuju's own `release.yml` has a `gate` job that refuses any other).
- **One Fuju version per release.** NuGet reads the package's reference to `Fuju` as a minimum, and nothing stops an
  application from pairing it with a newer Fuju: the README says which Fuju version each release is built against,
  and the application pins that `Fuju.Sdk`. For each new Fuju release, raise the pin, build and test, and release a
  new version of the package. A version of the package without a preview suffix needs a released Fuju: against a
  preview of Fuju the pack stops (NU5104).

Done when the release workflow has packed, checked and consumed the package for the commit to be published.

## 12. Verify

Every branch A package ends here:

- the platform starts an application and ends it when the last window closes (step 4);
- a change to one node writes only its chain again, and a failed frame recovers with a full one;
- text drawn by the system lines up with the text system's advances;
- typing, an application's change and a composition cross a native field once each;
- the system's accessibility tree has each control once, native fields in place, and focus where Fuju's is;
- a published application carries no scene rendering and no GPU code;
- the package passes step 10's check and CI.

Done when each item has a passing test or check.
