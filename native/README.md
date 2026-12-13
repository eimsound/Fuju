# Fuju's native library

One static library per target (`libfuju_native.a`, `fuju_native.lib` on Windows, `fuju_native.a` on the
web) that holds every native dependency written in Rust, each exporting its own C API unchanged. It
contains no framework logic. One library means one copy of the Rust standard library and whole-program
optimisation across all of it.

```sh
sh native/build.sh aarch64-apple-darwin      # -> native/out/aarch64-apple-darwin/{libfuju_native.a, manifest.txt, linker-args.txt}
sh native/tests/run.sh aarch64-apple-darwin  # link a C program against it, call every component, check results
```

## Components and platforms

| Component | C API (header) | macOS | iOS | Windows | Linux | Android | Web |
|---|---|:-:|:-:|:-:|:-:|:-:|:-:|
| wgpu-native v29.0.1.1 (WGSL front end; Vulkan + GLES), with Fuju's Vulkan interop | `include/wgpu/webgpu.h`, `wgpu.h`, `fuju_vulkan.h` | | | | ✓ | ✓ | |
| HarfRust 0.16.2 via `harfrust_capi`, with Skrifa outline export (`draw`) | `include/harfrust/hr.h`, `hr-draw.h` | ✓ | | ✓ | ✓ | ✓ | ✓ |
| HarfRust's colour glyph painting (`paint`: COLRv0/v1 paint graphs, CBDT and sbix PNG strikes, SVG documents) | `include/harfrust/hr-paint.h` | ✓ | | ✓ | ✓ | ✓ | ✓ |
| AccessKit via `accesskit-c` 0.23.2 (the target's adapter) | `include/accesskit/accesskit.h` | ✓ | ✓ | ✓ | ✓ (AT-SPI) | ✓ | |
| resvg 0.50.0 C API, full feature set (SVGZ, embedded raster images, text, system fonts) | `include/resvg/resvg.h` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ (no memory-mapped fonts) |
| JPEG (zune-jpeg 0.5.15), WebP (image-webp 0.2.4), GIF (gif 0.14.2) | `include/image/fuju_image.h` | | | | ✓ | | |

The sets are Cargo features of `fuju-native/Cargo.toml` (`macos`, `ios`, `windows`, `linux`, `android`, `web`);
`build.sh` picks the set from the target. Every symbol is reached with the module name `fuju_native`.

`fuju_vulkan.h` is Fuju's own, added to wgpu-native by its patch: the Vulkan objects under a wgpu device, texture and
command encoder, and a semaphore a submission signals, so that the Android renderer imports a video decoder's hardware
buffers and draws them with Vulkan commands of its own (`src/Shared/Wgpu/WgpuRenderer.HardwareBuffer.cs`). On Android
the patched `wgpuAdapterRequestDevice` also enables the extensions that import those buffers where the device has
them, and a patch to wgpu-hal enables the `samplerYcbcrConversion` feature wherever it is supported (wgpu 29 enables
it nowhere). The Android shared library exports `fuju*` with `wgpu*`.

The image decoders have no C API upstream, so `fuju-native/src/image.rs` is a thin one (header info and
decode into a caller's buffer; GIF frames are returned uncomposited, WebP animation frames composited, as each
decoder does). WebP and GIF are on Linux because they are cheap there: resvg already links all three
decoders for images embedded in SVG.
On Android the AccessKit adapter needs no Java class of AccessKit's (only its "injecting" adapter does,
through the `android-embedded-dex` feature, which is off).
`hr-paint.h` (colour glyphs) is exported with the `harfrust-paint` feature, which the macOS, Windows, Linux, Android
and Web sets enable: the Linux, Android and web text system, the HarfRust one they share (`src/Shared/Typography`),
draws emoji through it (`ColorGlyphPainter.cs`). macOS and Windows draw their own windows' text with Core Text and
DirectWrite; they carry HarfRust for a platform package's HarfRust text system, which a sink window shown beside the
application's own windows uses (`App.OpenMainWindow(IPlatform)`). A Native AOT executable that uses neither keeps none
of it (the linker strips it); the development library loaded under the JIT is about 0.8 MB larger on macOS. `hr_font_paint_glyph_or_fail`
walks COLRv0 layers and the COLRv1 graph through the paint callbacks and hands CBDT and sbix strikes (PNG, or BGRA
for sbix) and SVG documents to the image callback, with the strike chosen for the font's ppem. A program that never
calls it keeps none of it.

## How each dependency is consumed

wgpu-native, `harfrust_capi`, `accesskit-c` and resvg's `c-api` each declare `crate-type = ["cdylib",
"staticlib"]` and no `rlib`, so Cargo cannot link them into another crate, and no Cargo setting overrides a
dependency's crate type. `fetch.sh` therefore fetches each at a pinned identity into `third_party/`
(git-ignored) and applies a one-line patch that sets `crate-type = ["rlib"]`; everything else (dependency
lists, features, build scripts) is used as published. `patches/README.md` lists the patches, including one
real backport: resvg's upstream commit `1938e970a6` (harfrust 0.15 → 0.16, skrifa 0.49 → 0.50, manifest
only), without which SVG text would link a second HarfRust, Skrifa and read-fonts wherever HarfRust is also
exported. wgpu-native and wgpu-hal also carry Fuju's Vulkan interop (above). Two AccessKit adapters, `accesskit_macos` and
`accesskit_windows`, are fetched from crates.io at the versions `Cargo.lock` holds and put in place by
`[patch.crates-io]`, each with one wrong role name corrected. The wrapper crate names each dependency with `extern crate` (an unreferenced dependency is not
linked); their `#[no_mangle]` functions are then exported from the static library.

| Source | Pinned by |
|---|---|
| wgpu-native v29.0.1.1, webgpu-headers submodule | commits `6aed5095…`, `673658bc…` |
| accesskit-c 0.23.2 | commit `99023c87…` |
| resvg v0.50.0 | commit `5bdbae64…` |
| harfrust_capi 0.16.2 | crates.io file, sha256 `539e2386…` |
| wgpu-hal 29.0.4 (the version `Cargo.lock` holds, replaced by `[patch.crates-io]`) | crates.io file, sha256 `97ace1c1…` |
| all other crates | `Cargo.lock` (committed; `--locked`) |
| Rust 1.100.1 | `rust-toolchain.toml`; `build.sh` sets `RUSTUP_TOOLCHAIN` from it, because an exported `RUSTUP_TOOLCHAIN` would otherwise win |

Maintenance cost: on a version bump, update the pin in `fetch.sh`, re-create the one-line patch, refresh
`Cargo.lock`, copy the headers into `include/` (`build.sh` refuses headers that differ from the sources),
rebuild every target and re-run the tests. The resvg backport goes away with resvg 0.51. `upstream.sh` (run every
week by `.github/workflows/upstream.yml`) reports the releases after each pin and, for each patch change, whether it
applies to the newest and whether its drop condition holds there (`patches/README.md`).

## Profile and flags

Applied to the whole library (workspace `Cargo.toml`):
`opt-level = 3` (speed), `lto = "fat"` (no duplicate function copies),
`codegen-units = 1`, `panic = "abort"` (removes unwind tables and landing pads; a panic across the C ABI
aborts the process in any case since Rust 1.81), `debug = false`.

One exception: AccessKit's AT-SPI side on Linux is built with `opt-level = "z"` (per-package profiles in the
workspace `Cargo.toml`: zbus, zvariant, zvariant_utils, accesskit_unix, atspi-common, async-task, async-io,
async-process, serde_core). It runs on AccessKit's own thread, only while assistive technologies are enabled, and
spends its time waiting for D-Bus round trips. The tree (accesskit, accesskit_consumer, accesskit_atspi_common),
which runs on the UI thread in `update_if_active`, stays at level 3. None of the nine crates is in another
platform's graph.

`build.sh` adds:

- `--remap-path-prefix` for the workspace, `third_party/`, Cargo's registry and git checkouts and the rustc
  sysroot. The library contains no `/Users/`, `/home/` or home-directory path (checked on every build), and
  a build in another directory is byte-identical.
- `-Ctarget-cpu=x86-64-v3` on x86-64 (AVX2, BMI1/2, FMA, LZCNT, MOVBE, F16C): the x64 baseline of Fuju's release
  builds, the managed code's too (`src/Fuju/build/Fuju.ReleaseOptimisation.props`), so no machine that can start the executable
  loses anything. `src/Fuju.Native` refuses to pack an x64 library whose manifest's `rustflags` line says otherwise.
  No dependency pins a CPU level (no build script or Cargo configuration sets one). The run-time dispatch read in
  the sources (memchr, zlib-rs, zune-jpeg) tests with `is_x86_feature_detected!` or `cfg(target_feature)`, which
  are constant under v3, so the SSE and scalar fallbacks become unreachable and the optimiser removes them where
  nothing else uses them; what still dispatches, and keeps
  std's feature detection in the library, is beyond v3 (PCLMULQDQ, AVX-512). tiny-skia (resvg's rasteriser)
  selects its AVX2 code only at compile time (`feature = "simd"` with `target_feature = "avx2"`), so it uses it
  only now.
  `-Ctarget-feature=+crt-static` on MSVC (the static vcruntime that the Native AOT runtime uses; without it
  link.exe reports LNK4098).
- `-Ctarget-feature=+simd128` on the web (the .NET browser runtime itself requires SIMD).
- `MACOSX_DEPLOYMENT_TARGET` / `IPHONEOS_DEPLOYMENT_TARGET` 27.0; Android API 37. Executables must link with
  the same minimum (`AppleMinOSVersion` 27.0), or Apple's ld warns about objects built for a newer OS.
- `WGPU_NATIVE_VERSION=v29.0.1.1`, which wgpu-native compiles into `wgpuGetVersion()`.

## Web: Emscripten

A static library is not linked by rustc, so the Rust side needs no Emscripten; what must match is the
final link, which the .NET SDK does with the Emscripten its `wasm-tools` workload bundles (package 6.0.2,
`emcc` reports 6.0.3). `tests/run.sh wasm32-unknown-emscripten` links with exactly that toolchain (the SDK's
pack, with the SDK's frozen cache) and runs the program in the SDK's node; it passes with and without
`-fwasm-exceptions` (the library has no unwinding). No C is compiled into the library, so no Emscripten
headers are involved. The web library is named `fuju_native.a` because the SDK takes a `NativeFileReference`'s
module name from its file name.

## Using it from .NET

Import `native/build/Fuju.Native.targets` in the executable's project. It maps the RID to the target, adds
`DirectPInvoke fuju_native`, `NativeLibrary` (the archive) and the system libraries from
`out/<target>/linker-args.txt` as `LinkerArg` for Native AOT, and `NativeFileReference` for `browser-wasm`.
With `FujuNativeRequired=true` it stops the build with the `build.sh` command if the library is missing; otherwise a
missing library links as nothing, so that a program calling none of it builds without it. `FujuNativeRequired` is
true by default on Linux (set here: the platform itself needs the library) and, through `src/Fuju/build/Fuju.targets`,
on every system while accessibility is on (`FujuAccessibility`, true by default), because the core links AccessKit
from the library; so in practice it is true unless an application turns accessibility off on macOS or Windows. Applications of the repository get it through `src/Fuju/build/Fuju.targets` (imported by
`src/Fuju.Platform.targets`), which also holds the `FujuSvgText=false` switch (the `-notext` variant). For JIT
runs on macOS and Windows it links the archive into `libfuju_native.dylib` / `fuju_native.dll` next to the program
(`link-shared.ps1` on Windows); on Linux `Fuju.Linux.targets` does that. It sets `AppleMinOSVersion` 27.0 where a
project sets none (see below). `FujuNativeVariant=<name>` links `out/variants/<target>-<name>/`. Bindings use
`[LibraryImport("fuju_native")]` on every platform. A program that references
nothing from the library keeps none of it; the system libraries in `linker-args.txt` then only add load commands, which
`-Wl,-dead_strip_dylibs` (passed by `Fuju.Apple.targets`) removes.

Per platform: osx-arm64, ios-arm64 and iossimulator-arm64 (Native AOT without the iOS workload), linux-arm64/linux-x64, linux-bionic-arm64 (Android), win-x64 and browser-wasm are
mapped. Apple executables need `AppleMinOSVersion` 27.0 (the library's deployment target; .NET's default is
14.0 on macOS and 13.0 on iOS, which makes ld warn).

## Tests

`tests/run.sh <target>` (see its header for where each target runs). `tests/smoke.c` checks: resvg renders
an SVG and two pixels are right; an AccessKit node keeps its role and label, and the platform adapter's entry
points link; HarfRust shapes "AA" with a test font and draws the glyph outline through Skrifa; wgpu-native
reports its version and creates an instance; JPEG, WebP and GIF decode, and bad input or a short buffer is
refused. It also fails if the linker reports a duplicate symbol or a CRT conflict.

## Known issues

- `panic = "abort"`: a bug that panics inside any component (for example a decoder on malformed input) ends
  the process. Unwinding would not help: a panic cannot cross the C ABI either way.
- resvg-capi 0.50.0 does not compile with `text` but without `system-fonts`; the web set enables
  `system-fonts` too (fonts load from Emscripten's virtual file system; there are no system fonts, and
  `resvg_options_load_system_fonts` does nothing in that library: `patches/resvg.patch`).
- Duplicates left in the graph by upstream version requirements: `miniz_oxide` 0.8 (flate2, SVGZ) and 0.9
  (png); on Linux also `roxmltree` 0.20 (fontconfig-parser) next to 0.21 (usvg), and three `hashbrown`
  versions (only instantiated code is kept, so the cost is small).
