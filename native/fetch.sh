#!/bin/sh
# Fetches the pinned sources of the C-API crates into third_party/ and applies the patches in patches/.
#
#   sh native/fetch.sh            (build.sh runs it; safe to run again, it only verifies what is there)
#
# Every source is pinned by a cryptographic identity, not by a tag name alone:
#   git sources   the commit (and submodule commits) the tag pointed to when it was pinned
#   crates.io     the sha256 of the .crate file, as published in the crates.io index
#
# Why a fetch step at all: each of these crates declares `crate-type = ["cdylib", "staticlib"]` (no rlib),
# so Cargo cannot link it into another crate. The change made to them is that one line, set to ["rlib"],
# and, in wgpu-native and wgpu-hal (which Cargo.toml's [patch.crates-io] puts in place of the crates.io
# copy), Fuju's Vulkan interop, and in two AccessKit adapters (put in place the same way) a wrong role name each;
# see patches/README.md. Everything else (their dependency lists, features,
# build scripts) is used exactly as published. All other crates come from crates.io through Cargo.lock.
set -eu

here=$(cd "$(dirname "$0")" && pwd)
tp=$here/third_party
mkdir -p "$tp"

# The pins: one line each, fetched below with git_source or crate_source. upstream.sh reads them, and the source and
# patch lines below, to report what upstream has done since (patches/README.md, "Upstream").
# name | url | tag | commit
WGPU_NATIVE="wgpu-native https://github.com/gfx-rs/wgpu-native.git v29.0.1.1 6aed50955d934ac36049ba8d002034841633ae02"
WGPU_HEADERS_COMMIT=673658bc2bd70ec39fc55ebe6bb0173cf6d0a603
ACCESSKIT_C="accesskit-c https://github.com/AccessKit/accesskit-c.git 0.24.0 ce2ce6f463609c61b96f4b35bb7d85b609c15f1c"
RESVG="resvg https://github.com/linebender/resvg.git v0.51.0 b923c756ac3fbbbac9d456a1485bdd8158438b7f"
# name | version | sha256 of the .crate file
HARFRUST_CAPI="harfrust_capi 0.16.2 539e2386261d977b85c8e11c2fb5b847964c3ed07ecdbcf600e851345ea4eee8"
WGPU_HAL="wgpu-hal 29.0.4 97ace1c17727311c22a46e4e3faf56ea6de81af99dcc839bdfb54857b94d448d"
# The versions Cargo.lock holds; each must move with accesskit-c (patches/README.md).
ACCESSKIT_MACOS="accesskit_macos 0.27.3 1b39619ee890fc2143aea1eb3463c27a7bbf345c8d26d3e95ccb7493f1fa70e8"
ACCESSKIT_WINDOWS="accesskit_windows 0.35.3 2cf48dbd04039df6029473f97881c7302010896ff48fa1d967422f312f44a12c"

die() { echo "fetch.sh: $*" >&2; exit 1; }

# The sources byte for byte as published, wherever git is set to convert line endings (Git for Windows'
# core.autocrlf): the patches are made against them.
export GIT_CONFIG_COUNT=1 GIT_CONFIG_KEY_0=core.autocrlf GIT_CONFIG_VALUE_0=false

# git_source <name> <url> <tag> <commit>: a shallow clone of the tag, checked against the commit.
git_source() {
    name=$1 url=$2 tag=$3 commit=$4
    dir=$tp/$name
    if [ ! -d "$dir/.git" ]; then
        git clone --quiet --depth 1 --branch "$tag" -c advice.detachedHead=false "$url" "$dir"
    fi
    [ "$(cd "$dir" && git rev-parse HEAD)" = "$commit" ] || die "$dir is not at $commit ($name $tag); delete $dir and run again"
}

# crate_source <name> <version> <sha256>: the published .crate, checked against its index checksum.
crate_source() {
    name=$1 version=$2 sum=$3
    dir=$tp/$name-$version
    [ -d "$dir" ] && return 0
    file=$tp/$name-$version.crate
    [ -f "$file" ] || curl -sSfL -A "fuju-native-fetch" -o "$file" "https://static.crates.io/crates/$name/$name-$version.crate"
    if command -v shasum >/dev/null; then actual=$(shasum -a 256 "$file"); else actual=$(sha256sum "$file"); fi
    actual=${actual%% *}
    [ "$actual" = "$sum" ] || { rm -f "$file"; die "$name $version: sha256 $actual, expected $sum"; }
    tar -xzf "$file" -C "$tp"
    rm -f "$file"
    # A plain directory, not a repository: make it one so that patches apply and drift is detectable.
    (cd "$dir" && git init --quiet && git add -A && git -c user.name=fetch -c user.email=fetch@localhost commit --quiet -m "$name $version as published")
}

# patch_source <dir> <patch>: applies the patch once; refuses a tree with any other change.
patch_source() {
    dir=$1 patch=$2
    if (cd "$dir" && git apply --reverse --check "$patch" 2>/dev/null); then
        # Already applied: the tree must hold exactly the patch.
        [ "$(cd "$dir" && git diff HEAD --stat | tail -1)" = "$(cd "$dir" && git apply --stat "$patch" | tail -1)" ] \
            || die "$dir has changes besides $(basename "$patch"); delete $dir and run again"
        return 0
    fi
    [ -z "$(cd "$dir" && git status --porcelain --untracked-files=no)" ] || die "$dir has local changes; delete $dir and run again"
    # Applied to the index as well, so that the check above sees the patch's new files in git diff HEAD.
    (cd "$dir" && git apply --index "$patch") || die "cannot apply $(basename "$patch") to $dir"
}

set -- $WGPU_NATIVE; git_source "$@"
(cd "$tp/wgpu-native" && { git submodule update --init --depth 1 ffi/webgpu-headers >/dev/null 2>&1 || git submodule update --init ffi/webgpu-headers; })
[ "$(cd "$tp/wgpu-native/ffi/webgpu-headers" && git rev-parse HEAD)" = "$WGPU_HEADERS_COMMIT" ] || die "webgpu-headers is not at $WGPU_HEADERS_COMMIT"
patch_source "$tp/wgpu-native" "$here/patches/wgpu-native.patch"

set -- $ACCESSKIT_C; git_source "$@"
patch_source "$tp/accesskit-c" "$here/patches/accesskit-c.patch"

set -- $RESVG; git_source "$@"
patch_source "$tp/resvg" "$here/patches/resvg.patch"

set -- $HARFRUST_CAPI; crate_source "$@"
patch_source "$tp/harfrust_capi-0.16.2" "$here/patches/harfrust_capi.patch"

set -- $WGPU_HAL; crate_source "$@"
patch_source "$tp/wgpu-hal-29.0.4" "$here/patches/wgpu-hal.patch"

set -- $ACCESSKIT_MACOS; crate_source "$@"
patch_source "$tp/accesskit_macos-0.27.3" "$here/patches/accesskit_macos.patch"

set -- $ACCESSKIT_WINDOWS; crate_source "$@"
patch_source "$tp/accesskit_windows-0.35.3" "$here/patches/accesskit_windows.patch"
