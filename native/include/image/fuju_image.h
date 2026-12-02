/*
 * C API of the image decoders in Fuju's native library (Linux only; other platforms use the system's).
 *
 *   JPEG  zune-jpeg 0.5.15   feature image-jpeg
 *   WebP  image-webp 0.2.4   feature image-webp
 *   GIF   gif 0.14.2         feature image-gif
 *
 * These decoders have no C API upstream; this one only translates to theirs (native/fuju-native/src/image.rs).
 * No colour management: ICC profiles and EXIF orientation are ignored. Pixels are 8 bits per channel,
 * rows top to bottom, no padding between rows, straight (not premultiplied) alpha.
 *
 * Every function returns FUJU_IMAGE_OK or a negative status. Input buffers are only read; functions that
 * create a decoder borrow `data`, which must stay valid and unchanged until the matching _free.
 * Decoders are not thread-safe; different decoders may be used on different threads.
 */
#ifndef FUJU_IMAGE_H
#define FUJU_IMAGE_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#define FUJU_IMAGE_OK                 0
#define FUJU_IMAGE_INVALID_ARGUMENT (-1)
#define FUJU_IMAGE_DECODE_ERROR     (-2)
#define FUJU_IMAGE_BUFFER_TOO_SMALL (-3)
#define FUJU_IMAGE_NO_MORE_FRAMES   (-4)

typedef struct FujuImageInfo {
    uint32_t width;
    uint32_t height;
    uint32_t channels;    /* bytes per pixel the decode function writes: 3 (RGB) or 4 (RGBA) */
    uint32_t frame_count; /* 1 for a still image; 0 if the format does not say (GIF) */
    uint32_t loop_count;  /* 0 = forever, otherwise the number of plays; 1 for a still image */
} FujuImageInfo;

/* ---- JPEG: output is always RGBA (alpha 255), whatever the file's colour model (grey, YCbCr, CMYK). */
int fuju_jpeg_read_info(const uint8_t *data, size_t len, FujuImageInfo *info);
/* out_len >= width * height * 4 */
int fuju_jpeg_decode_rgba(const uint8_t *data, size_t len, uint8_t *out, size_t out_len);

/* ---- WebP: output is RGB (channels 3) or RGBA (channels 4), as the file stores it. */
int fuju_webp_read_info(const uint8_t *data, size_t len, FujuImageInfo *info);
/* A still image, or the first frame of an animation. out_len == width * height * channels. */
int fuju_webp_decode(const uint8_t *data, size_t len, uint8_t *out, size_t out_len);

typedef struct FujuWebpAnimation FujuWebpAnimation;
/* NULL with *status = FUJU_IMAGE_INVALID_ARGUMENT if the image is not animated. status may be NULL. */
FujuWebpAnimation *fuju_webp_animation_new(const uint8_t *data, size_t len, int *status);
int fuju_webp_animation_info(const FujuWebpAnimation *animation, FujuImageInfo *info);
/* The next frame composited onto the canvas: out_len == width * height * channels. */
int fuju_webp_animation_next_frame(FujuWebpAnimation *animation, uint8_t *out, size_t out_len, uint32_t *duration_ms);
void fuju_webp_animation_reset(FujuWebpAnimation *animation);
void fuju_webp_animation_free(FujuWebpAnimation *animation);

/* ---- GIF: frames are RGBA rectangles of the canvas; the caller composites them according to `dispose`. */
typedef struct FujuGifDecoder FujuGifDecoder;

typedef struct FujuGifFrame {
    uint32_t left;
    uint32_t top;
    uint32_t width;
    uint32_t height;
    uint32_t delay_cs; /* hundredths of a second */
    uint32_t dispose;  /* 0 unspecified, 1 keep, 2 restore to background, 3 restore to previous */
} FujuGifFrame;

FujuGifDecoder *fuju_gif_decoder_new(const uint8_t *data, size_t len, int *status);
/* Canvas size, channels 4, frame_count 0 (unknown until read), loop_count. */
int fuju_gif_decoder_info(const FujuGifDecoder *decoder, FujuImageInfo *info);
/* Moves to the next frame; FUJU_IMAGE_NO_MORE_FRAMES after the last. */
int fuju_gif_decoder_next_frame(FujuGifDecoder *decoder, FujuGifFrame *frame);
/* The current frame's pixels: out_len >= frame.width * frame.height * 4. Transparent pixels have alpha 0. */
int fuju_gif_decoder_read_frame(FujuGifDecoder *decoder, uint8_t *out, size_t out_len);
void fuju_gif_decoder_free(FujuGifDecoder *decoder);

#ifdef __cplusplus
}
#endif

#endif /* FUJU_IMAGE_H */
