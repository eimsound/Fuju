#!/bin/sh
# Makes the PNG files the decoder tests add to PngSuite (tests/data/pngsuite/extra/), with ImageMagick 7.
# PngSuite has no iCCP, eXIf or APNG files.
#
#   sh tools/images/make-png-extra.sh && python3 -I tools/images/pngsuite_references.py
#
#   iccp-p3.png        64 x 16 gradients tagged with Display P3 (ICC v4, parametric curves)
#   iccp-adobe.png     the same tagged with Adobe RGB (1998) (ICC v2, gamma curves)
#   iccp-srgb.png      the same with the system's sRGB profile, which ImageMagick writes as sRGB + gAMA chunks: unchanged
#   iccp-p3-16.png     the P3 file at 16 bits per channel
#   iccp-gray.png      a 64 x 16 grey gradient tagged with Generic Gray Gamma 2.2
#   exif-6.png         32 x 16 (red left, blue right, green 4 x 4 at the top left) with eXIf orientation 6
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
out=$root/tests/data/pngsuite/extra
mkdir -p "$out"
profiles=/System/Library/ColorSync/Profiles
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

magick -size 16x64 gradient:'rgb(255,0,0)-rgb(0,0,0)' -rotate 90 \
       -size 16x64 gradient:'rgb(0,255,0)-rgb(0,0,40)' -rotate 90 -append \
       -size 64x8 gradient:'rgb(30,60,250)-rgb(250,240,200)' -append -crop 64x16+0+0 +repage "$tmp/base.png"
magick "$tmp/base.png" +profile "*" -define png:exclude-chunks=date,time -profile "$profiles/Display P3.icc" PNG24:"$out/iccp-p3.png"
magick "$tmp/base.png" +profile "*" -define png:exclude-chunks=date,time -profile "$profiles/AdobeRGB1998.icc" PNG24:"$out/iccp-adobe.png"
magick "$tmp/base.png" +profile "*" -define png:exclude-chunks=date,time -profile "$profiles/sRGB Profile.icc" PNG24:"$out/iccp-srgb.png"
magick "$tmp/base.png" +profile "*" -define png:exclude-chunks=date,time -depth 16 -profile "$profiles/Display P3.icc" PNG48:"$out/iccp-p3-16.png"
magick -size 16x64 gradient:white-black -rotate 90 -colorspace Gray +profile "*" -define png:exclude-chunks=date,time -profile "$profiles/Generic Gray Gamma 2.2 Profile.icc" "$out/iccp-gray.png"

magick -size 16x16 xc:'rgb(255,0,0)' -size 16x16 xc:'rgb(0,0,255)' +append \
    -fill 'rgb(0,255,0)' -draw 'rectangle 0,0 3,3' -strip PNG24:"$tmp/orient.png"
python3 -I - "$tmp/orient.png" "$out/exif-6.png" <<'EOF'
import struct, sys, zlib
data = open(sys.argv[1], "rb").read()
tiff = b"MM" + struct.pack(">HI", 42, 8) + struct.pack(">H", 1) + struct.pack(">HHI", 0x0112, 3, 1) + struct.pack(">HH", 6, 0) + struct.pack(">I", 0)
chunk = struct.pack(">I", len(tiff)) + b"eXIf" + tiff + struct.pack(">I", zlib.crc32(b"eXIf" + tiff) & 0xFFFFFFFF)
ihdr_end = 8 + 8 + 13 + 4
open(sys.argv[2], "wb").write(data[:ihdr_end] + chunk + data[ihdr_end:])
EOF
for f in "$out"/*.png; do printf '%s: ' "$(basename "$f")"; magick identify -format '%[channels] %[depth]\n' "$f"; done
