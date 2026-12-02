//! The single native library Fuju links on each platform.
//!
//! This crate contains no framework logic. It links other projects' C APIs into one static library so
//! that the Rust standard library is present once and the whole library is optimised together:
//!
//! | Feature    | C API (header under `native/include/`)                 | Exported symbols    |
//! |------------|--------------------------------------------------------|---------------------|
//! | `wgpu`     | wgpu-native (`wgpu/webgpu.h`, `wgpu/wgpu.h`)           | `wgpu*`             |
//! | `harfrust` | HarfRust's `harfrust_capi` (`harfrust/hr.h`, ...)      | `hr_*`              |
//! | `accesskit`| `accesskit-c` (`accesskit/accesskit.h`)                | `accesskit_*`       |
//! | `resvg`    | resvg's C API (`resvg/resvg.h`)                        | `resvg_*`           |
//! | `image-*`  | this crate's `image` module (`image/fuju_image.h`)     | `fuju_jpeg_*`, ...  |
//!
//! The upstream crates define their functions as `#[unsafe(no_mangle)] extern "C"`; naming each crate
//! with `extern crate` is all it takes to link them (an unreferenced dependency is not linked at all).
//! The only code of our own is the image decoders' C API (they have none upstream).

#[cfg(feature = "wgpu")]
extern crate wgpu_native as _;

#[cfg(feature = "harfrust")]
extern crate harfrust_c as _;

#[cfg(feature = "accesskit")]
extern crate accesskit_c as _;

#[cfg(feature = "resvg")]
extern crate resvg_capi as _;

#[cfg(any(feature = "image-jpeg", feature = "image-webp", feature = "image-gif"))]
pub mod image;
