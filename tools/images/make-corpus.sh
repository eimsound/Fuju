#!/bin/sh
# Makes the small image corpus the decoder tests share (tests/data/images/), with ImageMagick 7 and Python 3.
#
#   sh tools/images/make-corpus.sh
#
#   quadrants.png      64 x 48 RGBA: red, green, blue, white at alpha 128 (top left, top right, bottom left, bottom right)
#   quadrants.jpg      the same, opaque (the fourth quadrant white), quality 95, no chroma subsampling, no profile
#   anim.gif           16 x 16, 3 frames (red 100 ms, green 200 ms, blue 300 ms), looping forever; frame 2 covers
#                      only the left half and keeps frame 1, so it shows green left, red right
#   anim.png           APNG: red 100 ms, green 200 ms, blue 300 ms (whole frames), looping forever
#   truncated.png      quadrants.png cut in half (decoders must fail cleanly)
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
out=$root/tests/data/images
mkdir -p "$out"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

magick -size 32x24 xc:'rgb(255,0,0)' -size 32x24 xc:'rgb(0,255,0)' +append "$tmp/top.png"
magick -size 32x24 xc:'rgb(0,0,255)' -size 32x24 xc:'rgba(255,255,255,0.50196)' +append "$tmp/bottom.png"
magick "$tmp/top.png" "$tmp/bottom.png" -append -strip PNG32:"$out/quadrants.png"
magick "$out/quadrants.png" -background white -alpha remove -strip -quality 95 -sampling-factor 1x1 "$out/quadrants.jpg"

magick -size 16x16 xc:red "$tmp/f1.png"
magick -size 16x16 xc:blue "$tmp/f3.png"
magick -dispose none -delay 10 "$tmp/f1.png" -delay 20 \( -size 8x16 xc:lime -repage 16x16+0+0 \) -delay 30 "$tmp/f3.png" -loop 0 "$out/anim.gif"
# APNG written by hand: ffmpeg rounds the delays to its time base and ImageMagick writes none (see apng.py).
python3 -I "$root/tools/images/apng.py" "$out/anim.png"
size=$(wc -c < "$out/quadrants.png")
head -c $((size / 2)) "$out/quadrants.png" > "$out/truncated.png"
ls -l "$out"
