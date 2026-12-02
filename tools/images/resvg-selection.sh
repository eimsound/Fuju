#!/bin/sh
# Copies a representative selection of resvg's own test suite (SVG files and their reference PNGs) into
# tests/data/resvg/, for tests/Fuju.Native.Tests/Imaging/ResvgSuiteTests.cs, which renders each through the
# framework's binding and compares it with the reference as resvg's integration tests do (300 pixels wide).
#
#   sh native/fetch.sh && sh tools/images/resvg-selection.sh
#
# Source: resvg v0.50.0 (the commit native/fetch.sh pins), crates/resvg/tests/tests/, MIT or Apache-2.0
# (LICENSE-MIT is copied alongside). Each selected SVG uses no external file or system font.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
suite=$root/native/third_party/resvg/crates/resvg/tests/tests
out=$root/tests/data/resvg
[ -d "$suite" ] || { echo "resvg sources missing: run sh native/fetch.sh" >&2; exit 1; }
rm -rf "$out"
mkdir -p "$out"
cp "$root/native/third_party/resvg/LICENSE-MIT" "$out/LICENSE-MIT"
for rel in \
    shapes/path/A \
    shapes/polygon/simple-case \
    painting/fill-rule/evenodd \
    painting/marker/inheritance-1 \
    painting/mix-blend-mode/color \
    painting/opacity/50percent \
    paint-servers/linearGradient/attributes-via-xlink-href-complex-order \
    paint-servers/radialGradient/attributes-via-xlink-href-complex-order \
    paint-servers/pattern/attributes-via-xlink-href \
    masking/clipPath/clip-path-on-child-with-transform \
    masking/mask/color-interpolation=linearRGB \
    filters/feColorMatrix/type=luminanceToAlpha \
    filters/feDropShadow/hsla-color \
    filters/feGaussianBlur/complex-transform \
    structure/style/combined-selectors \
    structure/use/cSS-rules \
    structure/transform/direct-transform \
    structure/svg/background-color-with-viewbox; do
    name=$(echo "$rel" | tr '/' '-')
    cp "$suite/$rel.svg" "$out/$name.svg"
    cp "$suite/$rel.png" "$out/$name.png"
done
ls "$out" | grep -c '\.svg$'
