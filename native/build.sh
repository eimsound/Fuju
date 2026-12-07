#!/bin/sh
# Builds Fuju's native library for one target.
#
#   sh native/build.sh <target>                 the platform's component set (see fuju-native/Cargo.toml)
#   sh native/build.sh <target> notext          the same set without SVG <text> (resvg instead of resvg-text), into
#                                               out/variants/<target>-notext/: what FujuSvgText=false links
#   FEATURES=... OUT=... sh native/build.sh <t> another feature set (the tests' "images" variant)
#
# Targets: aarch64-apple-darwin  aarch64-apple-ios  aarch64-apple-ios-sim  aarch64-unknown-linux-gnu
#          x86_64-unknown-linux-gnu  aarch64-linux-android  x86_64-linux-android  x86_64-pc-windows-msvc  wasm32-unknown-emscripten
#
# Result: out/<target>/libfuju_native.a (fuju_native.lib for MSVC) and out/<target>/manifest.txt.
#
# Runs where the target is built, natively, without containers:
#   Apple targets                 macOS with Xcode
#   *-unknown-linux-gnu           Linux of the target's architecture, with clang and libclang (bindgen)
#   x86_64-pc-windows-msvc        macOS, Linux or Windows: a static library is never linked, so no MSVC is needed
#   *-linux-android               macOS or Linux with the Android NDK
#   wasm32-unknown-emscripten     any of them
# Everywhere: rustup (the toolchain and target of rust-toolchain.toml are checked), curl and a POSIX shell.
# README.md has the details.
#
# Environment: FEATURES, OUT (default out/<target>), NDK (auto-detected if unset), ANDROID_API (default 30),
# KEEP_GOING=1 (do not stop on a failed check; report only).
set -eu

here=$(cd "$(dirname "$0")" && pwd)
target=${1:?usage: build.sh <target> [notext]}
variant=${2:-}
die() { echo "build.sh: $*" >&2; exit 1; }

case "$target" in
    aarch64-apple-darwin)       preset=macos ;;
    aarch64-apple-ios|aarch64-apple-ios-sim) preset=ios ;;
    x86_64-pc-windows-msvc)     preset=windows ;;
    aarch64-unknown-linux-gnu|x86_64-unknown-linux-gnu) preset=linux ;;
    aarch64-linux-android|x86_64-linux-android) preset=android ;;
    wasm32-unknown-emscripten)  preset=web ;;
    *) die "unknown target $target" ;;
esac
case "$variant" in
    "") default_features=$preset default_out=$here/out/$target ;;
    notext)
        case "$preset" in
            macos|windows) default_features=harfrust-paint,accesskit,resvg ;;
            ios)     default_features=accesskit,resvg ;;
            linux)   default_features=wgpu,harfrust-paint,accesskit,resvg,image-jpeg,image-webp,image-gif ;;
            android) default_features=wgpu,harfrust-paint,accesskit,resvg ;;
            web)     default_features=harfrust-paint,resvg ;;
        esac
        default_out=$here/out/variants/$target-notext ;;
    *) die "unknown variant $variant" ;;
esac
features=${FEATURES:-$default_features}
out=${OUT:-$default_out}
# The web library is fuju_native.a: the .NET browser SDK takes the P/Invoke module name from the file name.
case "$target" in *-windows-msvc) libname=fuju_native.lib ;; wasm32-*) libname=fuju_native.a ;; *) libname=libfuju_native.a ;; esac

# The toolchain named in rust-toolchain.toml, explicitly: an exported RUSTUP_TOOLCHAIN (such as
# RUSTUP_TOOLCHAIN=stable) would otherwise override the file.
toolchain=$(sed -n 's/^channel = "\(.*\)"$/\1/p' "$here/rust-toolchain.toml")
export RUSTUP_TOOLCHAIN=$toolchain

# ------------------------------------------------------------------------------------- toolchain checks
cargo=$(rustup which cargo)
rustc_vv=$(rustup run "$toolchain" rustc -vV)
rust_release=$(echo "$rustc_vv" | sed -n 's/^release: //p')
rust_commit=$(echo "$rustc_vv" | sed -n 's/^commit-hash: //p')
[ "$rust_release" = "$toolchain" ] || die "rustc is $rust_release, rust-toolchain.toml says $toolchain"
rustup target list --toolchain "$toolchain" --installed | grep -qx "$target" \
    || die "Rust target $target is not installed: rustup target add --toolchain $toolchain $target"

sh "$here/fetch.sh"

# ------------------------------------------------------------------------------------- per-target environment
# wgpu-native reads its version from this at compile time (option_env!); without it wgpuGetVersion() is 0.
# Upstream's release pipeline takes it from the git tag; it must match the tag pinned in fetch.sh.
export WGPU_NATIVE_VERSION=v29.0.1.1
# Deployment targets: the project only supports the newest OS releases (macOS 27, iOS 27, Android 17 = API 37).
extra_flags=""
case "$target" in
    *-apple-darwin) export MACOSX_DEPLOYMENT_TARGET=27.0 ;;
    *-apple-ios*)   export IPHONEOS_DEPLOYMENT_TARGET=27.0 ;;
    *-linux-android)
        case "$(uname -s)" in
            Darwin) host_tag=darwin-x86_64 ;;
            Linux)  host_tag=linux-x86_64 ;;
            *)      die "Android builds are only supported on macOS and Linux hosts" ;;
        esac
        ndk=${NDK:-${ANDROID_NDK_HOME:-${ANDROID_NDK_ROOT:-}}}
        if [ -z "$ndk" ]; then
            for base in "${ANDROID_HOME:-}" "${ANDROID_SDK_ROOT:-}" "$HOME/Library/Android/sdk" "$HOME/Android/Sdk"; do
                [ -n "$base" ] || continue
                latest=$(ls -d "$base"/ndk/* 2>/dev/null | sort -V | tail -1 || true)
                if [ -n "$latest" ]; then ndk=$latest; break; fi
            done
        fi
        [ -n "$ndk" ] && [ -d "$ndk" ] || die "Android NDK not found (set NDK or ANDROID_NDK_HOME)"
        api=${ANDROID_API:-30}
        ndk_sysroot=$ndk/toolchains/llvm/prebuilt/$host_tag/sysroot
        ndk_bin=$ndk/toolchains/llvm/prebuilt/$host_tag/bin
        ndk_cc=$ndk_bin/${target}${api}-clang
        [ -x "$ndk_cc" ] || die "NDK clang not found: $ndk_cc (set NDK or ANDROID_API)"
        # bindgen (wgpu-native's build.rs) parses webgpu.h with the target's headers; cc-rs, if any crate
        # compiles C, uses the NDK's clang.
        ndk_clang_res=$(ls -d "$ndk/toolchains/llvm/prebuilt/$host_tag/lib/clang/"* 2>/dev/null | sort -V | tail -1 || true)
        export BINDGEN_EXTRA_CLANG_ARGS="--target=${target}${api} --sysroot=$ndk_sysroot${ndk_clang_res:+ -resource-dir $ndk_clang_res}"
        case "$target" in
            aarch64-linux-android)
                export CC_aarch64_linux_android=$ndk_cc
                export AR_aarch64_linux_android=$ndk_bin/llvm-ar
                export CARGO_TARGET_AARCH64_LINUX_ANDROID_LINKER=$ndk_cc ;;
            x86_64-linux-android)
                export CC_x86_64_linux_android=$ndk_cc
                export AR_x86_64_linux_android=$ndk_bin/llvm-ar
                export CARGO_TARGET_X86_64_LINUX_ANDROID_LINKER=$ndk_cc ;;
        esac ;;
    x86_64-unknown-linux-gnu)
        # The x64 baseline of Fuju's release builds is x86-64-v3 (AVX2, BMI1/2, FMA, LZCNT, MOVBE, F16C), the
        # managed code's too (src/Fuju/build/Fuju.ReleaseOptimisation.props): an executable needs it to start in any case.
        extra_flags="-Ctarget-cpu=x86-64-v3" ;;
    x86_64-pc-windows-msvc)
        # The static CRT (libcmt), as the Native AOT runtime libraries use, so the link has no CRT conflict
        # (LNK4098); Native AOT then forces the UCRT to be the DLL. x86-64-v3 as above.
        extra_flags="-Ctarget-feature=+crt-static -Ctarget-cpu=x86-64-v3" ;;
    wasm32-unknown-emscripten)
        # The .NET browser runtime is built with SIMD (WasmEnableSIMD defaults to true), so browsers that run
        # it support simd128; resvg/tiny-skia and HarfRust use it when the feature is on. .NET 11 also links
        # with -fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0 (new exnref EH), so Rust code must match instead of
        # emitting legacy try/catch_all instructions.
        extra_flags="-Ctarget-feature=+simd128 -Cllvm-args=-wasm-use-legacy-eh=false" ;;
esac

# ------------------------------------------------------------------------------------- path remapping
# Download first: the registry directories must exist when the remapping rules are made.
(cd "$here" && "$cargo" fetch --locked --target "$target" >/dev/null)

# Panic messages and file!() carry source paths. Without remapping they hold the builder's home directory
# (and user name), and every machine produces a different binary. The last matching rule wins.
cargo_home=${CARGO_HOME:-$HOME/.cargo}
sysroot=$(rustup run "$toolchain" rustc --print sysroot)
remap="--remap-path-prefix=$here/=native/"
remap="$remap --remap-path-prefix=$here/third_party/=third_party/"
for d in "$cargo_home"/registry/src/*/; do
    [ -d "$d" ] && remap="$remap --remap-path-prefix=$d="
done
remap="$remap --remap-path-prefix=$cargo_home/git/checkouts/=git/"
[ -z "${ndk:-}" ] || remap="$remap --remap-path-prefix=$ndk/=ndk/"
# With the rust-src component installed, std paths of inlined generics resolve into the sysroot.
remap="$remap --remap-path-prefix=$sysroot/lib/rustlib/src/rust/=/rustc/$rust_commit/"

flags=$remap
[ -z "$extra_flags" ] || flags="$flags $extra_flags"
# CARGO_ENCODED_RUSTFLAGS: unit-separated, so paths with spaces survive; applies to target crates only
# (with --target, build scripts and proc macros are built without these flags).
CARGO_ENCODED_RUSTFLAGS=$(printf '%s' "$flags" | tr ' ' '\037')
export CARGO_ENCODED_RUSTFLAGS

# ------------------------------------------------------------------------------------- build
target_dir=$here/target
start=$(date +%s)
log=$(mktemp)
# The workspace profile (Cargo.toml) gives opt-level 3, fat LTO, 1 codegen unit, panic=abort.
# --print native-static-libs: what the final link needs besides the library (recorded in the manifest).
status=0
(cd "$here" && "$cargo" rustc --locked --release -p fuju-native --lib --target "$target" \
    --target-dir "$target_dir" --no-default-features --features "$features" \
    -- --print native-static-libs) > "$log" 2>&1 || status=$?
grep -v -E '^ +(Compiling|Checking|Downloaded|Downloading) ' "$log" >&2 || true
[ "$status" = 0 ] || die "cargo failed ($status)"
end=$(date +%s)
nsl_file=$target_dir/$target/release/native-static-libs-$(printf '%s' "$features" | tr ',' '+').txt
if grep -q 'native-static-libs:' "$log"; then
    sed -n 's/^note: native-static-libs: //p' "$log" | tail -1 > "$nsl_file"
fi
rm -f "$log"
[ -f "$nsl_file" ] || die "no native-static-libs line; remove $target_dir/$target/release and rebuild"

mkdir -p "$out"
built_name=$libname; case "$target" in wasm32-*) built_name=libfuju_native.a ;; esac
cp "$target_dir/$target/release/$built_name" "$out/$libname"
lib=$out/$libname

if [ "$target" = wasm32-unknown-emscripten ]; then
    # Prebuilt compiler_builtins objects in rust-std contain legacy-EH opcodes and duplicate symbols
    # (fmod, memcmp, strlen, __multi3, ...) already provided by Emscripten's libc and libcompiler_rt.
    # Strip them with llvm-ar (which preserves the wasm archive symbol table).
    llvm_ar=""
    for candidate in "$(command -v llvm-ar 2>/dev/null || true)" \
        "$sysroot"/lib/rustlib/*/bin/llvm-ar \
        "$(dirname "$(command -v dotnet 2>/dev/null || echo /missing)")"/packs/Microsoft.NET.Runtime.Emscripten.*.Sdk.*/*/tools/bin/llvm-ar \
        "${DOTNET_ROOT:-/missing}"/packs/Microsoft.NET.Runtime.Emscripten.*.Sdk.*/*/tools/bin/llvm-ar; do
        if [ -n "$candidate" ] && [ -x "$candidate" ]; then
            llvm_ar=$candidate
            break
        fi
    done
    [ -n "$llvm_ar" ] || die "llvm-ar not found to strip legacy-EH compiler_builtins members from $libname"
    cb_members=$("$llvm_ar" t "$lib" | grep '^compiler_builtins-' || true)
    if [ -n "$cb_members" ]; then
        # shellcheck disable=SC2086
        "$llvm_ar" d "$lib" $cb_members
    fi
fi

# ------------------------------------------------------------------------------------- checks
failed=0
fail() { echo "build.sh: CHECK FAILED: $*" >&2; failed=1; }

# No local paths or user names in the binary.
leaks=$(LC_ALL=C grep -a -o -E "(/Users/|/home/|/root/|$HOME/|$cargo_home/|$here/)[^\"[:cntrl:]]{0,60}" "$lib" | sort -u | head -5 || true)
[ -z "$leaks" ] || fail "local paths in $libname: $leaks"

# Headers in include/ must be the ones of the sources built.
tp=$here/third_party
for pair in "wgpu/wgpu.h:wgpu-native/ffi/wgpu.h" "wgpu/webgpu.h:wgpu-native/ffi/webgpu-headers/webgpu.h" \
            "harfrust/hr.h:harfrust_capi-0.16.2/include/hr.h" "harfrust/hr-draw.h:harfrust_capi-0.16.2/include/hr-draw.h" \
            "harfrust/hr-paint.h:harfrust_capi-0.16.2/include/hr-paint.h" "accesskit/accesskit.h:accesskit-c/include/accesskit.h" \
            "resvg/resvg.h:resvg/crates/c-api/resvg.h"; do
    cmp -s "$here/include/${pair%%:*}" "$tp/${pair#*:}" || fail "include/${pair%%:*} differs from third_party/${pair#*:}"
done

# ------------------------------------------------------------------------------------- linker arguments
# linker-args.txt: what a final link needs besides the library, one argument per line (MSBuild LinkerArg items,
# build/Fuju.Native.targets). rustc's list repeats entries; the libraries every C link already has
# (libSystem, which is also libc and libm, on Apple; libc everywhere) are left out.
case "$preset" in macos|ios) skip='-lSystem|-lc|-lm' ;; *) skip='-lc' ;; esac
# shellcheck disable=SC2046
printf '%s\n' $(cat "$nsl_file") \
    | awk '/^-framework$/ { getline f; k = "-framework " f } !/^-framework$/ { k = $0 } !seen[k]++ { print k }' \
    | grep -v -x -E -e "$skip" > "$out/linker-args.txt" || true

if [ "$preset" = android ]; then
    ver_script=$(mktemp)
    cat > "$ver_script" <<'EOF'
{
  global:
    wgpu*;
    fuju*;
    hr_*;
    accesskit_*;
    resvg_*;
  local:
    *;
};
EOF
    # shellcheck disable=SC2046
    "$ndk_cc" -shared -Wl,--gc-sections -Wl,-z,max-page-size=16384 -Wl,-soname,libfuju_native.so \
        -Wl,--version-script="$ver_script" -Wl,--whole-archive "$lib" -Wl,--no-whole-archive \
        $(cat "$out/linker-args.txt") -o "$out/libfuju_native.so"
    rm -f "$ver_script"
    "$ndk_bin/llvm-strip" --strip-unneeded "$out/libfuju_native.so"
    so_leaks=$(LC_ALL=C grep -a -o -E "(/Users/|/home/|/root/|$HOME/|$cargo_home/|$here/)[^\"[:cntrl:]]{0,60}" "$out/libfuju_native.so" | sort -u | head -5 || true)
    [ -z "$so_leaks" ] || fail "local paths in libfuju_native.so: $so_leaks"
fi

# ------------------------------------------------------------------------------------- manifest
lock=$here/Cargo.lock
ver() { awk -v n="$1" '$0=="name = \""n"\"" {getline; gsub(/version = |"/,""); print; exit}' "$lock"; }
sha() { if command -v shasum >/dev/null; then shasum -a 256 "$1" | cut -d' ' -f1; else sha256sum "$1" | cut -d' ' -f1; fi; }
{
    echo "fuju-native $(ver fuju-native) for $target"
    echo "library        $libname, $(wc -c < "$lib" | tr -d ' ') bytes, sha256 $(sha "$lib")"
    [ "$preset" = android ] && echo "shared         libfuju_native.so, $(wc -c < "$out/libfuju_native.so" | tr -d ' ') bytes, sha256 $(sha "$out/libfuju_native.so")"
    echo "features       $features"
    echo "built          $(date -u '+%Y-%m-%dT%H:%M:%SZ') on $(uname -s) $(uname -m), $((end - start)) s"
    echo "toolchain      rustc $rust_release ($rust_commit), $(echo "$rustc_vv" | sed -n 's/^LLVM version: /LLVM /p')"
    echo "profile        opt-level=3 lto=fat codegen-units=1 panic=abort debug=false incremental=false"
    [ "$preset" = linux ] && echo "               opt-level=z for AccessKit's AT-SPI side (zbus, zvariant, accesskit_unix, ...: Cargo.toml)"
    echo "rustflags      $extra_flags --remap-path-prefix for: native/, third_party/, CARGO_HOME registry and git, rustc sysroot"
    env | grep -E '^(MACOSX|IPHONEOS)_DEPLOYMENT_TARGET=' | sed 's/^/environment    /' || true
    [ -n "${BINDGEN_EXTRA_CLANG_ARGS:-}" ] && echo "bindgen        $(echo "$BINDGEN_EXTRA_CLANG_ARGS" | sed "s#$HOME#~#g")"
    echo "link with      $(cat "$nsl_file")"
    echo "Cargo.lock     sha256 $(sha "$lock")"
    echo "sources        wgpu-native v29.0.1.1 (6aed5095), webgpu-headers 673658bc; accesskit-c 0.23.2 (99023c87);"
    echo "               resvg v0.50.0 (5bdbae64); harfrust_capi 0.16.2 (crates.io, sha256 539e2386)"
    for p in "$here"/patches/*.patch; do echo "patch          $(basename "$p") sha256 $(sha "$p")"; done
    echo "versions (Cargo.lock; only those the features select are in the library):"
    for c in wgpu-core wgpu-hal naga wgpu-types harfrust read-fonts skrifa accesskit accesskit_consumer \
             accesskit_macos accesskit_ios accesskit_windows accesskit_unix accesskit_android resvg usvg tiny-skia \
             fontdb zune-jpeg image-webp gif png; do
        echo "               $c $(ver "$c")"
    done
} > "$out/manifest.txt"
cat "$out/manifest.txt"

if [ "$failed" = 1 ] && [ "${KEEP_GOING:-0}" != 1 ]; then exit 1; fi
