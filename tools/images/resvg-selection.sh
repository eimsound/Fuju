#!/bin/sh
# Copies a selection of resvg's own test suite (SVG files and their reference PNGs) into tests/data/resvg/, for
# tests/Fuju.Tests/Imaging/ResvgSuiteTests.cs, which renders each through the framework's binding and compares it
# with the reference as resvg's integration tests do (300 pixels wide).
#
#   sh native/fetch.sh && sh tools/images/resvg-selection.sh
#
# Source: resvg v0.50.0 (the commit native/fetch.sh pins), crates/resvg/tests/tests/, MIT or Apache-2.0
# (LICENSE-MIT is copied alongside). Taken: the first four files (by name) of each directory below whose SVG uses no
# text, no external file and no font, so that the result does not depend on the fonts installed.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
suite=$root/native/third_party/resvg/crates/resvg/tests/tests
out=$root/tests/data/resvg
[ -d "$suite" ] || { echo "resvg sources missing: run sh native/fetch.sh" >&2; exit 1; }
rm -rf "$out"
mkdir -p "$out"
cp "$root/native/third_party/resvg/LICENSE-MIT" "$out/LICENSE-MIT"
for dir in shapes/rect shapes/circle shapes/ellipse shapes/line shapes/path shapes/polygon \
           painting/fill painting/fill-rule painting/stroke painting/stroke-dasharray painting/stroke-linejoin \
           painting/stroke-linecap painting/opacity painting/marker painting/mix-blend-mode \
           paint-servers/linearGradient paint-servers/radialGradient paint-servers/pattern \
           masking/clipPath masking/mask filters/feGaussianBlur filters/feColorMatrix filters/feDropShadow \
           structure/style structure/transform structure/use structure/svg; do
    [ -d "$suite/$dir" ] || continue
    n=0
    for svg in $(ls "$suite/$dir"/*.svg | sort); do
        png=${svg%.svg}.png
        [ -f "$png" ] || continue
        if grep -q -E '<text|<image|xlink:href="[^#]|href="[^#]|font|@import|url\([^#]' "$svg"; then continue; fi
        name=$(echo "$dir" | tr '/' '-')-$(basename "${svg%.svg}")
        cp "$svg" "$out/$name.svg"
        cp "$png" "$out/$name.png"
        n=$((n + 1))
        [ $n -ge 4 ] && break
    done
done
ls "$out" | grep -c '\.svg$'
