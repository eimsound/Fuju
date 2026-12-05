#!/bin/sh
# The delivery end to end on macOS, outside the repository: packs the packages an application on macOS uses (Fuju,
# Fuju.Fluent, Fuju.Apple, Fuju.Native.osx-arm64, Fuju.Sdk, Fuju.Templates, Fuju.Testing), creates an application from
# the template in a temporary directory that restores only from those packages (and nuget.org for the SDK's own
# packages), builds it, runs its tests under the JIT and as a Native AOT test executable, publishes it, packages it
# as a .app bundle and checks the bundle, and launches the bundle and checks that its window is on screen. It also
# checks the licence in every package (its licence expression, LICENSE, NOTICE, THIRD-PARTY-NOTICES and the generated readme) and that the application
# made from the template carries none of it.
#
#   sh tools/delivery/e2e-macos.sh [--keep]
#
# The packages carry a fixed revision (FujuSourceRevisionId of zeros) instead of the commit, so that their assemblies
# do not change from one commit to the next and an unchanged project is not built again; the commit in the packages
# and their source link are checked by the release workflow. The pack runs no analyzers: they report on the code,
# change nothing in the packages, and run in every other build of it. Steps that do not depend on each other run at
# once: the notices check, the second pack from another path, the Native AOT tests (in a copy of the application) and
# the disk image (while a copy of the bundle is launched) run beside the others and are reported last.
#
# Nothing is installed into the user's profile: the template, the NuGet cache and the CLI's home are inside the
# temporary directory (DOTNET_CLI_HOME, NUGET_PACKAGES), which is removed at the end unless --keep is given.
# The launch opens a 480 x 320 window for about three seconds without taking focus (open -g) and then ends it.
# Prints one line per step and "E2E PASS" or the failing step. Takes a few minutes.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
keep=${1:-}
work=$(cd "$(mktemp -d /tmp/fuju-e2e.XXXXXX)" && pwd -P) # the real path: /tmp is a symbolic link, which PathMap does not see through
cleanup() {
    for pid in $(jobs -p); do kill "$pid" 2>/dev/null || true; done
    git -C "$root" worktree remove --force "$work/second" 2>/dev/null || true
    [ "$keep" = "--keep" ] && echo "kept $work" || rm -rf "$work"
}
trap cleanup EXIT
log="$work/log.txt"
step() { printf '%-60s' "$1"; }
ok() { echo "ok${1:+  ($1)}"; }
fail() { echo "FAIL"; echo "--- last lines of $log"; tail -40 "$log"; echo "E2E FAIL"; keep=--keep; exit 1; }
run() { "$@" >>"$log" 2>&1 || fail; }
# A step started in the background with a log of its own (begin NAME COMMAND...), and waited for (end NAME): its log
# is added to the log, and the step fails if it failed.
# took NAME then says how long it ran.
begin() {
    name=$1; shift
    (from=$(date +%s); status=0; "$@" || status=$?; echo "$(( $(date +%s) - from )) s" >"$work/$name.took"; exit $status) \
        >"$work/$name.log" 2>&1 &
    eval "pid_$name=\$!"
}
end() { eval "pid=\$pid_$1"; status=0; wait "$pid" || status=$?; cat "$work/$1.log" >>"$log"; [ "$status" = 0 ] || fail; }
took() { cat "$work/$1.took"; }

feed="$root/artifacts/package/release"
commit=$(git -C "$root" rev-parse HEAD)
revision=0000000000000000000000000000000000000000

# The notices check, the window finder and the second pack yield to the steps on the way to the Native AOT tests: they
# run at the lowest priority, in processes of their own (no shared compiler or MSBuild nodes).
aside() { MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false nice -n 19 "$@"; }
notices() { cd "$root" && aside dotnet run --file tools/licenses/ThirdPartyNotices.cs -- --check; }
begin notices notices
begin window aside swiftc -O -o "$work/window-of" "$root/tools/delivery/window-of.swift"
second() {
    git -C "$root" worktree add -q --detach "$work/second" "$commit" &&
    aside dotnet pack "$work/second/src/Fuju" -c Release "-p:FujuSourceRevisionId=$revision" -p:RunAnalyzersDuringBuild=false
}
begin second second

step "pack (the packages an application on macOS uses)"
rm -rf "$feed"
cat > "$work/packages.slnf" <<EOF
{"solution": {"path": "$root/Fuju.slnx", "projects": ["src/Fuju/Fuju.csproj", "src/Fuju.Fluent/Fuju.Fluent.csproj",
  "src/Fuju.Apple/Fuju.Apple.csproj", "src/Fuju.Native/Fuju.Native.csproj", "src/Fuju.Sdk/Fuju.Sdk.csproj",
  "src/Fuju.Templates/Fuju.Templates.csproj", "src/Fuju.Testing/Fuju.Testing.csproj"]}}
EOF
run dotnet pack "$work/packages.slnf" -c Release "-p:FujuSourceRevisionId=$revision" -p:RunAnalyzersDuringBuild=false
version=$(ls "$feed" | sed -n 's/^Fuju\.Sdk\.\(.*\)\.nupkg$/\1/p')
for package in Fuju Fuju.Fluent Fuju.Apple Fuju.Native.osx-arm64 Fuju.Sdk Fuju.Templates Fuju.Testing; do
    [ -f "$feed/$package.$version.nupkg" ] || fail
done
ok "$version: $(ls "$feed" | grep -c nupkg) files"

step "every package: its licence expression, LICENSE, NOTICE, notices, readme"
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
    printf '%s' "$nuspec" | grep -q '<readme>README.md</readme>' || fail
    id=$(printf '%s' "$nuspec" | sed -n 's:.*<id>\(.*\)</id>.*:\1:p')
    # The expression THIRD-PARTY-NOTICES states for the package's project (Fuju.Native for Fuju.Native.<rid>).
    case "$id" in Fuju.Native.*) project=Fuju.Native ;; *) project=$id ;; esac
    expression=$(awk -v p="Package licence of $project: " 'index($0, p) == 1 { print substr($0, length(p) + 1) }' "$root/THIRD-PARTY-NOTICES")
    printf '%s' "$nuspec" | grep -qF "<license type=\"expression\">${expression:-Apache-2.0}</license>" || fail
    unzip -p "$package" README.md | head -1 | grep -qx "# $id" || fail
    count=$((count + 1))
done
ok "$count packages"

step "symbols carry source link to the revision"
mkdir -p "$work/symbols"
(cd "$work/symbols" && unzip -qo "$feed/Fuju.$version.snupkg")
grep -aq "raw.githubusercontent.com/eimsound/Fuju/$revision/\*" "$work/symbols/lib/net11.0/Fuju.pdb" || fail
grep -aq "/Users/" "$work/symbols/lib/net11.0/Fuju.pdb" && fail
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

# The Native AOT tests, in a copy of the application, beside the steps below.
mkdir "$work/aot"
cp -R "$work/Hello" "$work/aot/"
aot() {
    cd "$work/aot/Hello" && dotnet publish Hello.Tests -c Release &&
    ./Hello.Tests/bin/Release/net11.0/osx-arm64/publish/Hello.Tests
}
begin aot aot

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

# The disk image is made from the bundle again, beside the launches, which therefore open a copy of it.
mkdir "$work/launch"
ditto "$app" "$work/launch/Hello.app"
dmg() { dotnet publish Hello -c Release --no-restore -p:FujuPackage=true -p:FujuMacArchive=dmg; }
begin dmg dmg

step "launch the bundle and find its window"
end window
open -g -n "$work/launch/Hello.app"
found=""
for i in 1 2 3 4 5 6 7 8 9 10; do
    sleep 0.5
    found=$("$work/window-of" Hello 2>>"$log" || true)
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
    found=$("$work/window-of" Hello 2>>"$log" || true)
    [ -n "$found" ] && break
done
pkill -x Hello || true
wait $runner 2>/dev/null || true
[ -n "$found" ] || fail
ok "$found"

step "a disk image (FujuMacArchive=dmg)"
end dmg
dmg=Hello/bin/Release/net11.0/osx-arm64/package/Hello-1.0.0-osx-arm64.dmg
[ -f "$dmg" ] || fail
run hdiutil verify "$dmg"
ok "$(stat -f %z "$dmg") bytes, $(took dmg)"

step "THIRD-PARTY-NOTICES is what the generator writes"
end notices
ok "$(took notices)"

step "the same commit packed from another path gives the same Fuju.dll"
end second
mkdir -p "$work/first-dll" "$work/second-dll"
(cd "$work/first-dll" && unzip -qo "$feed/Fuju.$version.nupkg" lib/net11.0/Fuju.dll)
(cd "$work/second-dll" && unzip -qo "$work/second/artifacts/package/release/Fuju.$version.nupkg" lib/net11.0/Fuju.dll)
a=$(shasum -a 256 "$work/first-dll/lib/net11.0/Fuju.dll" | cut -c1-16)
b=$(shasum -a 256 "$work/second-dll/lib/net11.0/Fuju.dll" | cut -c1-16)
[ "$a" = "$b" ] || fail
ok "$a, $(took second)"

step "tests as a Native AOT executable"
end aot
ok "$(took aot)"

echo "E2E PASS"
