#!/bin/sh
# Makes the small image corpus the decoder tests share (tests/data/images/), with ImageMagick 7 and Python 3.
#
#   sh tools/images/make-corpus.sh
#
# Every image is synthetic, so its expected pixels are known without another decoder; the tests state them.
#   quadrants.png      64 x 48 RGBA: red, green, blue, white at alpha 128 (top left, top right, bottom left, bottom right)
#   quadrants.jpg      the same, opaque (the fourth quadrant white), quality 95, no chroma subsampling, no profile
#   orient-1.jpg ...   32 x 16 stored pixels: red left half, blue right half, a green 4 x 4 block at the stored
#   orient-8.jpg       top-left corner; EXIF orientation 1 to 8. Upright, orientations 5 to 8 are 16 x 32.
#   p3.jpg             16 x 16 of Display P3 (200, 100, 50) with the Display P3 profile; quality 100
#   gray.jpg           16 x 16 grey 128, one channel
#   cmyk.jpg           16 x 16 CMYK (0, 255, 255, 0), which is red
#   anim.gif           16 x 16, 3 frames (red 100 ms, green 200 ms, blue 300 ms), looping forever; frame 2 covers
#                      only the left half and keeps frame 1, so it shows green left, red right
#   anim.png           APNG: red 100 ms, green 200 ms, blue 300 ms (whole frames), looping forever
#   anim.webp          animated WebP of the same three whole frames, looping forever
#   still.webp         quadrants.png as a lossless WebP
#   truncated.png      quadrants.png cut in half (decoders must fail cleanly)
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
out=$root/tests/data/images
mkdir -p "$out"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
profiles=/System/Library/ColorSync/Profiles

magick -size 32x24 xc:'rgb(255,0,0)' -size 32x24 xc:'rgb(0,255,0)' +append "$tmp/top.png"
magick -size 32x24 xc:'rgb(0,0,255)' -size 32x24 xc:'rgba(255,255,255,0.50196)' +append "$tmp/bottom.png"
magick "$tmp/top.png" "$tmp/bottom.png" -append -strip PNG32:"$out/quadrants.png"
magick "$out/quadrants.png" -background white -alpha remove -strip -quality 95 -sampling-factor 1x1 "$out/quadrants.jpg"

magick -size 16x16 xc:'rgb(255,0,0)' -size 16x16 xc:'rgb(0,0,255)' +append \
    -fill 'rgb(0,255,0)' -draw 'rectangle 0,0 3,3' "$tmp/orient.png"
for o in 1 2 3 4 5 6 7 8; do
    magick "$tmp/orient.png" -strip -quality 100 -sampling-factor 1x1 "$out/orient-$o.jpg"
    if [ $((o % 2)) = 0 ]; then order=II; else order=MM; fi
    python3 -I "$root/tools/images/exif_orientation.py" "$out/orient-$o.jpg" $o $order
done

magick -size 16x16 xc:'rgb(200,100,50)' -strip -profile "$profiles/Display P3.icc" -quality 100 -sampling-factor 1x1 "$out/p3.jpg"
magick -size 16x16 xc:'gray(128)' -strip -colorspace Gray -quality 100 "$out/gray.jpg"
magick -size 16x16 xc:'cmyk(0,255,255,0)' -strip -quality 100 "$out/cmyk.jpg"

magick -size 16x16 xc:red "$tmp/f1.png"
magick -size 16x16 xc:lime "$tmp/f2.png"
magick -size 16x16 xc:blue "$tmp/f3.png"
magick -dispose none -delay 10 "$tmp/f1.png" -delay 20 \( -size 8x16 xc:lime -repage 16x16+0+0 \) -delay 30 "$tmp/f3.png" -loop 0 "$out/anim.gif"
magick -delay 10 "$tmp/f1.png" -delay 20 "$tmp/f2.png" -delay 30 "$tmp/f3.png" -define webp:lossless=true -loop 0 "$out/anim.webp"
# APNG written by hand: ffmpeg rounds the delays to its time base and ImageMagick writes none (see apng.py).
python3 -I "$root/tools/images/apng.py" "$out/anim.png"
magick "$out/quadrants.png" -define webp:lossless=true "$out/still.webp"
size=$(wc -c < "$out/quadrants.png")
head -c $((size / 2)) "$out/quadrants.png" > "$out/truncated.png"
ls -l "$out"
