# Patches to fetched sources

`fetch.sh` applies these to the pinned checkouts in `third_party/` and refuses a tree with any other change.

| Patch | Change | Why | Drop when | Drop check |
|---|---|---|---|---|
| `wgpu-native.patch`: crate type | `[lib] crate-type = ["cdylib", "staticlib"]` → `["rlib"]` | A crate without an rlib cannot be linked into another crate; Cargo has no way to override a dependency's crate type. With only `rlib`, Cargo also stops building the dependency's own cdylib and staticlib. | wgpu-native publishes a library crate (or lists `rlib`) | `rlib Cargo.toml` |
| `wgpu-native.patch`: Vulkan interop | adds `src/fuju_vulkan.rs` (the functions of `include/wgpu/fuju_vulkan.h`), `ash` for Linux and Android, and on Android has `wgpuAdapterRequestDevice` open the device through `fuju_vulkan::request_device` | The Android renderer draws a decoder's hardware buffers with Vulkan on wgpu's device: it needs the Vulkan objects, whose wgpu-native handles keep them private, and the device made with `VK_ANDROID_external_memory_android_hardware_buffer`, `VK_EXT_queue_family_foreign` and `VK_KHR_external_semaphore_fd`, which wgpu does not enable. | wgpu-native exposes its handles' hal objects and a device callback (or wgpu imports hardware buffers itself) | by hand |
| `accesskit-c.patch`: crate type | same | same | accesskit-c lists `rlib` | `rlib Cargo.toml` |
| `harfrust_capi.patch`: crate type | same (crates.io 0.16.2) | same | harfrust_capi lists `rlib` (its manifest says rlib was left out on purpose: combined with C outputs it suppresses LTO for them) | `rlib Cargo.toml` |
| `resvg.patch`: crate type | same, for `crates/c-api` | same | resvg's C API lists `rlib` | `rlib crates/c-api/Cargo.toml` |
| `resvg.patch`: usvg backport | in `crates/usvg/Cargo.toml`, `harfrust` 0.15.0 → 0.16.1 and `skrifa` 0.49.0 → 0.50.0 | Upstream commit `1938e970a6` ("Upgrade harfrust to 0.16 and skrifa to 0.50", 2026-11-23, manifest only, no source change), released after 0.50.0. Without it, SVG text would bring a second HarfRust, Skrifa and read-fonts into every library that also exports HarfRust (Linux, Android, web). | a resvg release contains `1938e970a6` (0.51.0) | `contains 1938e970a643b0585dea33f47b3a33d85f5f8b36` |
| `resvg.patch`: system fonts on the web | `resvg_options_load_system_fonts` does nothing on Emscripten | Lets `Fuju` ask for the system's fonts on every platform without asking which one it runs on: a browser has none, and fontdb's search for them does not run there. | resvg's C API, or fontdb's `load_system_fonts`, does nothing on Emscripten itself | by hand |
| `wgpu-hal.patch`: Y'CbCr conversion | (crates.io 29.0.4, through `[patch.crates-io]` in `Cargo.toml`) enables `samplerYcbcrConversion` where the physical device supports it | Reading a hardware buffer of the driver's own format takes a sampler Y'CbCr conversion, which needs the feature enabled; wgpu 29 fills the feature's struct with the feature off (the line was commented out upstream) and never chains it to the device's create info, and the device callback cannot reach it. The patch sets the feature and chains the struct. | wgpu-hal enables the feature (with `TEXTURE_FORMAT_NV12` or always) and chains it | `has src/vulkan/adapter.rs ^[^/]*\.sampler_ycbcr_conversion\(` `has src/vulkan/adapter.rs Some\(ref mut [a-z_]+\) = self\.sampler_ycbcr_conversion` |
| `accesskit_macos.patch`: heading role | (crates.io 0.27.2, through `[patch.crates-io]` in `Cargo.toml`) `Role::Heading` → the role `AXHeading` instead of `Heading` | `Heading` is no NSAccessibility role, so VoiceOver would not take a heading for one or reach it with its headings rotor; `AXHeading` is the role WebKit and Chromium give a heading, and the one this adapter already gives `Role::DocSubtitle`. Unfixed in 0.27.3 and on AccessKit's main (`d86ab45`, 2026-12-11). No upstream issue or pull request: the owner chose not to file one. | accesskit_macos maps `Role::Heading` to `AXHeading` | `has src/node.rs Role::Heading => ns_string!\("AXHeading"\)` |
| `accesskit_windows.patch`: mark role | (crates.io 0.35.2, through `[patch.crates-io]` in `Cargo.toml`) `Role::Mark` → the ARIA role `mark` instead of `marker` in `UIA_AriaRolePropertyId` | ARIA has no role `marker`; `mark` is ARIA 1.3's role for highlighted text, the one Chromium gives `<mark>`. Unfixed in 0.35.3 and on AccessKit's main (`d86ab45`). No upstream issue or pull request: the owner chose not to file one. | accesskit_windows maps `Role::Mark` to `mark` | `has src/node.rs Role::Mark => Some\("mark"\)` |

Each row is one change a patch makes. The Drop check is what `../upstream.sh` looks for on the newest upstream release
to tell that the change can go: one or more backquoted terms, all of which must hold, or `by hand` where no file says
it (the Drop when sentence is then listed for a person at every new release). The terms, read in the release's tree:

- `rlib <manifest>`: the manifest's `[lib]` builds an rlib (its `crate-type` lists `rlib` or `lib`, or it has none).
- `has <file> <pattern>`: a line of the file matches the extended regular expression (`grep -E`; no `|`, the table's
  separator).
- `contains <commit>`: the release (a git source's tag) contains the upstream commit, given in full.

A check must not hold at the pinned release; `upstream.sh` fails when one does, or when it cannot read one.

## Upstream

`.github/workflows/upstream.yml` runs `sh native/upstream.sh` every Monday and keeps one issue, "Native sources: …",
open while something needs a person: a release after a pinned one (with whether each patch applies to it, and the
by-hand Drop when conditions to read in it), a patch change whose Drop check holds, a pinned tag that moved or a
pinned crate that was yanked. The issue is closed when nothing does. Run it locally the same way; it needs git, curl,
jq and this repository's history, and changes nothing.

## Maintenance

Each crate-type hunk is one line and survives any release that keeps the `[lib]` table. The Vulkan interop is a file
of its own plus three short hunks in wgpu-native, and two short hunks in wgpu-hal; on a wgpu bump, check that
`fuju_vulkan.rs` still builds against the new `as_hal` functions, and re-fetch wgpu-hal at the version `Cargo.lock`
then holds. The two AccessKit patches are made against the adapter versions `Cargo.lock` holds for accesskit-c 0.23.2:
on an accesskit-c bump, re-create each against the version `Cargo.lock` then holds and update its version and sha256 in
`fetch.sh` and its path in `Cargo.toml`. On a version bump, re-create the patch (edit the line, `git diff > patches/<name>.patch`), update the pin
in `fetch.sh`, and rebuild every target. When a change can go, take it out of its patch and its row out of the table,
and delete a patch left with no change.

A new patch is applied by a `patch_source "$tp/<source directory>" "$here/patches/<name>.patch"` line of `fetch.sh`
and has a row in the table for each change it makes: the patch and a short name for the change, the change, why, the
Drop when sentence, and its Drop check (machine-checkable where a file of the release can say it, `by hand`
otherwise). A new source is pinned in `fetch.sh` by a `NAME="name url tag commit"` line fetched with `git_source`
(a tag of the form `v1.2.3` or `1.2.3`) or a `NAME="name version sha256"` line fetched with `crate_source`, and has a
patch. `upstream.sh` fails on a source, a patch or a row that is not so.
