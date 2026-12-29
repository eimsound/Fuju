#!/bin/sh
# Builds everything CI keeps of Fuju's native library for one target, then links and runs its smoke test.
#
#   sh native/build-all.sh <target>
#
# Builds the target's library and its notext variant (build.sh), and for aarch64-apple-darwin the images variant (the
# macOS set plus the Linux image decoders, which the tests use), one after another: build.sh builds every feature set
# of a target in the one target directory, whose lock serialises cargo, and copies the library from the same path for
# each. Then tests/run.sh; for aarch64-apple-ios-sim it links only: no workflow boots a simulator.
set -eu
target=$1
cd "$(dirname "$0")/.."
sh native/build.sh "$target"
sh native/build.sh "$target" notext
if [ "$target" = aarch64-apple-darwin ]; then
    FEATURES=macos,image-jpeg,image-webp,image-gif OUT=native/out/variants/aarch64-apple-darwin-images \
        sh native/build.sh aarch64-apple-darwin
fi
if [ "$target" = aarch64-apple-ios-sim ]; then export LINK_ONLY=1; fi
sh native/tests/run.sh "$target"
