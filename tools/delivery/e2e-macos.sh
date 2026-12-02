#!/bin/sh
# The delivery end to end on macOS, outside the repository: packs every package, creates an application from the
# template in a temporary directory that restores only from those packages (and nuget.org for the SDK's own
# packages), builds it, runs its tests under the JIT and as a Native AOT test executable, publishes it, packages it
# as a .app bundle and checks the bundle, launches the bundle and checks that its window is on screen, and builds the
# counter sample from the feed. It also checks the licence in
# every package (Apache-2.0, LICENSE, NOTICE, THIRD-PARTY-NOTICES and the generated readme) and that the application
# made from the template carries none of it.
#
#   sh tools/delivery/e2e-macos.sh [--keep]
#
# Nothing is installed into the user's profile: the template, the NuGet cache and the CLI's home are inside the
# temporary directory (DOTNET_CLI_HOME, NUGET_PACKAGES), which is removed at the end unless --keep is given.
# The launch opens a 480 x 320 window for about three seconds without taking focus (open -g) and then ends it.
# Prints one line per step and "E2E PASS" or the failing step. Takes a few minutes.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
keep=${1:-}
work=$(cd "$(mktemp -d /tmp/fuju-e2e.XXXXXX)" && pwd -P) # the real path: /tmp is a symbolic link, which PathMap does not see through
cleanup() { [ "$keep" = "--keep" ] && echo "kept $work" || rm -rf "$work"; }
trap cleanup EXIT
log="$work/log.txt"
step() { printf '%-60s' "$1"; }
ok() { echo "ok${1:+  ($1)}"; }
fail() { echo "FAIL"; echo "--- last lines of $log"; tail -40 "$log"; echo "E2E FAIL"; keep=--keep; exit 1; }
run() { "$@" >>"$log" 2>&1 || fail; }

feed="$root/artifacts/package/release"
commit=$(git -C "$root" rev-parse HEAD)

step "pack (dotnet pack Fuju.slnx)"
rm -rf "$feed"
run dotnet pack "$root/Fuju.slnx" -c Release "-p:FujuSourceRevisionId=$commit"
version=$(ls "$feed" | sed -n 's/^Fuju\.Sdk\.\(.*\)\.nupkg$/\1/p')
ok "$version: $(ls "$feed" | grep -c nupkg) files"

step "THIRD-PARTY-NOTICES is what the generator writes"
(cd "$root" && dotnet run --file tools/licenses/ThirdPartyNotices.cs -- --check) >>"$log" 2>&1 || fail
ok

step "every package: Apache-2.0, LICENSE, NOTICE, notices, readme"
[ -f "$feed/Fuju.Native.osx-arm64.$version.nupkg" ] || fail
count=0
for package in "$feed"/*.nupkg; do
    files=$(unzip -Z1 "$package")
    for file in LICENSE NOTICE THIRD-PARTY-NOTICES README.md; do
        printf '%s\n' "$files" | grep -qx "$file" || fail
    done
    for file in LICENSE NOTICE THIRD-PARTY-NOTICES; do
        unzip -p "$package" "$file" | cmp -s - "$root/$file" || fail
    done
    nuspec=$(unzip -p "$package" '*.nuspec')
    printf '%s' "$nuspec" | grep -q '<license type="expression">Apache-2.0</license>' || fail
    printf '%s' "$nuspec" | grep -q '<readme>README.md</readme>' || fail
    id=$(printf '%s' "$nuspec" | sed -n 's:.*<id>\(.*\)</id>.*:\1:p')
    unzip -p "$package" README.md | head -1 | grep -qx "# $id" || fail
    count=$((count + 1))
done
ok "$count packages"

step "symbols carry source link to the commit"
mkdir -p "$work/symbols"
(cd "$work/symbols" && unzip -qo "$feed/Fuju.$version.snupkg")
grep -aq "raw.githubusercontent.com/eimsound/Fuju/$commit/\*" "$work/symbols/lib/net11.0/Fuju.pdb" || fail
grep -aq "/Users/" "$work/symbols/lib/net11.0/Fuju.pdb" && fail
ok

step "the same commit packed from another path gives the same Fuju.dll"
git -C "$root" worktree add -q --detach "$work/second" "$commit" >>"$log" 2>&1 || fail
run dotnet pack "$work/second/src/Fuju" -c Release "-p:FujuSourceRevisionId=$commit"
mkdir -p "$work/first-dll" "$work/second-dll"
(cd "$work/first-dll" && unzip -qo "$feed/Fuju.$version.nupkg" lib/net11.0/Fuju.dll)
(cd "$work/second-dll" && unzip -qo "$work/second/artifacts/package/release/Fuju.$version.nupkg" lib/net11.0/Fuju.dll)
a=$(shasum -a 256 "$work/first-dll/lib/net11.0/Fuju.dll" | cut -c1-16)
b=$(shasum -a 256 "$work/second-dll/lib/net11.0/Fuju.dll" | cut -c1-16)
git -C "$root" worktree remove --force "$work/second" >>"$log" 2>&1 || true
[ "$a" = "$b" ] || fail
ok "$a"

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

step "dotnet new install Fuju.Templates (into the temporary home)"
run dotnet new install "$feed/Fuju.Templates.$version.nupkg"
[ -d "$DOTNET_CLI_HOME/.templateengine" ] || fail
ok

step "dotnet new fuju -n Hello"
cd "$work"
run dotnet new fuju -n Hello
cd Hello
grep -q "\"Fuju.Sdk\": \"$version\"" global.json || fail
ok

step "the application carries no licence of Fuju's"
[ -z "$(find . -iname 'LICENSE*' -o -iname 'NOTICE*' -o -iname 'THIRD-PARTY*')" ] || fail
grep -rqi apache . && fail
[ -z "$(dotnet msbuild Hello -getProperty:PackageLicenseExpression 2>>"$log")" ] || fail
[ -z "$(dotnet msbuild Hello -getProperty:Copyright 2>>"$log")" ] || fail
ok

step "dotnet build"
start=$(date +%s)
run dotnet build Hello.slnx
ok "$(( $(date +%s) - start )) s"

step "dotnet test (JIT)"
run dotnet test
tests=$(grep -Eo '(total|总计): *[0-9]+' "$log" | tail -1 | grep -Eo '[0-9]+')
ok "$tests tests"

step "tests as a Native AOT executable"
run dotnet publish Hello.Tests -c Release
run ./Hello.Tests/bin/Release/net11.0/osx-arm64/publish/Hello.Tests
ok

step "publish defaults see the inferred runtime identifier"
rid=$(dotnet msbuild Hello -getProperty:_FujuPublishRuntimeIdentifier -p:_IsPublishing=true -p:Configuration=Release 2>>"$log")
[ "$rid" = "osx-arm64" ] || fail
ok "$rid, OptimizationPreference $(dotnet msbuild Hello -getProperty:OptimizationPreference -p:_IsPublishing=true 2>>"$log")"

step "dotnet publish Hello -c Release (Native AOT)"
run dotnet publish Hello -c Release
exe=Hello/bin/Release/net11.0/osx-arm64/publish/Hello
[ -x "$exe" ] || fail
ok "$(stat -f %z "$exe") bytes"

step "dotnet publish Hello -c Release -p:FujuPackage=true"
run dotnet publish Hello -c Release -p:FujuPackage=true
app=Hello/bin/Release/net11.0/osx-arm64/package/Hello.app
zip=Hello/bin/Release/net11.0/osx-arm64/package/Hello-1.0.0-osx-arm64.zip
[ -d "$app" ] && [ -f "$zip" ] || fail
run codesign --verify --strict --verbose=2 "$app"
run plutil -lint "$app/Contents/Info.plist"
[ "$(plutil -extract CFBundleIdentifier raw "$app/Contents/Info.plist")" = "com.example.hello" ] || fail
[ "$(plutil -extract NSHighResolutionCapable raw "$app/Contents/Info.plist")" = "true" ] || fail
[ -f "$app/Contents/Resources/icon.icns" ] || fail
ok "$(du -sk "$app" | cut -f1) KB bundle, $(stat -f %z "$zip") bytes zipped"

step "launch the bundle and find its window"
open -g -n "$app"
found=""
for i in 1 2 3 4 5 6 7 8 9 10; do
    sleep 0.5
    found=$(swift "$root/tools/delivery/window-of.swift" Hello 2>>"$log" || true)
    [ -n "$found" ] && break
done
pkill -x Hello || true
[ -n "$found" ] || fail
ok "$found"

step "dotnet run (the development build opens its window)"
dotnet run --project Hello >>"$log" 2>&1 &
runner=$!
found=""
for i in $(seq 1 60); do
    sleep 0.5
    found=$(swift "$root/tools/delivery/window-of.swift" Hello 2>>"$log" || true)
    [ -n "$found" ] && break
done
pkill -x Hello || true
wait $runner 2>/dev/null || true
[ -n "$found" ] || fail
ok "$found"

step "a disk image (FujuMacArchive=dmg)"
run dotnet publish Hello -c Release -p:FujuPackage=true -p:FujuMacArchive=dmg
dmg=Hello/bin/Release/net11.0/osx-arm64/package/Hello-1.0.0-osx-arm64.dmg
[ -f "$dmg" ] || fail
run hdiutil verify "$dmg"
ok "$(stat -f %z "$dmg") bytes"

step "the counter sample built from the feed"
mkdir -p "$work/counter"
cp "$root/samples/Counter/Counter.cs" "$work/counter/"
cp "$work/nuget.config" "$work/Hello/global.json" "$work/counter/"
cat > "$work/counter/Counter.csproj" <<EOF2
<Project Sdk="Fuju.Sdk">
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
EOF2
run dotnet publish "$work/counter" -c Release
ok "$(stat -f %z "$work/counter/bin/Release/net11.0/osx-arm64/publish/Counter") bytes"

echo "E2E PASS"
