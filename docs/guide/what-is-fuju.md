# What Fuju is

Fuju is a library for writing applications with a graphical interface in C#, for the desktop (macOS, Windows,
Linux), for phones and tablets (iOS, Android) and for the browser. This page says what kind of library it is, what it
deliberately is not, and what works on each system, so that you can decide whether it fits before you read further.

## What it is

- **A UI framework for .NET 11 and C# 15**, written from scratch. An application is ordinary C#: there is no
  markup language, no designer file and no code generation you have to look at (a source generator writes a few
  accessors and the entry point).
- **Drawn by the GPU, by Fuju itself.** Fuju does not wrap the system's controls. Each window is a surface on
  which Fuju draws every frame with Metal on macOS, Direct3D 11 on Windows and wgpu (Vulkan, or OpenGL where
  Vulkan cannot present) on Linux and Android, Metal on iOS, and WebGPU or WebGL 2 in a browser. Text is shaped and
  rasterised by the system's text stack (Core Text, DirectWrite) or, on Linux, Android and the web, by HarfRust and
  Fuju's own rasteriser.
- **Fine-grained and retained.** The interface is a tree of objects called *nodes* (a label, a button, a row).
  Each node is created once. When a piece of state changes, only the small functions that read it run again,
  and they write the new value into the node that shows it. Nothing is re-rendered or compared. The
  [mental model](mental-model.md) page explains this; it is the one idea you need before writing code.
- **Fluent Design 2 on every system.** The default look is the one of WinUI 3 on Windows 11, in light, dark and
  high contrast, on macOS and Linux too. Every size, colour and motion of it is taken from Microsoft's published
  WinUI sources and recorded with its source. You can change any of it through theme tokens or build controls of
  your own look ([Styling and themes](styling.md)).
- **Built for Native AOT.** A published application is one native executable, compiled ahead of time, that
  depends only on libraries the system already has. Fuju uses no reflection, so trimming and Native AOT work
  without configuration. During development the same code runs on the ordinary .NET runtime, with Hot Reload. (In a
  browser the application is .NET's WebAssembly runtime with the code compiled ahead of time.)
- **Licensed under the Apache License 2.0.** An application built with Fuju may use any licence; the packages
  carry Fuju's licence and notices, and an application created from the template carries none of them.

## The positions it takes

These are decisions of the project, and they explain much of what you will meet:

- **Only the newest systems.** Fuju supports the current major release of each system: macOS 27 on Apple silicon,
  Windows 11, and current Linux distributions (a published executable needs the glibc of the machine it was published
  on, or later). Nothing is written twice to support an older release, with one exception: an
  application also starts and runs on Windows 10, without what needs Windows 11 ([Windows 10](#windows-10)).
- **Speed is preferred over size** wherever the two trade off. Release builds take every option that makes the
  application faster, however long publishing takes. On x64 (Windows and Linux) they require a processor with
  AVX2 (x86-64-v3, every Intel and AMD processor since about 2015); on a processor without it the application
  refuses to start and says why ([Publishing](publishing.md#how-a-release-build-is-optimised)).
- **An application carries only what it uses.** A control, theme, image format or icon you do not use is not in
  your executable. There is no registry of controls or themes that would pull everything in.
- **Complete behaviour by default, with switches to turn things off.** SVG images draw their text unless you set
  `FujuSvgText=false`; emoji are in colour unless you set `FujuColorGlyphs=false`; accessibility is on unless you set
  `FujuAccessibility=false`.
- **Official sources over home-made ones.** The icons are Microsoft's official Fluent UI System Icons; URLs are
  fetched with .NET's own `HttpClient`; visual values come from WinUI's published sources.

## What it is not

- **Not a wrapper of native controls.** A Fuju button is not an `NSButton` or a Win32 button. It looks the same on
  every system (Fluent), and behaves as Fluent's does, with the system's conventions where they matter (keyboard
  shortcuts, text editing keys, scrolling, accessibility, window chrome).
- **Not React, SwiftUI or Compose.** There is no virtual tree and no re-render: a component's `Build()` runs once.
  Code written as if `Build()` ran again on every change compiles but does not update; the analyzers report most
  such code. Read [the mental model](mental-model.md) first.
- **Not WPF or Avalonia.** There is no XAML, no `DataContext`, no binding by property name, no
  `INotifyPropertyChanged`, no control templates and no style selectors. Bindings are lambdas; styles are
  modifiers and shared `Style` objects; a control with a different structure is built from basic nodes and
  behaviours.
- **Not yet as complete on phones and the web as on the desktop.** iOS and Android run Fuju applications
  ([below](#ios-and-android)), and so does a browser ([below](#the-web)). The desktop systems are the reference.
- **Not a finished release.** The packages on nuget.org are previews (`0.1.0-preview.N`), for every system alike:
  an interface can still change from one to the next.

## What works on each system

Everything in this guide is on the repository's `main` branch and works on all three desktop systems unless a
page says otherwise. The table says how each system is supported.

| | macOS | Windows | Linux |
|---|---|---|---|
| Versions | macOS 27, Apple silicon only | Windows 11, x64 (AVX2); Windows 10 starts ([below](#windows-10)) | Wayland or X11; the glibc it was published with, or later; x64 (AVX2) or arm64 |
| Windows and input | AppKit | Win32 | Wayland (xdg-shell) or X11 (Xlib and XCB), chosen at start-up |
| Rendering | Metal | Direct3D 11 | wgpu: Vulkan, or OpenGL ES where Vulkan cannot present |
| Text | Core Text | DirectWrite | fontconfig, HarfRust, Fuju's rasteriser (no hinting) |
| Input methods | The system's (`NSTextInputClient`) | IMM32 | text-input-v3 on Wayland, IBus on X11 |
| Images | ImageIO | WIC | Fuju's PNG decoder; JPEG, WebP and GIF from Rust decoders |
| Popups and more windows | Yes | Yes | Yes |
| System materials | Yes (macOS materials) | Yes (Mica, Acrylic) | A compositor blur where the compositor offers one; otherwise a solid colour |
| Window position, always on top | Yes | Yes | X11 only: Wayland does not let an application place its windows or keep them on top, and minimising is only a request |
| File pickers | `NSOpenPanel`, `NSSavePanel` | The common item dialogs | The XDG desktop portal |
| Drag and drop | Yes | Yes | Wayland data devices, X11 XDND |
| Accessibility | AccessKit (macOS accessibility) | AccessKit (UI Automation) | AccessKit (AT-SPI), started only when an assistive technology is running |
| Follows dark mode, accent, contrast, reduced motion | Yes | Yes | Through the XDG desktop portal |
| Packaging | `.app` and zip, or dmg | executable and zip | install tree and `.tar.gz` with a desktop entry and AppStream metainfo, and a Flatpak manifest |

The per-system pages
([Windows, popups and materials](windows.md), [Desktop integration](desktop-integration.md),
[Accessibility](accessibility.md), [Text input](controls/text-input.md)) give the differences in detail.

### Windows 10

Windows 11 is the supported system. On Windows 10 (version 1709 or later) an application starts and runs, without
guarantee, and leaves out what only Windows 11 has:

- The window has no Mica, Mica Alt or Acrylic: the solid background colour shows. A transparent window stays
  transparent.
- Menus and other popups show their solid colour where Windows 10 does not give them acrylic.
- Emoji come from Windows 10's Segoe UI Emoji, in its flat colour style. A colour glyph that a font has only as a
  COLRv1 paint graph is drawn as its outline in the text colour; colour glyphs in COLRv0 layers, SVG or bitmaps are
  drawn in colour.
- Text set in Segoe UI Variable, the Fluent type ramp's font, is set in Segoe UI, which takes its place where Segoe
  UI Variable is not installed.
- Windows have square corners, and pointing at the maximise button shows no snap layouts.
- Animations still run at the display's refresh rate; the frames follow the desktop window manager's compositions
  instead of the compositor clock.

### iOS and Android

An application made from the `fuju-mobile` template builds for both, beside the desktop. On a phone, one window fills
the screen. On an iPad, and on Android where applications are shown side by side, each further window the application
opens gets a scene or an activity of its own. Popups (menus, flyouts, the text box's edit menu) are views over their
window.

| | iOS | Android |
|---|---|---|
| Versions | iOS and iPadOS 27, iPhone and iPad | Android 11 (API 30) or later, arm64 or x64 |
| Windows and input | UIKit: a window scene per window; touch, a keyboard, a pointer | An activity with a `SurfaceView` per window; touch, a keyboard, a mouse; the back gesture closes popups |
| Rendering | Metal | wgpu: Vulkan, or OpenGL ES where Vulkan cannot present |
| Text | Core Text | The system's fonts, HarfRust, Fuju's rasteriser |
| Input methods | The system's (`UITextInput`) | The system's (`InputConnection`) |
| Images | ImageIO | The system's decoder; PNG animations from Fuju's decoder |
| Accessibility | AccessKit (VoiceOver) | AccessKit (TalkBack) |
| Follows dark mode and text size | Yes (Dynamic Type) | Yes (font scale) |
| More windows | On iPad | Where applications are shown side by side (a tablet, a foldable, split screen) |
| File pickers, drag and drop | The document picker; UIKit's drag and drop | The Storage Access Framework's pickers; the view's drag and drop |
| Materials | Behind popups: UIKit's blur materials and Liquid Glass | No |
| Packaging | The iOS SDK's `.app`; `FujuIcon` is its icon | The Android SDK's `.apk`; `FujuIcon` is its icon |
| Display refresh rate | 80–120 Hz while a finger moves something, 30–60 for other animations, a video's own rate; frames stop when nothing moves | The display's highest while a finger moves something, 60 for other animations, a video's own rate; no vote when nothing moves |

On both, a long press in a text box selects a word with a handle at each end and shows the edit bar above it; on iOS
that bar is the system's edit menu, whose Paste reads what another application copied without asking. The on-screen
keyboard reads the text around the caret, so it offers suggestions, corrections and automatic capitals; a password box
gives it nothing.

### The web

An application made from the `fuju-web` template runs in a browser, as WebAssembly. Its main window is the page's
application area; further windows and popups are drawn inside the page.

| | In a browser |
|---|---|
| Browsers | Chrome and Safari on macOS and Safari on iOS are checked; Firefox is not |
| Rendering | WebGPU, or WebGL 2 |
| Text | The fonts the application ships (Roboto unless it says otherwise), HarfRust, Fuju's rasteriser; the browser draws what none of them covers in the user's own fonts |
| Input methods | The browser's |
| Images | The browser's decoder |
| Clipboard | Text, and HTML beside it |
| Accessibility | A mirror of the interface in the page, with ARIA roles |
| Follows dark mode, contrast, reduced motion | Yes |
| File pickers | The File System Access API's pickers where the browser has them; otherwise a file input to open and a download to save |
| More windows | Elements over the page, centred, each above the ones before it |
| Drag and drop, tray icons, system menu bar, materials | No |
| Packaging | A static site and its zip (`dotnet publish -c Release -p:FujuPackage=true`) |

[Windows](windows.md#the-web-and-mobile-systems) says what a window and full screen are in a page, and
[Text](text.md) how fonts are added.

Next: [Getting started](getting-started.md).
