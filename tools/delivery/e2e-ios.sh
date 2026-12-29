#!/bin/sh
# The iOS delivery end to end, outside the repository: packs Fuju's iOS packages into a local feed, creates a mobile
# application from the fuju-mobile template in a temporary directory that restores from that feed (and nuget.org for
# SDK packs), builds it for the iOS Simulator as a Debug app and as a Release Native AOT app, checks what the bundles
# declare (the window scene, iPhone and iPad, the icon), and launches the Native AOT app in the booted Simulator if one
# is booted, or with FUJU_E2E_IOS_LAUNCH=1 in one it boots for the purpose (and fails if it cannot launch it). With
# native/out/aarch64-apple-ios it also packs Fuju.Native.ios-arm64 and links the Native AOT app for a device, unsigned.
#
#   sh tools/delivery/e2e-ios.sh [--keep]
#   FUJU_E2E_IOS_APP=debug|simulator|device sh tools/delivery/e2e-ios.sh   one app only (device needs its native library)
#   FUJU_E2E_IOS_LAUNCH=1 sh tools/delivery/e2e-ios.sh                      launch the Native AOT app in a simulator
#                                                                         (the iOS Simulator workflow)
#
# Needs macOS with Xcode, the ios workload and native/out/aarch64-apple-ios-sim (sh native/build.sh
# aarch64-apple-ios-sim).
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
keep=${1:-}
only=${FUJU_E2E_IOS_APP:-}
case "$only" in ""|debug|simulator|device) ;; *) echo "e2e-ios.sh: FUJU_E2E_IOS_APP is debug, simulator or device" >&2; exit 2 ;; esac
# builds APP: whether this run builds that app.
builds() { [ -z "$only" ] || [ "$only" = "$1" ]; }
launch=${FUJU_E2E_IOS_LAUNCH:-}
if [ "$launch" = 1 ] && ! builds simulator; then echo "e2e-ios.sh: FUJU_E2E_IOS_LAUNCH=1 needs the simulator app" >&2; exit 2; fi
[ "$(uname -s)" = Darwin ] || { echo "e2e-ios.sh: runs on macOS" >&2; exit 2; }
[ -f "$root/native/out/aarch64-apple-ios-sim/manifest.txt" ] || { echo "e2e-ios.sh: build the native library first: sh native/build.sh aarch64-apple-ios-sim" >&2; exit 2; }

work=$(mktemp -d /tmp/fuju-ios-e2e.XXXXXX)
log="$work/log.txt"
simulator=""
cleanup() {
    if [ -n "$simulator" ]; then
        xcrun simctl shutdown "$simulator" >/dev/null 2>&1 || true
        xcrun simctl delete "$simulator" >/dev/null 2>&1 || true
    fi
    [ "$keep" = "--keep" ] && echo "kept $work" || rm -rf "$work"
}
trap cleanup EXIT
step() { printf '%-64s' "$1"; }
ok() { echo "ok${1:+  ($1)}"; }
fail() { echo "FAIL${1:+ ($1)}"; echo "--- last lines of $log"; tail -50 "$log"; echo "E2E FAIL"; exit 1; }
run() { "$@" >>"$log" 2>&1 || fail; }
zip_list() { unzip -Z1 "$1"; }
plist() { plutil -extract "$2" raw -o - "$1/Info.plist" 2>/dev/null || true; }

feed="$root/artifacts/package/release"
revision=0000000000000000000000000000000000000000

step "pack (iOS packages and native feed)"
rm -rf "$feed"
for project in src/Fuju/Fuju.csproj src/Fuju.Fluent/Fuju.Fluent.csproj src/Fuju.Testing/Fuju.Testing.csproj src/Fuju.Sdk/Fuju.Sdk.csproj src/Fuju.Templates/Fuju.Templates.csproj src/Fuju.iOS/Fuju.iOS.csproj; do
    run dotnet pack "$root/$project" -c Release "-p:FujuSourceRevisionId=$revision" -p:RunAnalyzersDuringBuild=false
done
run dotnet pack "$root/src/Fuju.Native/Fuju.Native.csproj" -c Release "-p:FujuSourceRevisionId=$revision" -p:FujuNativeRid=iossimulator-arm64
has_device=false
if [ "$only" = device ] && [ ! -f "$root/native/out/aarch64-apple-ios/manifest.txt" ]; then
    fail "no native/out/aarch64-apple-ios (sh native/build.sh aarch64-apple-ios)"
fi
if [ -f "$root/native/out/aarch64-apple-ios/manifest.txt" ]; then
    has_device=true
    run dotnet pack "$root/src/Fuju.Native/Fuju.Native.csproj" -c Release "-p:FujuSourceRevisionId=$revision" -p:FujuNativeRid=ios-arm64
fi

version=$(ls "$feed" | sed -n 's/^Fuju\.Sdk\.\(.*\)\.nupkg$/\1/p')
[ -n "$version" ] || fail "no Fuju.Sdk package produced"
for package in Fuju Fuju.Fluent Fuju.iOS Fuju.Testing Fuju.Sdk Fuju.Templates Fuju.Native.iossimulator-arm64; do
    [ -f "$feed/$package.$version.nupkg" ] || fail "no $package.$version.nupkg"
done
ok "$version: $(ls "$feed" | grep -c '\.nupkg$') packages"

step "inspect Fuju.iOS and Fuju.Native packages"
ios_files=$(zip_list "$feed/Fuju.iOS.$version.nupkg")
echo "$ios_files" | grep -q '/Fuju\.iOS\.dll$' || fail "no Fuju.iOS.dll in package"
for file in buildTransitive/Fuju.iOS.targets buildTransitive/Fuju.iOS.Scene.plist; do
    echo "$ios_files" | grep -qx "$file" || fail "no $file in Fuju.iOS"
done
check_native_pkg() {
    rid=$1 target=$2
    files=$(zip_list "$feed/Fuju.Native.$rid.$version.nupkg")
    echo "$files" | grep -qx "native/$target/libfuju_native.a" || fail "missing libfuju_native.a in Fuju.Native.$rid"
    echo "$files" | grep -qx "native/$target/linker-args.txt" || fail "missing linker-args.txt in Fuju.Native.$rid"
}
check_native_pkg iossimulator-arm64 aarch64-apple-ios-sim
if [ "$has_device" = true ]; then
    check_native_pkg ios-arm64 aarch64-apple-ios
fi
ok

export DOTNET_CLI_HOME="$work/home"
export NUGET_PACKAGES="$work/nuget"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
mkdir -p "$DOTNET_CLI_HOME" "$NUGET_PACKAGES"
cat > "$work/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="fuju" value="$feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="fuju"><package pattern="Fuju" /><package pattern="Fuju.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
EOF

step "dotnet new install Fuju.Templates"
run dotnet new install "$feed/Fuju.Templates.$version.nupkg"
ok

step "dotnet new fuju-mobile -n IosE2E"
cd "$work"
run dotnet new fuju-mobile -n IosE2E
cd "$work/IosE2E"
grep -q "\"Fuju.Sdk\": \"$version\"" global.json || fail "global.json lacks Fuju.Sdk $version"
# The name replaces the template's MyApp, and the property the build reads keeps its own name.
grep -q "<FujuAppName>IosE2E</FujuAppName>" IosE2E/IosE2E.csproj || fail "the project lacks <FujuAppName>IosE2E</FujuAppName>"
ok

# The apps are built at once, each in a copy of the application of its own with its own log: a build writes the
# project's restore files, which differ with the runtime identifier, and none of the three needs another's output.
# start_app NAME CONFIGURATION RID [PROPERTY...] starts one; finish_app NAME CONFIGURATION RID waits for it, fails
# with its log if it failed, and leaves its bundle in $app and the seconds it took in $seconds.
start_app() {
    name=$1 configuration=$2 rid=$3
    shift 3
    (
        cp -R "$work/IosE2E" "$work/$name" && cd "$work/$name" || exit 1
        start=$(date +%s)
        dotnet build IosE2E/IosE2E.csproj -p:TargetFrameworks=net11.0-ios -f net11.0-ios -r "$rid" -c "$configuration" "$@" || exit 1
        echo "$(( $(date +%s) - start ))" > "$work/$name.seconds"
    ) >"$work/$name.log" 2>&1 &
    eval "pid_$name=$!"
}
finish_app() {
    name=$1 configuration=$2 rid=$3
    eval "pid=\$pid_$name"
    wait "$pid" || { log="$work/$name.log"; fail; }
    seconds=$(cat "$work/$name.seconds")
    app="$work/$name/IosE2E/bin/$configuration/net11.0-ios/$rid/IosE2E.app"
    [ -d "$app" ] || { log="$work/$name.log"; fail "no $app"; }
}

if builds debug; then start_app debug Debug iossimulator-arm64; fi
if builds simulator; then start_app simulator Release iossimulator-arm64 -p:_IsPublishing=true; fi
if [ "$has_device" = true ] && builds device; then
    start_app device Release ios-arm64 -p:_IsPublishing=true -p:EnableCodeSigning=false
fi

if builds debug; then
    step "Debug app (iossimulator-arm64)"
    finish_app debug Debug iossimulator-arm64
    [ "$(plist "$app" UIApplicationSceneManifest.UISceneConfigurations.UIWindowSceneSessionRoleApplication.0.UISceneDelegateClassName)" = FujuSceneDelegate ] || fail "Info.plist lacks the FujuSceneDelegate scene"
    [ "$(plist "$app" UIDeviceFamily.1)" = 2 ] || fail "Info.plist lacks iPad in UIDeviceFamily"
    [ "$(plist "$app" UIApplicationSceneManifest.UIApplicationSupportsMultipleScenes)" = true ] || fail "Info.plist does not declare multiple scenes"
    [ "$(plist "$app" CFBundleIcons.CFBundlePrimaryIcon.CFBundleIconName)" = AppIcon ] || fail "Info.plist lacks the AppIcon from FujuIcon"
    [ -f "$app/Assets.car" ] || fail "no compiled asset catalog (the icon)"
    ok "$seconds s"
fi

simulator_app=""
if builds simulator; then
    step "Release Native AOT app (iossimulator-arm64)"
    finish_app simulator Release iossimulator-arm64
    ! ls "$app" | grep -q '\.dll$' || fail "managed assemblies in the Native AOT bundle"
    [ -x "$app/IosE2E" ] || fail "no executable in the bundle"
    ok "$seconds s, $(du -sh "$app" | cut -f1)"
    simulator_app=$app
fi

if [ "$has_device" = true ] && builds device; then
    step "Release Native AOT app (ios-arm64, unsigned)"
    finish_app device Release ios-arm64
    ! ls "$app" | grep -q '\.dll$' || fail "managed assemblies in the Native AOT bundle"
    file "$app/IosE2E" | grep -q 'Mach-O 64-bit executable arm64' || fail "the executable is not arm64"
    ok "$seconds s, $(du -sh "$app" | cut -f1)"
fi
app=$simulator_app

booted=$(xcrun simctl list devices booted | sed -n 's/.*(\([0-9A-F-]\{36\}\)) (Booted).*/\1/p' | head -1)
if [ -z "$booted" ] && [ "$launch" = 1 ]; then
    step "boot a simulator"
    start=$(date +%s)
    minimum=$(plist "$app" MinimumOSVersion)
    simulator=$(sh "$root/native/tests/simulator.sh" "${minimum%%.*}" fuju-e2e-ios 2>>"$log") || fail
    booted=$simulator
    ok "$(( $(date +%s) - start )) s"
fi
if [ -n "$booted" ] && [ -n "$app" ]; then
    step "launch in the booted Simulator"
    bundle_id=$(plist "$app" CFBundleIdentifier)
    run xcrun simctl install "$booted" "$app"
    run xcrun simctl launch "$booted" "$bundle_id"
    sleep 3
    xcrun simctl spawn "$booted" launchctl list 2>>"$log" | grep -q "$bundle_id" || fail "$bundle_id is not running 3 s after launch"
    run xcrun simctl terminate "$booted" "$bundle_id"
    run xcrun simctl uninstall "$booted" "$bundle_id"
    ok
fi

echo "E2E PASS"
