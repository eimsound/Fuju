#!/bin/sh
# The Android delivery end to end, outside the repository: packs Fuju's Android packages into a local feed, creates a
# mobile application from the fuju-mobile template in a temporary directory that restores from that feed (and nuget.org
# for SDK runtime/workload packs), builds a Debug CoreCLR APK, publishes a Release Native AOT APK, and verifies that the
# packaged NuGet archives, APK native libraries and ELF dependencies carry libfuju_native.so cleanly without build paths.
#
#   sh tools/delivery/e2e-android.sh [--keep]
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
keep=${1:-}
android_sdk=${ANDROID_HOME:-${ANDROID_SDK_ROOT:-}}
[ -n "$android_sdk" ] && [ -d "$android_sdk" ] || { echo "e2e-android.sh: ANDROID_HOME or ANDROID_SDK_ROOT must point to the Android SDK" >&2; exit 2; }

readelf_tool=""
for candidate in llvm-readelf readelf "$android_sdk"/ndk/*/toolchains/llvm/prebuilt/*/bin/llvm-readelf; do
    if command -v "$candidate" >/dev/null 2>&1; then
        readelf_tool=$candidate
        break
    fi
done
[ -n "$readelf_tool" ] || { echo "e2e-android.sh: llvm-readelf or readelf not found" >&2; exit 2; }

work=$(mktemp -d /tmp/fuju-android-e2e.XXXXXX)
log="$work/log.txt"
cleanup() {
    [ "$keep" = "--keep" ] && echo "kept $work" || rm -rf "$work"
}
trap cleanup EXIT
step() { printf '%-64s' "$1"; }
ok() { echo "ok${1:+  ($1)}"; }
fail() { echo "FAIL${1:+ ($1)}"; echo "--- last lines of $log"; tail -50 "$log"; echo "E2E FAIL"; exit 1; }
run() { "$@" >>"$log" 2>&1 || fail; }
zip_list() { unzip -Z1 "$1"; }

feed="$root/artifacts/package/release"
revision=0000000000000000000000000000000000000000

step "pack (Android packages and native feed)"
rm -rf "$feed"
for project in src/Fuju/Fuju.csproj src/Fuju.Fluent/Fuju.Fluent.csproj src/Fuju.Testing/Fuju.Testing.csproj src/Fuju.Sdk/Fuju.Sdk.csproj src/Fuju.Templates/Fuju.Templates.csproj; do
    run dotnet pack "$root/$project" -c Release "-p:FujuSourceRevisionId=$revision" -p:RunAnalyzersDuringBuild=false
done
run dotnet pack "$root/src/Fuju.Android/Fuju.Android.csproj" -c Release "-p:FujuSourceRevisionId=$revision" -p:RunAnalyzersDuringBuild=false "-p:AndroidSdkDirectory=$android_sdk"
run dotnet pack "$root/src/Fuju.Native/Fuju.Native.csproj" -c Release "-p:FujuSourceRevisionId=$revision" -p:FujuNativeRid=android-arm64
has_x64=false
if [ -f "$root/native/out/x86_64-linux-android/manifest.txt" ]; then
    has_x64=true
    run dotnet pack "$root/src/Fuju.Native/Fuju.Native.csproj" -c Release "-p:FujuSourceRevisionId=$revision" -p:FujuNativeRid=android-x64
fi

version=$(ls "$feed" | sed -n 's/^Fuju\.Sdk\.\(.*\)\.nupkg$/\1/p')
[ -n "$version" ] || fail "no Fuju.Sdk package produced"
for package in Fuju Fuju.Fluent Fuju.Android Fuju.Testing Fuju.Sdk Fuju.Templates Fuju.Native.android-arm64; do
    [ -f "$feed/$package.$version.nupkg" ] || fail "no $package.$version.nupkg"
done
if [ "$has_x64" = true ]; then
    [ -f "$feed/Fuju.Native.android-x64.$version.nupkg" ] || fail "no Fuju.Native.android-x64.$version.nupkg"
fi
ok "$version: $(ls "$feed" | grep -c '\.nupkg$') packages"

step "inspect Fuju.Android and Fuju.Native packages"
android_files=$(zip_list "$feed/Fuju.Android.$version.nupkg")
echo "$android_files" | grep -q '/Fuju\.Android\.dll$' || fail "no Fuju.Android.dll in package"
echo "$android_files" | grep -qx 'buildTransitive/Fuju.Android.targets' || fail "no buildTransitive/Fuju.Android.targets"
[ -f "$feed/Fuju.Android.$version.snupkg" ] || fail "no Fuju.Android.$version.snupkg"
mkdir -p "$work/pdb"
unzip -q -j "$feed/Fuju.Android.$version.snupkg" '*.pdb' -d "$work/pdb"
pdb_count=0
for pdb in "$work"/pdb/*.pdb; do
    [ -f "$pdb" ] || continue
    pdb_count=$((pdb_count + 1))
    grep -aq "raw.githubusercontent.com/eimsound/Fuju/$revision/\*" "$pdb" || fail "PDB missing source link: $pdb"
    ! grep -aqE '/home/|/Users/' "$pdb" || fail "PDB leaks build machine path: $pdb"
done
[ "$pdb_count" -gt 0 ] || fail "no PDB in Fuju.Android.snupkg"

check_native_pkg() {
    rid=$1 target=$2
    files=$(zip_list "$feed/Fuju.Native.$rid.$version.nupkg")
    echo "$files" | grep -qx "native/$target/libfuju_native.so" || fail "missing libfuju_native.so in Fuju.Native.$rid"
    echo "$files" | grep -qx "native/variants/$target-notext/libfuju_native.so" || fail "missing notext libfuju_native.so in Fuju.Native.$rid"
    ! echo "$files" | grep -q 'libfuju_native\.a' || fail "unexpected libfuju_native.a in Fuju.Native.$rid"
    ! echo "$files" | grep -q 'linker-args\.txt' || fail "unexpected linker-args.txt in Fuju.Native.$rid"
}
check_native_pkg android-arm64 aarch64-linux-android
if [ "$has_x64" = true ]; then
    check_native_pkg android-x64 x86_64-linux-android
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

step "dotnet new fuju-mobile -n AndroidE2E"
cd "$work"
run dotnet new fuju-mobile -n AndroidE2E
cd "$work/AndroidE2E"
grep -q "\"Fuju.Sdk\": \"$version\"" global.json || fail "global.json lacks Fuju.Sdk $version"
# The name replaces the template's MyApp, and the property the build reads keeps its own name.
grep -q "<FujuAppName>AndroidE2E</FujuAppName>" AndroidE2E/AndroidE2E.csproj || fail "the project lacks <FujuAppName>AndroidE2E</FujuAppName>"
ok

step "Debug CoreCLR APK (android-arm64)"
start=$(date +%s)
run dotnet build AndroidE2E/AndroidE2E.csproj -p:TargetFrameworks=net11.0-android -f net11.0-android -c Debug -r android-arm64 -t:SignAndroidPackage "-p:AndroidSdkDirectory=$android_sdk"
debug_apk=""
for candidate in AndroidE2E/bin/Debug/net11.0-android/android-arm64/*-Signed.apk AndroidE2E/bin/Debug/net11.0-android/*-Signed.apk; do
    if [ -f "$candidate" ]; then
        debug_apk=$candidate
        break
    fi
done
[ -n "$debug_apk" ] || fail "no Debug Signed.apk found"
zip_list "$debug_apk" | grep -qx 'lib/arm64-v8a/libfuju_native.so' || fail "Debug APK lacks lib/arm64-v8a/libfuju_native.so"
manifest=""
for candidate in AndroidE2E/obj/Debug/net11.0-android/android-arm64/AndroidManifest.xml AndroidE2E/obj/Debug/net11.0-android/android-arm64/android/AndroidManifest.xml AndroidE2E/obj/Debug/net11.0-android/AndroidManifest.xml AndroidE2E/obj/Debug/net11.0-android/android/AndroidManifest.xml; do
    if [ -f "$candidate" ]; then manifest=$candidate; break; fi
done
[ -n "$manifest" ] || fail "no merged AndroidManifest.xml"
provider=$(grep 'ClipboardImageProvider' "$manifest" || true)
[ -n "$provider" ] || fail "AndroidManifest.xml lacks ClipboardImageProvider"
echo "$provider" | grep -q 'authorities="[^"]*\.clipboard"' || fail "ClipboardImageProvider lacks its authority"
echo "$provider" | grep -q 'grantUriPermissions="true"' || fail "ClipboardImageProvider lacks grantUriPermissions"
echo "$provider" | grep -q 'exported="false"' || fail "ClipboardImageProvider is exported"
ok "$(( $(date +%s) - start )) s"

step "Release Native AOT APK (android-arm64)"
start=$(date +%s)
run dotnet publish AndroidE2E/AndroidE2E.csproj -p:TargetFrameworks=net11.0-android -f net11.0-android -c Release -r android-arm64 -p:AndroidPackageFormat=apk "-p:AndroidSdkDirectory=$android_sdk"
release_apk=""
for candidate in AndroidE2E/bin/Release/net11.0-android/android-arm64/publish/*-Signed.apk AndroidE2E/bin/Release/net11.0-android/android-arm64/*-Signed.apk; do
    if [ -f "$candidate" ]; then
        release_apk=$candidate
        break
    fi
done
[ -n "$release_apk" ] || fail "no Release Signed.apk found"
release_files=$(zip_list "$release_apk")
echo "$release_files" | grep -qx 'lib/arm64-v8a/libfuju_native.so' || fail "Release APK lacks lib/arm64-v8a/libfuju_native.so"
echo "$release_files" | grep -qx 'lib/arm64-v8a/libAndroidE2E.so' || fail "Release APK lacks lib/arm64-v8a/libAndroidE2E.so"

unzip -p "$release_apk" lib/arm64-v8a/libAndroidE2E.so > "$work/libAndroidE2E.so"
"$readelf_tool" -d "$work/libAndroidE2E.so" > "$work/readelf.txt"
cat "$work/readelf.txt" >> "$log"
grep -q 'NEEDED.*\[libfuju_native\.so\]' "$work/readelf.txt" || fail "libAndroidE2E.so dynamic NEEDED lacks libfuju_native.so"
! grep -aqE '/home/|/Users/' "$work/readelf.txt" || fail "libAndroidE2E.so dynamic section leaks build machine path"
ok "$(( $(date +%s) - start )) s"

echo "E2E PASS"
