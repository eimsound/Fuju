#!/bin/sh
# The delivery end to end on Linux, outside the repository: packs the packages an application on Linux uses (Fuju,
# Fuju.Fluent, Fuju.Linux, Fuju.Native.<rid>, Fuju.Sdk, Fuju.Templates, Fuju.Testing) into a local feed, creates an application from the template in a temporary directory that restores only from that feed (and nuget.org
# for the SDK's own packages), builds it, runs its tests under the JIT and as a Native AOT test executable, runs it
# under the JIT (dotnet run, which links libfuju_native.so from the Fuju.Native package), publishes it, packages it (a
# tarball with the desktop entry, AppStream metainfo and icons, and a Flatpak manifest), checks those with
# desktop-file-validate, appstreamcli and flatpak-builder --show-manifest, unpacks the tarball into a prefix as a user
# would into ~/.local, and launches the unpacked application on headless sway and on Xvfb, waiting for its window,
# checking that it reports the application id the desktop entry is named after, and checking its first frame.
#
#   sh tools/delivery/e2e-linux.sh [--keep]
#
# The packages carry a fixed revision (FujuSourceRevisionId of zeros) instead of the commit, so that their assemblies
# do not change from one commit to the next and an unchanged project is not built again; the commit in the packages
# and their source link are checked by the release workflow. The pack runs no analyzers: they report on the code,
# change nothing in the packages, and run in every other build of it. The Native AOT tests run in a copy of the
# application beside the other steps and are reported last.
#
# Runs on a Linux machine with the .NET SDK of global.json, the native library built for it (native/build.sh), and
# sway, swaymsg, grim, Xvfb, xdpyinfo, xdotool, xprop, xwd, desktop-file-validate, appstreamcli, flatpak-builder and
# python3. The template, the NuGet cache and the CLI's home are in the temporary directory, which is removed at the end
# unless --keep is given. Prints one line per step and "E2E PASS" or the failing step with the end of the log. Takes
# several minutes.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
keep=${1:-}
work=$(mktemp -d /tmp/fuju-e2e.XXXXXX)
log="$work/log.txt"
servers=""
cleanup() {
    for pid in $servers $(jobs -p); do kill "$pid" 2>/dev/null || true; done
    [ "$keep" = "--keep" ] && echo "kept $work" || rm -rf "$work"
}
trap cleanup EXIT
step() { printf '%-64s' "$1"; }
ok() { echo "ok${1:+  ($1)}"; }
fail() { echo "FAIL${1:+ ($1)}"; echo "--- last lines of $log"; tail -40 "$log"; echo "E2E FAIL"; exit 1; }
run() { "$@" >>"$log" 2>&1 || fail; }
# A step started in the background with a log of its own (begin NAME COMMAND...), and waited for (end NAME): its log
# is added to the log, and the step fails if it failed. took NAME then says how long it ran.
begin() {
    name=$1; shift
    (from=$(date +%s); status=0; "$@" || status=$?; echo "$(( $(date +%s) - from )) s" >"$work/$name.took"; exit $status) \
        >"$work/$name.log" 2>&1 &
    eval "pid_$name=\$!"
}
end() { eval "pid=\$pid_$1"; status=0; wait "$pid" || status=$?; cat "$work/$1.log" >>"$log"; [ "$status" = 0 ] || fail; }
took() { cat "$work/$1.took"; }
# A package's file names, and one file's contents, without unzip.
zip_list() { python3 -I -c 'import sys, zipfile; print("\n".join(zipfile.ZipFile(sys.argv[1]).namelist()))' "$1"; }
zip_read() { python3 -I -c 'import sys, zipfile; sys.stdout.write(zipfile.ZipFile(sys.argv[1]).read(sys.argv[2]).decode())' "$1" "$2"; }

case "$(uname -m)" in aarch64) rid=linux-arm64 ;; x86_64) rid=linux-x64 ;; *) echo "unknown machine $(uname -m)"; exit 2 ;; esac
feed="$root/artifacts/package/release"
revision=0000000000000000000000000000000000000000

step "pack (the packages an application on Linux uses)"
rm -rf "$feed"
cat > "$work/packages.slnf" <<EOF
{"solution": {"path": "$root/Fuju.Linux.slnx", "projects": ["src/Fuju/Fuju.csproj", "src/Fuju.Fluent/Fuju.Fluent.csproj",
  "src/Fuju.Linux/Fuju.Linux.csproj", "src/Fuju.Native/Fuju.Native.csproj", "src/Fuju.Sdk/Fuju.Sdk.csproj",
  "src/Fuju.Templates/Fuju.Templates.csproj", "src/Fuju.Testing/Fuju.Testing.csproj"]}}
EOF
run dotnet pack "$work/packages.slnf" -c Release "-p:FujuSourceRevisionId=$revision" -p:RunAnalyzersDuringBuild=false
version=$(ls "$feed" | sed -n 's/^Fuju\.Sdk\.\(.*\)\.nupkg$/\1/p')
for package in Fuju Fuju.Fluent Fuju.Linux Fuju.Native.$rid Fuju.Sdk Fuju.Templates Fuju.Testing; do
    [ -f "$feed/$package.$version.nupkg" ] || fail "no $package.$version.nupkg"
done
ok "$version: $(ls "$feed" | grep -c '\.nupkg$') packages"

step "Fuju.Linux carries its build files"
files=$(zip_list "$feed/Fuju.Linux.$version.nupkg")
for file in Fuju.Linux.targets Fuju.Linux.ApplicationId.targets Fuju.Linux.Packaging.targets Fuju.Linux.Packaging.cs InstructionSetMessage.targets instruction-set-message.c Fuju.Linux.DefaultIcon.svg Fuju.Linux.DefaultIcon.png; do
    echo "$files" | grep -qx "buildTransitive/$file" || fail "no buildTransitive/$file"
done
zip_read "$feed/Fuju.Linux.$version.nupkg" buildTransitive/Fuju.Linux.targets | grep -q 'native/build/Fuju.Native.targets" Condition=".*_FujuRepositoryBuild' || fail "repository import not guarded"
zip_list "$feed/Fuju.Native.$rid.$version.nupkg" | grep -q '^native/.*/libfuju_native.a$' || fail "no archive in Fuju.Native.$rid"
ok

export DOTNET_CLI_HOME="$work/home"
export NUGET_PACKAGES="$work/nuget"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
mkdir -p "$DOTNET_CLI_HOME" "$NUGET_PACKAGES"
# Fuju's packages from the feed; everything else from nuget.org.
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
ok

step "dotnet new fuju -n Hello"
cd "$work"
run dotnet new fuju -n Hello
cd Hello
grep -q "\"Fuju.Sdk\": \"$version\"" global.json || fail
# The name replaces the template's MyApp, and the property the build reads keeps its own name.
grep -q "<FujuAppName>Hello</FujuAppName>" Hello/Hello.csproj || fail "the project lacks <FujuAppName>Hello</FujuAppName>"
ok

# The Native AOT tests, in a copy of the application, beside the steps below.
mkdir "$work/aot"
cp -R "$work/Hello" "$work/aot/"
aot() {
    cd "$work/aot/Hello" && dotnet publish Hello.Tests -c Release &&
    timeout 300 "./Hello.Tests/bin/Release/net11.0/$rid/publish/Hello.Tests"
}
begin aot aot

step "dotnet build"
start=$(date +%s)
run dotnet build Hello.slnx
so=Hello/bin/Debug/net11.0/libfuju_native.so
[ -f "$so" ] || fail "no $so"
# Check the archive the JIT library was linked from.
native=$(head -n 1 Hello/obj/Debug/net11.0/fuju-native/fuju_native/archive.txt)
echo "$native" >>"$log"
case "$native" in "$NUGET_PACKAGES/fuju.native.$rid/$version/native/"*) ;; *) fail "the native library is not the package's: $native" ;; esac
ok "$(( $(date +%s) - start )) s"

step "dotnet test (JIT)"
run timeout 600 dotnet test
tests=$(grep -Eo 'total: *[0-9]+' "$log" | tail -1 | grep -Eo '[0-9]+')
ok "$tests tests"

step "dotnet publish Hello (JIT, switching SVG variants)"
publish_jit() {
    run dotnet publish Hello -c Release -r "$rid" --self-contained false -p:PublishAot=false -o "$work/jit" "$@"
}
linked="Hello/obj/Release/net11.0/$rid/fuju-native/fuju_native"
published="$work/jit/libfuju_native.so"
run dotnet build Hello -c Release -r "$rid" --self-contained false -p:PublishAot=false
stamp=$(stat -c %y "$linked/libfuju_native.so")
publish_jit
run cmp "$linked/libfuju_native.so" "$published"
publish_jit --no-build -p:FujuSvgText=false
run cmp "$linked/notext/libfuju_native.so" "$published"
publish_jit --no-build
run cmp "$linked/libfuju_native.so" "$published"
[ "$(stat -c %y "$linked/libfuju_native.so")" = "$stamp" ] || fail "unchanged archive relinked"
ok

step "dotnet publish Hello -c Release (Native AOT)"
run dotnet publish Hello -c Release
exe="Hello/bin/Release/net11.0/$rid/publish/Hello"
[ -x "$exe" ] || fail
[ ! -e "${exe%/*}/libfuju_native.so" ] || fail "Native AOT published a shared library"
ok "$(stat -c %s "$exe") bytes"

# The template's FujuBundleIdentifier, com.example.<name in lower case>, is the application id on Linux too.
id=com.example.hello

step "the checking tools"
for tool in desktop-file-validate appstreamcli flatpak-builder; do command -v $tool >/dev/null 2>&1 || fail "no $tool"; done
ok "$(appstreamcli --version | head -1), $(flatpak-builder --version)"

step "dotnet publish Hello -c Release -p:FujuPackage=true"
run dotnet publish Hello -c Release -p:FujuPackage=true
package="Hello/bin/Release/net11.0/$rid/package"
tarball="$package/Hello-1.0.0-$rid.tar.gz"
[ -f "$tarball" ] || fail "no $tarball"
listing=$(tar -tzvf "$tarball")
echo "$listing" >>"$log"
files="bin/Hello share/applications/$id.desktop share/metainfo/$id.metainfo.xml"
for size in 16 24 32 48 64 128 256 512; do files="$files share/icons/hicolor/${size}x$size/apps/$id.png"; done
for entry in $files; do
    echo "$listing" | grep -q " $entry\$" || fail "no $entry"
done
echo "$listing" | grep -q '^-rwxr-xr-x .* bin/Hello$' || fail "bin/Hello is not executable"
[ "$(echo "$listing" | grep -c '^-')" = "$(echo $files | wc -w)" ] || fail "unexpected files"
ok "$(stat -c %s "$tarball") bytes, $(echo $files | wc -w) files"

step "the package's metadata passes the freedesktop and Flatpak tools"
tree="$package/Hello-1.0.0-$rid"
run desktop-file-validate "$tree/share/applications/$id.desktop"
# Errors fail; the template sets no FujuAppUrl, so AppStream warns that the homepage is missing, and only that.
appstreamcli validate --no-net --no-color "$tree/share/metainfo/$id.metainfo.xml" > "$work/appstream.txt" 2>&1 || true
cat "$work/appstream.txt" >>"$log"
grep -q '^E:' "$work/appstream.txt" && fail "appstreamcli: errors"
[ "$(grep -c '^W:' "$work/appstream.txt")" = "$(grep -c '^W: .*url-homepage-missing' "$work/appstream.txt")" ] || fail "appstreamcli: warnings"
manifest="$package/$id.json"
[ -f "$manifest" ] || fail "no $manifest"
run flatpak-builder --show-manifest "$manifest"
python3 -I - "$manifest" "$(basename "$tarball")" "$(sha256sum "$tarball" | cut -c1-64)" "$id" >>"$log" 2>&1 <<'PY' || fail "manifest"
import json, sys
m = json.load(open(sys.argv[1]))
source = m["modules"][0]["sources"][0]
assert m["id"] == sys.argv[4] and m["command"] == "Hello", m
assert m["runtime"] == "org.freedesktop.Platform" and m["sdk"] == "org.freedesktop.Sdk", m
assert {"--socket=wayland", "--socket=fallback-x11", "--share=ipc", "--device=dri"} <= set(m["finish-args"]), m
assert source["type"] == "archive" and source["path"] == sys.argv[2] and source["sha256"] == sys.argv[3], source
PY
ok "$(grep -c '^W:' "$work/appstream.txt") AppStream warning (no homepage)"

step "unpack into a prefix (as tar -xzf ... -C ~/.local)"
prefix="$work/prefix"
mkdir -p "$prefix"
run tar -xzf "$tarball" -C "$prefix"
entry="$prefix/share/applications/$id.desktop"
cat "$entry" >>"$log"
grep -qx 'Name=Hello' "$entry" && grep -qx 'Exec=Hello' "$entry" && grep -qx "Icon=$id" "$entry" \
    && grep -qx 'Type=Application' "$entry" && grep -qx 'Categories=Utility;' "$entry" && grep -qx "StartupWMClass=$id" "$entry" || fail "desktop entry"
ok

# Launched as the desktop would, by name on PATH, without the repository or the SDK.
export PATH="$prefix/bin:$PATH"
export XDG_RUNTIME_DIR="$work/run"
mkdir -m 700 "$XDG_RUNTIME_DIR"

step "launch on headless sway and check the first frame"
cat > "$work/sway.conf" <<EOF
output HEADLESS-1 resolution 1024x768 position 0 0 scale 1
for_window [app_id=".*"] floating enable, border none, move position 0 0
focus_follows_mouse no
xwayland disable
EOF
WLR_BACKENDS=headless WLR_RENDERER=pixman WLR_LIBINPUT_NO_DEVICES=1 sway -c "$work/sway.conf" >>"$log" 2>&1 &
servers="$servers $!"
ipc=""
for i in $(seq 1 100); do
    ipc=$(ls "$XDG_RUNTIME_DIR"/sway-ipc.*.sock 2>/dev/null | head -1 || true)
    [ -S "$XDG_RUNTIME_DIR/wayland-1" ] && [ -n "$ipc" ] && break
    sleep 0.1
done
[ -n "$ipc" ] || fail "sway did not start"
(cd / && env -u DISPLAY WAYLAND_DISPLAY=wayland-1 Hello) >>"$log" 2>&1 &
app=$!
found=""
for i in $(seq 1 100); do
    swaymsg -s "$ipc" -t get_tree > "$work/tree.json" 2>>"$log" || true
    grep -q "\"app_id\": \"$id\"" "$work/tree.json" && found=yes && break
    kill -0 $app 2>/dev/null || break
    sleep 0.1
done
[ -n "$found" ] || { kill $app 2>/dev/null; fail "no window with app_id $id"; }
sleep 1
swaymsg -s "$ipc" -t get_tree > "$work/tree.json"
run env WAYLAND_DISPLAY=wayland-1 grim -t ppm "$work/sway.ppm"
frame=$(python3 -I "$root/tools/delivery/first-frame-linux.py" sway "$work/tree.json" "$work/sway.ppm" "$id" 2>&1) || { kill $app; echo "$frame" >>"$log"; fail "$frame"; }
kill $app 2>/dev/null || true
wait $app 2>/dev/null || true
ok "app_id $id, $frame"

step "dotnet run on sway (the JIT build loads libfuju_native.so)"
(cd "$work/Hello" && env -u DISPLAY WAYLAND_DISPLAY=wayland-1 dotnet run --project Hello) >>"$log" 2>&1 &
runner=$!
found=""
for i in $(seq 1 600); do
    swaymsg -s "$ipc" -t get_tree 2>>"$log" | grep -q "\"app_id\": \"$id\"" && found=yes && break
    kill -0 $runner 2>/dev/null || break
    sleep 0.1
done
pkill -x Hello 2>/dev/null || true
wait $runner 2>/dev/null || true
[ -n "$found" ] || fail "dotnet run opened no window"
ok

step "launch on Xvfb and check the first frame"
Xvfb :57 -screen 0 1024x768x24 -nolisten tcp -noreset >>"$log" 2>&1 &
servers="$servers $!"
for i in $(seq 1 100); do
    DISPLAY=:57 xdpyinfo >/dev/null 2>&1 && break
    sleep 0.1
done
(cd / && env -u WAYLAND_DISPLAY DISPLAY=:57 Hello) >>"$log" 2>&1 &
app=$!
window=""
for i in $(seq 1 100); do
    window=$(DISPLAY=:57 xdotool search --classname "^$(echo "$id" | sed 's/\./\\./g')\$" 2>/dev/null | head -1 || true)
    [ -n "$window" ] && break
    kill -0 $app 2>/dev/null || break
    sleep 0.1
done
[ -n "$window" ] || { kill $app 2>/dev/null; fail "no window of class $id"; }
sleep 1
class=$(DISPLAY=:57 xprop -id "$window" WM_CLASS)
echo "$class" >>"$log"
[ "$class" = "WM_CLASS(STRING) = \"$id\", \"$id\"" ] || { kill $app; fail "$class"; }
run env DISPLAY=:57 xwd -silent -id "$window" -out "$work/x11.xwd"
frame=$(python3 -I "$root/tools/delivery/first-frame-linux.py" xwd "$work/x11.xwd" 2>&1) || { kill $app; echo "$frame" >>"$log"; fail "$frame"; }
kill $app 2>/dev/null || true
wait $app 2>/dev/null || true
ok "WM_CLASS $id, $frame"

step "tests as a Native AOT executable"
end aot
ok "$(took aot)"

echo "E2E PASS"
