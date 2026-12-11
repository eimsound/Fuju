# Patches to fetched sources

`fetch.sh` applies these to the pinned checkouts in `third_party/` and refuses a tree with any other change.

| Patch | Change | Why | Drop when |
|---|---|---|---|
| `wgpu-native.patch` | `[lib] crate-type = ["cdylib", "staticlib"]` → `["rlib"]` | A crate without an rlib cannot be linked into another crate; Cargo has no way to override a dependency's crate type. With only `rlib`, Cargo also stops building the dependency's own cdylib and staticlib. | wgpu-native publishes a library crate (or lists `rlib`) |
| `accesskit-c.patch` | same | same | accesskit-c lists `rlib` |
| `harfrust_capi.patch` | same (crates.io 0.16.2) | same | harfrust_capi lists `rlib` (its manifest says rlib was left out on purpose: combined with C outputs it suppresses LTO for them) |
| `resvg.patch` | same for `crates/c-api`; in `crates/usvg/Cargo.toml` `harfrust` 0.15.0 → 0.16.1, `skrifa` 0.49.0 → 0.50.0; and `resvg_options_load_system_fonts` does nothing on Emscripten | The third lets `Fuju` ask for the system's fonts on every platform without asking which one it runs on: a browser has none. The second hunk is upstream commit `1938e970a6` ("Upgrade harfrust to 0.16 and skrifa to 0.50", 2026-11-23, manifest only, no source change), released after 0.50.0. Without it, SVG text would bring a second HarfRust, Skrifa and read-fonts into every library that also exports HarfRust (Linux, Android, web). | resvg 0.51 |
| `wgpu-native.patch` (continued) | adds `src/fuju_vulkan.rs` (the functions of `include/wgpu/fuju_vulkan.h`), `ash` for Linux and Android, and on Android has `wgpuAdapterRequestDevice` open the device through `fuju_vulkan::request_device` | The Android renderer draws a decoder's hardware buffers with Vulkan on wgpu's device: it needs the Vulkan objects, whose wgpu-native handles keep them private, and the device made with `VK_ANDROID_external_memory_android_hardware_buffer`, `VK_EXT_queue_family_foreign` and `VK_KHR_external_semaphore_fd`, which wgpu does not enable. | wgpu-native exposes its handles' hal objects and a device callback (or wgpu imports hardware buffers itself) |
| `wgpu-hal.patch` (crates.io 29.0.4, through `[patch.crates-io]` in `Cargo.toml`) | enables `samplerYcbcrConversion` where the physical device supports it | Reading a hardware buffer of the driver's own format takes a sampler Y'CbCr conversion, which needs the feature enabled; wgpu 29 fills the feature's struct with the feature off (the line was commented out upstream) and never chains it to the device's create info, and the device callback cannot reach it. The patch sets the feature and chains the struct. | wgpu-hal enables the feature (with `TEXTURE_FORMAT_NV12` or always) |

Maintenance: each crate-type hunk is one line and survives any release that keeps the `[lib]` table. The Vulkan
interop is a file of its own plus three short hunks in wgpu-native, and two short hunks in wgpu-hal; on a wgpu bump, check
that `fuju_vulkan.rs` still builds against the new `as_hal` functions, and re-fetch wgpu-hal at the version
`Cargo.lock` then holds. On a
version bump, re-create the patch (edit the line, `git diff > patches/<name>.patch`), update the pin in
`fetch.sh`, and rebuild every target.
