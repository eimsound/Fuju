//! C API for the image decoders (zune-jpeg, image-webp, gif), which have none of their own.
//!
//! The functions only translate between C and each decoder's own API: no colour management, no
//! compositing of animation frames, no allocation that the decoder does not do itself. Declarations and
//! the contract are in `native/include/image/fuju_image.h`; keep the two in step.
//!
//! Every function checks its pointers and sizes and returns a status instead of panicking on bad input.
//! The library is built with `panic = "abort"`, so a panic inside a decoder (a decoder bug) ends the
//! process; that is the same for every component and is documented in `native/README.md`.

#![allow(clippy::missing_safety_doc)]

use core::ffi::c_int;
use core::slice;

pub const FUJU_IMAGE_OK: c_int = 0;
pub const FUJU_IMAGE_INVALID_ARGUMENT: c_int = -1;
pub const FUJU_IMAGE_DECODE_ERROR: c_int = -2;
pub const FUJU_IMAGE_BUFFER_TOO_SMALL: c_int = -3;
pub const FUJU_IMAGE_NO_MORE_FRAMES: c_int = -4;

/// Image header data. Layout shared with `FujuImageInfo` in fuju_image.h.
#[repr(C)]
pub struct FujuImageInfo {
    pub width: u32,
    pub height: u32,
    /// Bytes per pixel of what the decode function writes: 3 (RGB) or 4 (RGBA).
    pub channels: u32,
    /// 1 for a still image.
    pub frame_count: u32,
    /// 0 = forever; otherwise how many times the animation plays. 1 for a still image.
    pub loop_count: u32,
}

unsafe fn input<'a>(data: *const u8, len: usize) -> Option<&'a [u8]> {
    if data.is_null() || len == 0 { None } else { Some(unsafe { slice::from_raw_parts(data, len) }) }
}

unsafe fn output<'a>(out: *mut u8, len: usize) -> Option<&'a mut [u8]> {
    if out.is_null() { None } else { Some(unsafe { slice::from_raw_parts_mut(out, len) }) }
}

// ---------------------------------------------------------------------------------------------- JPEG

#[cfg(feature = "image-jpeg")]
mod jpeg {
    use super::*;
    use zune_core::bytestream::ZCursor;
    use zune_core::colorspace::ColorSpace;
    use zune_core::options::DecoderOptions;
    use zune_jpeg::JpegDecoder;

    fn decoder(data: &[u8]) -> JpegDecoder<ZCursor<&[u8]>> {
        // new_fast: the platform's SIMD paths (speed over size). RGBA output for every JPEG colour model.
        let options = DecoderOptions::new_fast().jpeg_set_out_colorspace(ColorSpace::RGBA);
        JpegDecoder::new_with_options(ZCursor::new(data), options)
    }

    /// Reads the header. `channels` is always 4: decoding writes RGBA with alpha 255.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_jpeg_read_info(data: *const u8, len: usize, info: *mut FujuImageInfo) -> c_int {
        let Some(data) = (unsafe { input(data, len) }) else { return FUJU_IMAGE_INVALID_ARGUMENT };
        if info.is_null() {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        }
        let mut d = decoder(data);
        if d.decode_headers().is_err() {
            return FUJU_IMAGE_DECODE_ERROR;
        }
        let Some((w, h)) = d.dimensions() else { return FUJU_IMAGE_DECODE_ERROR };
        unsafe {
            *info = FujuImageInfo { width: w as u32, height: h as u32, channels: 4, frame_count: 1, loop_count: 1 };
        }
        FUJU_IMAGE_OK
    }

    /// Decodes into `out`: width * height * 4 bytes, rows top to bottom, RGBA, straight alpha (255).
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_jpeg_decode_rgba(data: *const u8, len: usize, out: *mut u8, out_len: usize) -> c_int {
        let (Some(data), Some(out)) = (unsafe { input(data, len) }, unsafe { output(out, out_len) }) else {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        };
        let mut d = decoder(data);
        if d.decode_headers().is_err() {
            return FUJU_IMAGE_DECODE_ERROR;
        }
        match d.output_buffer_size() {
            Some(n) if n <= out.len() => {}
            Some(_) => return FUJU_IMAGE_BUFFER_TOO_SMALL,
            None => return FUJU_IMAGE_DECODE_ERROR,
        }
        match d.decode_into(out) {
            Ok(()) => FUJU_IMAGE_OK,
            Err(_) => FUJU_IMAGE_DECODE_ERROR,
        }
    }
}

// ---------------------------------------------------------------------------------------------- WebP

#[cfg(feature = "image-webp")]
mod webp {
    use super::*;
    use image_webp::{DecodingError, LoopCount, WebPDecoder};
    use std::io::{BufRead, Cursor, Seek};

    type Decoder = WebPDecoder<Cursor<&'static [u8]>>;

    fn info_of<R: BufRead + Seek>(d: &WebPDecoder<R>) -> FujuImageInfo {
        let (width, height) = d.dimensions();
        FujuImageInfo {
            width,
            height,
            channels: if d.has_alpha() { 4 } else { 3 },
            frame_count: if d.is_animated() { d.num_frames() } else { 1 },
            loop_count: match d.loop_count() {
                LoopCount::Forever => 0,
                LoopCount::Times(n) => n.get() as u32,
            },
        }
    }

    /// Reads the header: size, RGB or RGBA (`channels`), frame and loop count.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_webp_read_info(data: *const u8, len: usize, info: *mut FujuImageInfo) -> c_int {
        let Some(data) = (unsafe { input(data, len) }) else { return FUJU_IMAGE_INVALID_ARGUMENT };
        if info.is_null() {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        }
        match WebPDecoder::new(Cursor::new(data)) {
            Ok(d) => {
                unsafe { *info = info_of(&d) };
                FUJU_IMAGE_OK
            }
            Err(_) => FUJU_IMAGE_DECODE_ERROR,
        }
    }

    /// Decodes a still image (or the first frame of an animation) into `out`: exactly
    /// width * height * channels bytes, rows top to bottom, RGB or RGBA with straight alpha.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_webp_decode(data: *const u8, len: usize, out: *mut u8, out_len: usize) -> c_int {
        let (Some(data), Some(out)) = (unsafe { input(data, len) }, unsafe { output(out, out_len) }) else {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        };
        let Ok(mut d) = WebPDecoder::new(Cursor::new(data)) else { return FUJU_IMAGE_DECODE_ERROR };
        match d.output_buffer_size() {
            Some(n) if n == out.len() => {}
            Some(n) if n > out.len() => return FUJU_IMAGE_BUFFER_TOO_SMALL,
            Some(_) => return FUJU_IMAGE_INVALID_ARGUMENT,
            None => return FUJU_IMAGE_DECODE_ERROR,
        }
        match d.read_image(out) {
            Ok(()) => FUJU_IMAGE_OK,
            Err(_) => FUJU_IMAGE_DECODE_ERROR,
        }
    }

    /// An animation decoder. It borrows `data`, which must stay valid until fuju_webp_animation_free.
    pub struct FujuWebpAnimation(Decoder);

    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_webp_animation_new(data: *const u8, len: usize, status: *mut c_int) -> *mut FujuWebpAnimation {
        let set = |s: c_int| {
            if !status.is_null() {
                unsafe { *status = s };
            }
        };
        let Some(data) = (unsafe { input(data, len) }) else {
            set(FUJU_IMAGE_INVALID_ARGUMENT);
            return core::ptr::null_mut();
        };
        // SAFETY: the C contract keeps `data` alive for the decoder's lifetime.
        let data: &'static [u8] = unsafe { core::mem::transmute(data) };
        match WebPDecoder::new(Cursor::new(data)) {
            Ok(d) if d.is_animated() => {
                set(FUJU_IMAGE_OK);
                Box::into_raw(Box::new(FujuWebpAnimation(d)))
            }
            Ok(_) => {
                set(FUJU_IMAGE_INVALID_ARGUMENT);
                core::ptr::null_mut()
            }
            Err(_) => {
                set(FUJU_IMAGE_DECODE_ERROR);
                core::ptr::null_mut()
            }
        }
    }

    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_webp_animation_info(a: *const FujuWebpAnimation, info: *mut FujuImageInfo) -> c_int {
        if a.is_null() || info.is_null() {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        }
        unsafe { *info = info_of(&(*a).0) };
        FUJU_IMAGE_OK
    }

    /// Writes the next composited frame (the whole canvas, width * height * channels bytes) and its
    /// duration in milliseconds. FUJU_IMAGE_NO_MORE_FRAMES after the last frame; see fuju_webp_animation_reset.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_webp_animation_next_frame(
        a: *mut FujuWebpAnimation,
        out: *mut u8,
        out_len: usize,
        duration_ms: *mut u32,
    ) -> c_int {
        let Some(out) = (unsafe { output(out, out_len) }) else { return FUJU_IMAGE_INVALID_ARGUMENT };
        if a.is_null() {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        }
        let d = unsafe { &mut (*a).0 };
        match d.output_buffer_size() {
            Some(n) if n == out.len() => {}
            Some(n) if n > out.len() => return FUJU_IMAGE_BUFFER_TOO_SMALL,
            _ => return FUJU_IMAGE_INVALID_ARGUMENT,
        }
        match d.read_frame(out) {
            Ok(ms) => {
                if !duration_ms.is_null() {
                    unsafe { *duration_ms = ms };
                }
                FUJU_IMAGE_OK
            }
            Err(DecodingError::NoMoreFrames) => FUJU_IMAGE_NO_MORE_FRAMES,
            Err(_) => FUJU_IMAGE_DECODE_ERROR,
        }
    }

    /// Starts the animation again from its first frame.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_webp_animation_reset(a: *mut FujuWebpAnimation) {
        if !a.is_null() {
            unsafe { (*a).0.reset_animation() };
        }
    }

    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_webp_animation_free(a: *mut FujuWebpAnimation) {
        if !a.is_null() {
            drop(unsafe { Box::from_raw(a) });
        }
    }
}

// ----------------------------------------------------------------------------------------------- GIF

#[cfg(feature = "image-gif")]
mod gif_api {
    use super::*;
    use gif::{ColorOutput, DecodeOptions, Decoder, Repeat};

    /// One frame's placement on the canvas. Layout shared with `FujuGifFrame` in fuju_image.h.
    #[repr(C)]
    pub struct FujuGifFrame {
        pub left: u32,
        pub top: u32,
        pub width: u32,
        pub height: u32,
        /// In hundredths of a second, as stored in the file.
        pub delay_cs: u32,
        /// 0 = unspecified, 1 = keep, 2 = restore to background, 3 = restore to previous.
        pub dispose: u32,
    }

    /// A GIF decoder. It borrows `data`, which must stay valid until fuju_gif_decoder_free.
    pub struct FujuGifDecoder(Decoder<&'static [u8]>);

    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_gif_decoder_new(data: *const u8, len: usize, status: *mut c_int) -> *mut FujuGifDecoder {
        let set = |s: c_int| {
            if !status.is_null() {
                unsafe { *status = s };
            }
        };
        let Some(data) = (unsafe { input(data, len) }) else {
            set(FUJU_IMAGE_INVALID_ARGUMENT);
            return core::ptr::null_mut();
        };
        // SAFETY: the C contract keeps `data` alive for the decoder's lifetime.
        let data: &'static [u8] = unsafe { core::mem::transmute(data) };
        let mut options = DecodeOptions::new();
        options.set_color_output(ColorOutput::RGBA);
        match options.read_info(data) {
            Ok(d) => {
                set(FUJU_IMAGE_OK);
                Box::into_raw(Box::new(FujuGifDecoder(d)))
            }
            Err(_) => {
                set(FUJU_IMAGE_DECODE_ERROR);
                core::ptr::null_mut()
            }
        }
    }

    /// The logical screen: width, height, channels 4 (frames are RGBA), loop count. `frame_count` is 0:
    /// a GIF does not say how many frames it has until they are read.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_gif_decoder_info(d: *const FujuGifDecoder, info: *mut FujuImageInfo) -> c_int {
        if d.is_null() || info.is_null() {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        }
        let d = unsafe { &(*d).0 };
        unsafe {
            *info = FujuImageInfo {
                width: d.width() as u32,
                height: d.height() as u32,
                channels: 4,
                frame_count: 0,
                loop_count: match d.repeat() {
                    Repeat::Infinite => 0,
                    Repeat::Finite(n) => n as u32 + 1,
                },
            };
        }
        FUJU_IMAGE_OK
    }

    /// Advances to the next frame and describes it. FUJU_IMAGE_NO_MORE_FRAMES after the last one.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_gif_decoder_next_frame(d: *mut FujuGifDecoder, frame: *mut FujuGifFrame) -> c_int {
        if d.is_null() || frame.is_null() {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        }
        match unsafe { (*d).0.next_frame_info() } {
            Ok(Some(f)) => {
                unsafe {
                    *frame = FujuGifFrame {
                        left: f.left as u32,
                        top: f.top as u32,
                        width: f.width as u32,
                        height: f.height as u32,
                        delay_cs: f.delay as u32,
                        dispose: f.dispose as u32,
                    };
                }
                FUJU_IMAGE_OK
            }
            Ok(None) => FUJU_IMAGE_NO_MORE_FRAMES,
            Err(_) => FUJU_IMAGE_DECODE_ERROR,
        }
    }

    /// Decodes the current frame's pixels into `out`: frame width * height * 4 bytes, RGBA, transparent
    /// pixels have alpha 0. The caller composes frames onto the canvas according to `dispose`.
    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_gif_decoder_read_frame(d: *mut FujuGifDecoder, out: *mut u8, out_len: usize) -> c_int {
        let Some(out) = (unsafe { output(out, out_len) }) else { return FUJU_IMAGE_INVALID_ARGUMENT };
        if d.is_null() {
            return FUJU_IMAGE_INVALID_ARGUMENT;
        }
        let d = unsafe { &mut (*d).0 };
        let needed = d.buffer_size();
        if out.len() < needed {
            return FUJU_IMAGE_BUFFER_TOO_SMALL;
        }
        match d.read_into_buffer(&mut out[..needed]) {
            Ok(()) => FUJU_IMAGE_OK,
            Err(_) => FUJU_IMAGE_DECODE_ERROR,
        }
    }

    #[unsafe(no_mangle)]
    pub unsafe extern "C" fn fuju_gif_decoder_free(d: *mut FujuGifDecoder) {
        if !d.is_null() {
            drop(unsafe { Box::from_raw(d) });
        }
    }
}
