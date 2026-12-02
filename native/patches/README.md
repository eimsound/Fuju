# Patches to fetched sources

`fetch.sh` applies these to the pinned checkouts in `third_party/` and refuses a tree with any other change.

| Patch | Change | Why | Drop when |
|---|---|---|---|
| `wgpu-native.patch` | `[lib] crate-type = ["cdylib", "staticlib"]` → `["rlib"]` | A crate without an rlib cannot be linked into another crate; Cargo has no way to override a dependency's crate type. With only `rlib`, Cargo also stops building the dependency's own cdylib and staticlib. | wgpu-native publishes a library crate (or lists `rlib`) |
| `accesskit-c.patch` | same | same | accesskit-c lists `rlib` |
| `harfrust_capi.patch` | same (crates.io 0.16.2) | same | harfrust_capi lists `rlib` (its manifest says rlib was left out on purpose: combined with C outputs it suppresses LTO for them) |
| `resvg.patch` | same for `crates/c-api`; and in `crates/usvg/Cargo.toml` `harfrust` 0.15.0 → 0.16.1, `skrifa` 0.49.0 → 0.50.0 | The second hunk is upstream commit `1938e970a6` ("Upgrade harfrust to 0.16 and skrifa to 0.50", 2026-11-23, manifest only, no source change), released after 0.50.0. Without it, SVG text would bring a second HarfRust, Skrifa and read-fonts into every library that also exports HarfRust (Linux, Android, web). | resvg 0.51 |

Maintenance: each crate-type hunk is one line and survives any release that keeps the `[lib]` table. On a
version bump, re-create the patch (edit the line, `git diff > patches/<name>.patch`), update the pin in
`fetch.sh`, and rebuild every target.
