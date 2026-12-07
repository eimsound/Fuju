#!/bin/sh
# Prints the key of the native library's cache: a hash of the files it is built from as the commit records them (the
# library's sources, Cargo's files, the build and fetch scripts, the patches, the headers, the smoke test, and this
# action, which names the variants), so that the same commit gives the same key on every system, whatever the
# checkout's line endings, and nothing a build writes (native/out, native/tests/out) changes it.
set -eu
cd "$(git rev-parse --show-toplevel)"
LC_ALL=C git ls-tree -r HEAD -- native/Cargo.toml native/Cargo.lock native/rust-toolchain.toml native/build.sh \
    native/fetch.sh native/patches native/fuju-native native/include native/tests .github/actions/native \
    | git hash-object --stdin
