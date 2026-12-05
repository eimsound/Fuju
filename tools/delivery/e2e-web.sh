#!/bin/sh
# The web delivery end to end, outside the repository: packs Fuju's browser packages (Fuju, Fuju.Fluent, Fuju.Web,
# Fuju.Native.browser-wasm, Fuju.Sdk, Fuju.Templates, Fuju.Testing) into a local feed, installs the template into a
# temporary CLI home, creates an application with dotnet new fuju-web, runs its tests, publishes and packages it
# (-p:FujuPackage=true), checks the packaged static site and .zip archive, and verifies first-frame boot and zero
# console/page errors in headless Chromium when Playwright and Chromium are available.
#
#   sh tools/delivery/e2e-web.sh [--keep]
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
keep=${1:-}
native_manifest="$root/native/out/wasm32-unknown-emscripten/manifest.txt"
notext_manifest="$root/native/out/variants/wasm32-unknown-emscripten-notext/manifest.txt"
[ -f "$native_manifest" ] && [ -f "$notext_manifest" ] || {
    echo "e2e-web.sh: build wasm32-unknown-emscripten and notext first (sh native/build.sh wasm32-unknown-emscripten)" >&2
    exit 2
}

# The physical path: the WebAssembly SDK does not find its own files through a symbolic link (/tmp on macOS).
work=$(cd "$(mktemp -d /tmp/fuju-web-e2e.XXXXXX)" && pwd -P)
log="$work/log.txt"
cleanup() {
    [ "$keep" = "--keep" ] && echo "kept $work" || rm -rf "$work"
}
trap cleanup EXIT
step() { printf '%-64s' "$1"; }
ok() { echo "ok${1:+  ($1)}"; }
fail() { echo "FAIL${1:+ ($1)}"; echo "--- last lines of $log"; tail -50 "$log"; echo "E2E FAIL"; exit 1; }
run() { "$@" >>"$log" 2>&1 || fail; }
zip_list() { python3 -I -c 'import sys, zipfile; print("\n".join(zipfile.ZipFile(sys.argv[1]).namelist()))' "$1"; }

feed="$root/artifacts/package/release"
revision=0000000000000000000000000000000000000000

step "pack (web packages and browser-wasm native feed)"
rm -rf "$feed"
for project in src/Fuju/Fuju.csproj src/Fuju.Fluent/Fuju.Fluent.csproj src/Fuju.Web/Fuju.Web.csproj src/Fuju.Testing/Fuju.Testing.csproj src/Fuju.Sdk/Fuju.Sdk.csproj src/Fuju.Templates/Fuju.Templates.csproj; do
    run dotnet pack "$root/$project" -c Release "-p:FujuSourceRevisionId=$revision" -p:RunAnalyzersDuringBuild=false
done
run dotnet pack "$root/src/Fuju.Native/Fuju.Native.csproj" -c Release "-p:FujuSourceRevisionId=$revision" -p:FujuNativeRid=browser-wasm

version=$(ls "$feed" | sed -n 's/^Fuju\.Sdk\.\(.*\)\.nupkg$/\1/p')
[ -n "$version" ] || fail "no Fuju.Sdk package produced"
for package in Fuju Fuju.Fluent Fuju.Web Fuju.Testing Fuju.Sdk Fuju.Templates Fuju.Native.browser-wasm; do
    [ -f "$feed/$package.$version.nupkg" ] || fail "no $package.$version.nupkg"
done
ok "$version: $(ls "$feed" | grep -c '\.nupkg$') packages"

step "inspect Fuju.Web and Fuju.Native.browser-wasm packages"
web_files=$(zip_list "$feed/Fuju.Web.$version.nupkg")
for entry in buildTransitive/Fuju.Web.targets buildTransitive/Fuju.Web.Assets.cs host/index.html host/fuju.js js/fuju_web.lib.js fonts/default.ttf native/fuju_web_stubs.c; do
    echo "$web_files" | grep -qx "$entry" || fail "missing $entry in Fuju.Web.$version.nupkg"
done
[ -f "$feed/Fuju.Web.$version.snupkg" ] || fail "no Fuju.Web.$version.snupkg"
python3 -I - "$feed/Fuju.Web.$version.snupkg" "$revision" >>"$log" 2>&1 <<'PY' || fail "snupkg check"
import sys, zipfile
snupkg, rev = sys.argv[1], sys.argv[2]
expected_src = f"raw.githubusercontent.com/eimsound/Fuju/{rev}/*".encode("ascii")
pdb_count = 0
with zipfile.ZipFile(snupkg) as zf:
    for name in zf.namelist():
        if not name.endswith(".pdb"):
            continue
        pdb_count += 1
        data = zf.read(name)
        assert expected_src in data, f"PDB missing source link: {name}"
        assert b"/home/" not in data and b"/Users/" not in data, f"PDB leaks build machine path: {name}"
assert pdb_count > 0, "no PDB in Fuju.Web.snupkg"
PY

native_files=$(zip_list "$feed/Fuju.Native.browser-wasm.$version.nupkg")
echo "$native_files" | grep -qx 'native/wasm32-unknown-emscripten/fuju_native.a' || fail "missing fuju_native.a in Fuju.Native.browser-wasm"
echo "$native_files" | grep -qx 'native/variants/wasm32-unknown-emscripten-notext/fuju_native.a' || fail "missing notext fuju_native.a in Fuju.Native.browser-wasm"
ok

export DOTNET_CLI_HOME="$work/home"
export NUGET_PACKAGES="$work/nuget"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_UI_LANGUAGE=en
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
ok

step "dotnet new fuju-web -n Hello"
cd "$work"
run dotnet new fuju-web -n Hello
cd "$work/Hello"
grep -q "\"Fuju.Sdk\": \"$version\"" global.json || fail "global.json lacks Fuju.Sdk $version"
ok

step "dotnet test (Hello.Tests)"
start=$(date +%s)
run timeout 600 dotnet test
tests=$(grep -Eo 'total: *[0-9]+|总计: *[0-9]+' "$log" | tail -1 | grep -Eo '[0-9]+' || true)
ok "${tests:-ok} tests ($(( $(date +%s) - start )) s)"

step "dotnet publish Hello -c Release -p:FujuPackage=true"
start=$(date +%s)
cache_arg=""
if [ -n "${FUJU_WEB_CACHE_DIR:-}" ]; then
    cache_arg="-p:FujuWebCacheDirectory=$FUJU_WEB_CACHE_DIR"
fi
run timeout 900 dotnet publish Hello/Hello.csproj -c Release -p:FujuPackage=true $cache_arg
output_path=$(dotnet msbuild Hello/Hello.csproj -p:Configuration=Release -getProperty:OutputPath 2>>"$log") || fail "getProperty OutputPath"
output_path=$(printf '%s' "$output_path" | tr '\\' '/' | tr -d '\r\n')
pkg_dir="Hello/${output_path}package/"
[ -d "$pkg_dir" ] || fail "missing FujuPackageDir: $pkg_dir"
site_dir="${pkg_dir}Hello-1.0.0-browser-wasm"
zip_file="${pkg_dir}Hello-1.0.0-browser-wasm.zip"
[ -d "$site_dir" ] || fail "missing packaged site dir: $site_dir"
[ -f "$zip_file" ] || fail "missing packaged archive: $zip_file"
[ -f "$site_dir/index.html" ] || fail "missing index.html"
grep -q '<title>Hello</title>' "$site_dir/index.html" || fail "index.html missing Hello title"
[ -f "$site_dir/fuju-fonts.json" ] || fail "missing fuju-fonts.json"
[ -f "$site_dir/fuju-fonts/default.ttf" ] || fail "missing fuju-fonts/default.ttf"
[ -d "$site_dir/_framework" ] || fail "missing _framework/"
ok "$(stat -c %s "$zip_file") bytes zip ($(( $(date +%s) - start )) s)"

step "headless Chromium boot and first-frame check"
chrome_bin="${PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH:-}"
if [ -z "$chrome_bin" ]; then
    for candidate in chromium chromium-browser google-chrome \
        "$HOME"/.cache/ms-playwright/chromium-*/chrome-linux*/chrome; do
        if [ -x "$candidate" ]; then
            chrome_bin=$candidate
            break
        elif command -v "$candidate" >/dev/null 2>&1; then
            chrome_bin=$(command -v "$candidate")
            break
        fi
    done
fi

py_runner=""
if command -v uv >/dev/null 2>&1 && [ -n "$chrome_bin" ]; then
    py_runner="uv run --with playwright python3"
elif python3 -c "import playwright" >/dev/null 2>&1; then
    py_runner="python3"
fi

if [ -z "$py_runner" ] || [ -z "$chrome_bin" ]; then
    if [ "${FUJU_E2E_REQUIRE_BROWSER:-}" = "1" ]; then
        fail "browser smoke required but Playwright/Chromium was not found (chrome='$chrome_bin')"
    fi
    ok "skipped (no local Playwright/Chromium)"
else
    cat > "$work/check_browser.py" <<'PY'
import functools
import http.server
import mimetypes
import socketserver
import sys
import threading
from playwright.sync_api import sync_playwright

site_dir = sys.argv[1]
chrome_bin = sys.argv[2]

mimetypes.add_type("application/wasm", ".wasm")
mimetypes.add_type("application/javascript", ".js")
mimetypes.add_type("application/json", ".json")
mimetypes.add_type("font/ttf", ".ttf")

class QuietHandler(http.server.SimpleHTTPRequestHandler):
    def log_message(self, format, *args):
        pass

handler = functools.partial(QuietHandler, directory=site_dir)
with socketserver.TCPServer(("127.0.0.1", 0), handler) as httpd:
    port = httpd.server_address[1]
    thread = threading.Thread(target=httpd.serve_forever, daemon=True)
    thread.start()
    try:
        with sync_playwright() as p:
            browser = p.chromium.launch(
                executable_path=chrome_bin,
                headless=True,
                args=["--enable-unsafe-swiftshader", "--use-gl=angle", "--no-sandbox"],
            )
            page = browser.new_page(viewport={"width": 800, "height": 600})
            page_errors = []
            console_errors = []
            console_logs = []
            failed_requests = []
            page.on("pageerror", lambda err: page_errors.append(str(err)))
            page.on("console", lambda msg: (
                console_logs.append(f"[{msg.type}] {msg.text}"),
                console_errors.append(msg.text) if msg.type == "error" else None,
            ))
            page.on("response", lambda resp: failed_requests.append(f"{resp.status} {resp.url}") if resp.status >= 400 else None)
            page.add_init_script("""
                window.__fujuFirstFrameSeen = false;
                window.__fujuBackendSeen = null;
                window.__fujuErrorSeen = null;
                window.addEventListener('fuju:first-frame', (e) => { window.__fujuFirstFrameSeen = e.detail || true; });
                window.addEventListener('fuju:backend', (e) => { window.__fujuBackendSeen = e.detail; });
                window.addEventListener('fuju:error', (e) => { window.__fujuErrorSeen = e.detail; });
            """)
            page.goto(f"http://127.0.0.1:{port}/index.html", wait_until="domcontentloaded", timeout=60000)
            try:
                page.wait_for_function(
                    "() => Boolean(window.__fujuFirstFrameSeen) || Boolean(document.querySelector('[data-fuju-failed]')) || Boolean(document.querySelector('[data-fuju-exited]'))",
                    timeout=60000,
                )
            except Exception as exc:
                state = page.evaluate("""() => {
                    const host = document.getElementById('fuju') || document.body;
                    return {
                        attrs: Array.from(host.attributes || []).map(a => `${a.name}=${a.value}`),
                        failedText: document.querySelector('.fuju-failed')?.textContent || '',
                        innerHtml: document.body.innerHTML.slice(0, 1000)
                    };
                }""")
                print("WAIT TIMEOUT:", exc, "STATE:", state, "LOGS:", console_logs, "HTTP:", failed_requests, "PAGE_ERRORS:", page_errors, file=sys.stderr)
                raise
            info = page.evaluate("""() => {
                const host = document.getElementById('fuju') || document.body;
                const canvas = document.querySelector('canvas');
                return {
                    title: document.title,
                    firstFrame: window.__fujuFirstFrameSeen,
                    backend: window.__fujuBackendSeen,
                    error: window.__fujuErrorSeen,
                    failed: host.hasAttribute('data-fuju-failed'),
                    failedText: document.querySelector('.fuju-failed')?.textContent || '',
                    exited: host.hasAttribute('data-fuju-exited'),
                    canvasCount: document.querySelectorAll('canvas').length,
                    width: canvas ? canvas.width : 0,
                    height: canvas ? canvas.height : 0,
                    textContent: document.body.innerText || ''
                };
            }""")
            if not info["firstFrame"] or info["failed"] or info["exited"]:
                print("DIAGNOSTICS:", info, "LOGS:", console_logs, "HTTP:", failed_requests, "PAGE_ERRORS:", page_errors, file=sys.stderr)
            shot = page.screenshot()
            assert info["title"] == "Hello", f"unexpected title: {info}"
            assert info["firstFrame"] and not info["failed"], f"app failed before first frame: {info}"
            assert info["canvasCount"] >= 1 and info["width"] > 0 and info["height"] > 0, f"missing canvas: {info}"
            assert len(shot) > 5000, f"screenshot suspiciously tiny ({len(shot)} bytes)"
            assert not failed_requests, f"failed HTTP requests: {failed_requests}"
            assert not page_errors, f"page errors: {page_errors}"
            assert not console_errors, f"console errors: {console_errors}"
            print(f"backend={info['backend']} canvas={info['width']}x{info['height']} screenshot={len(shot)}B")
            browser.close()
    finally:
        httpd.shutdown()
PY
    run $py_runner "$work/check_browser.py" "$site_dir" "$chrome_bin"
    ok "$(tail -1 "$log")"
fi

echo "E2E PASS"
