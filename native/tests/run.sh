#!/bin/sh
# Links out/<target>/ into tests/smoke.c, fails on any duplicate-symbol diagnostic of the linker, and runs
# the program, on the system it is started on:
#
#   aarch64-apple-darwin        macOS with Xcode: clang + Apple ld, run here
#   aarch64-apple-ios-sim       macOS with Xcode: run in a temporary simulator of the newest iOS (xcrun simctl spawn)
#   aarch64-apple-ios           macOS with Xcode: link only (no device)
#   *-unknown-linux-gnu         Linux with clang and lld: run here when the target is the host's architecture
#   aarch64-linux-android       the NDK's clang + lld; run on the emulator or device adb sees, if any
#   x86_64-pc-windows-msvc      Windows (a POSIX shell such as Git Bash) with the MSVC build tools: cl + link, run here
#   wasm32-unknown-emscripten   the Emscripten of the .NET SDK's wasm-tools workload, run in its node
#
#   sh native/tests/run.sh <target>
#
# Output: tests/out/<target>/smoke[.exe|.js].
set -eu
here=$(cd "$(dirname "$0")/.." && pwd)
target=${1:?usage: run.sh <target>}
die() { echo "run.sh: $*" >&2; exit 1; }

case "$target" in
    aarch64-apple-darwin|x86_64-pc-windows-msvc) components="harfrust paint resvg accesskit" ;;
    aarch64-apple-ios|aarch64-apple-ios-sim) components="resvg accesskit" ;;
    *-unknown-linux-gnu) components="wgpu harfrust paint accesskit resvg image" ;;
    aarch64-linux-android|x86_64-linux-android) components="wgpu harfrust paint accesskit resvg" ;;
    wasm32-unknown-emscripten) components="harfrust paint resvg" ;;
    *) die "unknown target $target" ;;
esac
lib_dir=${LIB_DIR:-$here/out/$target}
[ -f "$lib_dir/manifest.txt" ] || die "no library in $lib_dir (sh native/build.sh $target)"
nsl=$(sed -n 's/^link with *//p' "$lib_dir/manifest.txt")
# rustc's list repeats libraries (-lc twice, ...); Apple ld warns about that, so keep the first of each.
nsl=$(printf '%s\n' $nsl | awk '/^-framework$/{getline f; k="-framework " f} !/^-framework$/{k=$0} !seen[k]++{print k}' | tr '\n' ' ')

python=$(command -v python3 2>/dev/null || true)
if [ -z "$python" ] || ! "$python" -I -c "" >/dev/null 2>&1; then
    python=python
fi
"$python" -I "$here/tests/gen_data.py"
out=$here/tests/out/$target
mkdir -p "$out"
defs=""
for c in $components; do defs="$defs -DFUJU_TEST_$(echo "$c" | tr '[:lower:]' '[:upper:]')"; done
incs="-I$here/include -I$here/tests/out"
log=$out/link.log

check_link_log() {
    if grep -i -E 'duplicate symbol|multiple definition|LNK4006|LNK2005|LNK4098' "$log"; then die "linker reported duplicates or conflicts (see $log)"; fi
    [ ! -s "$log" ] || { echo "linker output ($log):"; cat "$log"; }
}

case "$target" in
# ------------------------------------------------------------------------------------------- Apple
aarch64-apple-darwin|aarch64-apple-ios|aarch64-apple-ios-sim)
    case "$target" in
        *-darwin)  sdk=macosx;          triple=arm64-apple-macos27.0 ;;
        *-ios)     sdk=iphoneos;        triple=arm64-apple-ios27.0 ;;
        *-ios-sim) sdk=iphonesimulator; triple=arm64-apple-ios27.0-simulator ;;
    esac
    exe=$out/smoke
    # The clang driver links libSystem (which is also libc and libm) itself.
    nsl=$(printf '%s\n' $nsl | grep -v -x -E -e '-lSystem|-lc|-lm' | tr '\n' ' ')
    libargs="$lib_dir/libfuju_native.a $nsl"
    # shellcheck disable=SC2086
    xcrun -sdk $sdk clang -target $triple -O2 $defs $incs "$here/tests/smoke.c" $libargs \
        -Wl,-dead_strip -o "$exe" 2> "$log" || { cat "$log"; die "link failed"; }
    check_link_log
    strip -x "$exe" 2>/dev/null || true
    case "$target" in
        *-darwin) "$exe" ;;
        *-ios-sim)
            # The newest iOS runtime of at least the version the program is built for, and an iPhone that runtime
            # runs. A machine that has just started (a build machine) lists a runtime only once it is mounted, and
            # which device types a runtime runs changes with the Xcode, so this waits for one and takes its device.
            min=$(echo "$triple" | sed 's/.*-ios\([0-9]*\).*/\1/')
            pick='import json, sys
r = [x for x in json.load(sys.stdin)["runtimes"] if x["platform"] == "iOS" and x["isAvailable"]]
r = [x for x in r if int(x["version"].split(".")[0]) >= int(sys.argv[1])]
r = [x for x in r if any(d["productFamily"] == "iPhone" for d in x["supportedDeviceTypes"])]
if r:
    x = max(r, key=lambda x: [int(p) for p in x["version"].split(".")])
    print(x["identifier"], next(d["identifier"] for d in x["supportedDeviceTypes"] if d["productFamily"] == "iPhone"))'
            tries=0
            until sim=$(xcrun simctl list runtimes -j | python3 -I -c "$pick" "$min") && [ -n "$sim" ]; do
                tries=$((tries + 1))
                [ "$tries" -lt 36 ] || { xcrun simctl list runtimes; die "no simulator runtime of iOS $min or later"; }
                sleep 5
            done
            runtime=${sim% *}
            udid=$(xcrun simctl create fuju-native-test "${sim#* }" "$runtime")
            trap 'xcrun simctl shutdown "$udid" >/dev/null 2>&1 || true; xcrun simctl delete "$udid" >/dev/null 2>&1 || true' EXIT
            xcrun simctl bootstatus "$udid" -b >/dev/null
            echo "simulator: $sim ($udid)"
            xcrun simctl spawn "$udid" "$exe" ;;
        *-ios) echo "run: no iOS device; link only" ;;
    esac ;;

# ------------------------------------------------------------------------------------------- Linux
*-unknown-linux-gnu)
    [ "$(uname -s)" = Linux ] || die "$target is linked on Linux"
    exe=$out/smoke
    # shellcheck disable=SC2086
    clang -O2 -fuse-ld=lld $defs $incs "$here/tests/smoke.c" "$lib_dir/libfuju_native.a" $nsl \
        -Wl,--gc-sections -o "$exe" 2> "$log" || { cat "$log"; die "link failed"; }
    check_link_log
    if [ "$(uname -m)" = "${target%%-*}" ]; then
        echo "run on: $(. /etc/os-release; echo "$PRETTY_NAME"), $(ldd --version | head -1)"
        "$exe"
    else
        echo "run: $target is not the host's architecture; link only"
    fi ;;

# ------------------------------------------------------------------------------------------- Android
aarch64-linux-android|x86_64-linux-android)
    case "$(uname -s)" in
        Darwin) host_tag=darwin-x86_64 ;;
        Linux)  host_tag=linux-x86_64 ;;
        *)      die "$target is linked on macOS or Linux" ;;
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
    bin=$ndk/toolchains/llvm/prebuilt/$host_tag/bin
    exe=$out/smoke
    libargs="$lib_dir/libfuju_native.a $nsl"
    # shellcheck disable=SC2086
    "$bin/${target}${api}-clang" -O2 $defs $incs "$here/tests/smoke.c" $libargs \
        -Wl,--gc-sections -Wl,-z,max-page-size=16384 -o "$exe" 2> "$log" || { cat "$log"; die "link failed"; }
    check_link_log
    "$bin/llvm-strip" "$exe"
    adb=${ADB:-$(command -v adb 2>/dev/null || echo "$HOME/Library/Android/sdk/platform-tools/adb")}
    [ -x "$adb" ] || { echo "run: no adb found; link only"; exit 0; }
    serial=${ANDROID_SERIAL:-$("$adb" devices | awk 'NR>1 && $2=="device"{print $1; exit}')}
    [ -n "$serial" ] || { echo "run: no Android device or emulator attached; link only"; exit 0; }
    "$adb" -s "$serial" shell mkdir -p /data/local/tmp/fuju-native
    "$adb" -s "$serial" push -q "$exe" /data/local/tmp/fuju-native/smoke >/dev/null
    echo "run on: $("$adb" -s "$serial" shell getprop ro.build.version.release | tr -d '\r') (API $("$adb" -s "$serial" shell getprop ro.build.version.sdk | tr -d '\r')), $serial"
    "$adb" -s "$serial" shell /data/local/tmp/fuju-native/smoke
    "$adb" -s "$serial" shell rm -rf /data/local/tmp/fuju-native ;;

# ------------------------------------------------------------------------------------------- Windows
x86_64-pc-windows-msvc)
    case "$(uname -s)" in MINGW*|MSYS*|CYGWIN*) ;; *) die "$target is linked on Windows" ;; esac
    cp "$here/tests/smoke.c" "$lib_dir/fuju_native.lib" "$out/"
    # The same CRT model as Native AOT: static vcruntime (/MT), UCRT as a DLL.
    cat > "$out/build.cmd" <<EOF
@echo off
for /f "usebackq delims=" %%i in (\`"%ProgramFiles(x86)%\\Microsoft Visual Studio\\Installer\\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath\`) do set vs=%%i
call "%vs%\\VC\\Auxiliary\\Build\\vcvars64.bat" >nul || exit /b 1
cl /nologo /O2 /MT $defs /I"$(cygpath -w "$here/include")" /I"$(cygpath -w "$here/tests/out")" smoke.c /Fe:smoke.exe /link /NOLOGO /OPT:REF /OPT:ICF /NODEFAULTLIB:libucrt.lib /DEFAULTLIB:ucrt.lib fuju_native.lib $nsl
EOF
    (cd "$out" && cmd.exe //c build.cmd) > "$log" 2>&1 || { cat "$log"; die "link failed"; }
    # cl echoes the source file name; anything else is a diagnostic.
    tr -d '\r' < "$log" | grep -v -E '^smoke\.c$' > "$log.tmp" || true; mv "$log.tmp" "$log"
    check_link_log
    "$out/smoke.exe" | tr -d '\r' ;;

# ------------------------------------------------------------------------------------------- Web
wasm32-unknown-emscripten)
    # The Emscripten that the .NET SDK's wasm-tools workload bundles, with the environment its MSBuild
    # targets use (frozen cache: nothing is written into the SDK).
    dotnet_root=${DOTNET_ROOT:-$(dirname "$(readlink -f "$(command -v dotnet)")")}
    packs=$dotnet_root/packs
    if [ ! -d "$packs" ]; then
        sdk_dir=$(dotnet --list-sdks 2>/dev/null | sed -n 's/.*\[\(.*\)\]/\1/p' | tail -1 || true)
        [ -n "$sdk_dir" ] && packs=$(dirname "$sdk_dir")/packs
    fi
    case "$(uname -s)-$(uname -m)" in
        Darwin-arm64)  host_rid=osx-arm64 ;;
        Darwin-x86_64) host_rid=osx-x64 ;;
        Linux-x86_64)  host_rid=linux-x64 ;;
        Linux-aarch64) host_rid=linux-arm64 ;;
        *) die "unsupported host for Emscripten: $(uname -s)-$(uname -m)" ;;
    esac
    em=$(ls -d "$packs"/Microsoft.NET.Runtime.Emscripten.*.Sdk."$host_rid"/*/tools 2>/dev/null | tail -1 || true)
    [ -n "$em" ] && [ -d "$em" ] || die "the .NET wasm-tools workload is not installed"
    em_version=$(echo "$em" | sed 's/.*Emscripten\.\([0-9.]*\)\.Sdk.*/\1/')
    export DOTNET_EMSCRIPTEN_LLVM_ROOT="$em/bin" DOTNET_EMSCRIPTEN_BINARYEN_ROOT="$em"
    export DOTNET_EMSCRIPTEN_NODE_JS=$(ls "$packs"/Microsoft.NET.Runtime.Emscripten.$em_version.Node."$host_rid"/*/tools/bin/node | tail -1)
    export EM_CACHE=$(ls -d "$packs"/Microsoft.NET.Runtime.Emscripten.$em_version.Cache."$host_rid"/*/tools/emscripten/cache | tail -1)/
    export EM_FROZEN_CACHE=1
    echo "emscripten: package $em_version, $("$em/emscripten/emcc" --version | head -1)"
    exe=$out/smoke.js
    libargs="$lib_dir/fuju_native.a"
    # Check that fuju_native.a contains no legacy wasm EH instructions that would fail validation when linked with .NET 11.
    if "$em/bin/llvm-objdump" -d "$lib_dir/fuju_native.a" | grep -qE '[[:space:]](try|catch_all|catch|rethrow|delegate)([[:space:]]|$)'; then
        echo "smoke: $lib_dir/fuju_native.a still contains legacy wasm EH instructions" >&2
        exit 1
    fi
    # -msimd128 and new wasm EH (-fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0) as .NET 11's BrowserWasmApp.targets;
    # WASM_EH="" tests without wasm EH.
    WASM_EH=${WASM_EH-"-fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0"}
    # shellcheck disable=SC2086
    "$em/emscripten/emcc" -O3 -msimd128 $WASM_EH $defs $incs "$here/tests/smoke.c" $libargs \
        -sENVIRONMENT=node -sALLOW_MEMORY_GROWTH=1 -o "$exe" 2> "$log" || { cat "$log"; die "link failed"; }
    check_link_log
    "$DOTNET_EMSCRIPTEN_NODE_JS" "$exe" ;;
esac
