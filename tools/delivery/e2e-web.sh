#!/bin/sh
# The web delivery end to end, outside the repository: packs Fuju's browser packages (Fuju, Fuju.Fluent, Fuju.Web,
# Fuju.Native.browser-wasm, Fuju.Sdk, Fuju.Templates, Fuju.Testing) into a local feed, installs the template into a
# temporary CLI home, creates an application with dotnet new fuju-web, runs its tests, publishes and packages it
# (-p:FujuPackage=true), checks the packaged static site and .zip archive, and verifies first-frame boot and zero
# console/page errors in headless Chromium when Playwright and Chromium are available.
#
#   sh tools/delivery/e2e-web.sh [--keep]
#   FUJU_E2E_WEB_PART=app|probe sh tools/delivery/e2e-web.sh   one part after the pack (CI runs them in jobs of their
#                                                             own): app tests, publishes and boots the application;
#                                                             probe publishes the second one, reads its
#                                                             accessibility tree back and round-trips a clipboard
#                                                             image through the browser's Clipboard API
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
keep=${1:-}
part=${FUJU_E2E_WEB_PART:-}
case "$part" in ""|app|probe) ;; *) echo "e2e-web.sh: FUJU_E2E_WEB_PART is app or probe" >&2; exit 2 ;; esac
# runs PART: whether this run runs that part.
runs() { [ -z "$part" ] || [ "$part" = "$1" ]; }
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

cache_arg=""
if [ -n "${FUJU_WEB_CACHE_DIR:-}" ]; then
    cache_arg="-p:FujuWebCacheDirectory=$FUJU_WEB_CACHE_DIR"
fi

if runs app; then
step "dotnet new fuju-web -n Hello"
cd "$work"
run dotnet new fuju-web -n Hello
cd "$work/Hello"
grep -q "\"Fuju.Sdk\": \"$version\"" global.json || fail "global.json lacks Fuju.Sdk $version"
# The name replaces the template's MyApp, and the property the build reads keeps its own name.
grep -q "<FujuAppName>Hello</FujuAppName>" Hello/Hello.csproj || fail "the project lacks <FujuAppName>Hello</FujuAppName>"
ok

step "dotnet test (Hello.Tests)"
start=$(date +%s)
run timeout 600 dotnet test
tests=$(grep -Eo 'total: *[0-9]+|总计: *[0-9]+' "$log" | tail -1 | grep -Eo '[0-9]+' || true)
ok "${tests:-ok} tests ($(( $(date +%s) - start )) s)"

step "dotnet publish Hello -c Release -p:FujuPackage=true"
start=$(date +%s)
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
ok "$(wc -c <"$zip_file" | tr -d ' ') bytes zip ($(( $(date +%s) - start )) s)"
fi

chrome_bin="${PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH:-}"
if [ -z "$chrome_bin" ]; then
    for candidate in chromium chromium-browser google-chrome \
        "$HOME"/.cache/ms-playwright/chromium-*/chrome-linux*/chrome \
        "$HOME"/Library/Caches/ms-playwright/chromium-*/chrome-mac*/"Google Chrome for Testing.app"/Contents/MacOS/"Google Chrome for Testing"; do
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
    py_runner="uv run --no-project --with playwright==1.65.3 python3"
elif python3 -c "import playwright" >/dev/null 2>&1; then
    py_runner="python3"
fi

if [ -z "$py_runner" ] || [ -z "$chrome_bin" ]; then
    step "the browser steps"
    if [ "${FUJU_E2E_REQUIRE_BROWSER:-}" = "1" ]; then
        fail "browser smoke required but Playwright/Chromium was not found (chrome='$chrome_bin')"
    fi
    ok "skipped (no local Playwright/Chromium)"
else
    if runs app; then
    step "headless Chromium boot and first-frame check"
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

    if runs probe; then
    # A second application from the template, whose page has the controls the accessibility mirror must expose: the
    # browser's own accessibility tree is read back and must follow Fuju's focus, keep the field it types into, and
    # carry each control's role and state.
    step "accessibility mirror in headless Chromium (Probe)"
    cd "$work"
    run dotnet new fuju-web -n Probe
    cat > "$work/Probe/Probe/Counter.cs" <<'CS'
using Fuju;
using Fuju.Imaging;
using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;
using static Fuju.Fluent.FluentUI;

namespace Probe;

public sealed partial class Counter : Component
{
    private static readonly string[] s_fruits = ["Apple", "Banana", "Cherry"];
    private static readonly string[] s_baskets = ["Small", "Large"];

    [State] public partial string? Name { get; set; }
    [State] public partial bool Bold { get; set; }
    [State] public partial bool Agree { get; set; }
    [State] public partial string ClipboardStatus { get; set; } = "none";

    // Written as the page is unloaded (pagehide raises App.Ending, which tears the window down), read after a reload.
    private static readonly Setting<string> s_ended = AppSettings.String("ended");

    protected override void OnUnmount() => s_ended.Value = "yes";

    protected override Node Build() =>
        Row(Column(
            Text("Probe").Heading(1),
            Image(Fuju.Imaging.SvgSource.FromText("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"120\" height=\"24\"><text x=\"0\" y=\"18\" font-size=\"16\" font-family=\"sans-serif\">SVG text</text></svg>")).Width(120).Height(24),
            TextField(() => Name ?? "", v => Name = v).AccessibleName("Name").TestId("field"),
            Text(() => "Echo " + Name).TestId("echo")
                .DropTarget(DragEffects.Copy, DataFormat.Files)
                .OnDrop(async e =>
                {
                    if (await e.Data.GetFilesAsync() is [FileItem file])
                        Name = file.Name + " " + await file.ReadAllTextAsync(Unmounted);
                }),
            ToggleButton("Bold", () => Bold, v => Bold = v).TestId("toggle"),
            CheckBox("Agree", () => Agree, v => Agree = v).TestId("agree"),
            ListView(() => s_fruits, f => f, f => Text(f)).Selects(SelectionMode.Single).AccessibleName("Fruits")
                .TestId("fruits").Height(130),
            Button("Save", () => AppWindow.Current.Announce("Saved")).TestId("save"),
            Button("Copy image", async () =>
            {
                AppWindow window = AppWindow.Current;
                ClipboardStatus = window.Clipboard is { } clipboard && await clipboard.SetImageAsync(Convert.FromBase64String(
                    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg=="))
                    ? "copied" : "copy failed";
            }).TestId("clipboard-copy"),
            Button("Paste image", async () =>
            {
                AppWindow window = AppWindow.Current;
                byte[]? png = window.Clipboard is { } clipboard ? await clipboard.GetImageAsync() : null;
                if (png is not null && PngDecoder.IsPng(png))
                {
                    DecodedImage image = new PngDecoder().Decode(png, default, CancellationToken.None);
                    ClipboardStatus = $"pasted {image.Width}x{image.Height}";
                }
                else
                {
                    ClipboardStatus = "no image";
                }
            }).TestId("clipboard-paste"),
            Text(() => ClipboardStatus).TestId("clipboard")
        ).Gap(8).Width(300), Column(
            ListView(() => s_baskets, b => b, b => Text(b)).Selects(SelectionMode.Multiple).AccessibleName("Baskets")
                .TestId("baskets").Height(110),
            CalendarView(new DateOnly(2025, 3, 15)).TestId("calendar"),
            CalendarDatePicker(new DateOnly(2025, 3, 15)).AccessibleName("Date").TestId("date"),
            Text(() => "Ended " + (s_ended.Value is { Length: > 0 } ended ? ended : "no")).TestId("ended")
        ).Gap(8).Width(300)).Padding(16).Gap(16);
}
CS
    cd "$work/Probe"
    run timeout 900 dotnet publish Probe/Probe.csproj -c Release -p:FujuPackage=true $cache_arg
    probe_output=$(dotnet msbuild Probe/Probe.csproj -p:Configuration=Release -getProperty:OutputPath 2>>"$log") || fail "getProperty OutputPath"
    probe_output=$(printf '%s' "$probe_output" | tr '\\' '/' | tr -d '\r\n')
    probe_site="Probe/${probe_output}package/Probe-1.0.0-browser-wasm"
    [ -f "$probe_site/index.html" ] || fail "missing $probe_site/index.html"
    cat > "$work/check_a11y.py" <<'PY'
import functools
import http.server
import mimetypes
import socketserver
import sys
import threading
import time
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

def wait(predicate, what, timeout=10.0):
    end = time.time() + timeout
    while True:
        value = predicate()
        if value:
            return value
        if time.time() > end:
            raise AssertionError("timed out waiting for " + what)
        time.sleep(0.05)

def prop(node, name):
    for p in node.get("properties", []):
        if p["name"] == name:
            return p["value"].get("value")
    return None

def text(node, key):
    return (node.get(key) or {}).get("value") or ""

handler = functools.partial(QuietHandler, directory=site_dir)
with socketserver.TCPServer(("127.0.0.1", 0), handler) as httpd:
    port = httpd.server_address[1]
    threading.Thread(target=httpd.serve_forever, daemon=True).start()
    try:
        with sync_playwright() as p:
            browser = p.chromium.launch(executable_path=chrome_bin, headless=True,
                args=["--enable-unsafe-swiftshader", "--use-gl=angle", "--no-sandbox", "--force-renderer-accessibility"])
            context = browser.new_context(viewport={"width": 800, "height": 600},
                permissions=["clipboard-read", "clipboard-write"])
            page = context.new_page()
            errors = []
            page.on("pageerror", lambda err: errors.append(str(err)))
            page.on("console", lambda msg: errors.append(msg.text) if msg.type == "error" else None)
            page.goto(f"http://127.0.0.1:{port}/index.html", wait_until="domcontentloaded", timeout=60000)
            page.wait_for_selector(".fuju-a11y [data-testid=field]", state="attached", timeout=60000)
            cdp = page.context.new_cdp_session(page)
            cdp.send("Accessibility.enable")
            cdp.send("DOM.enable")

            def ax_nodes():
                return [n for n in cdp.send("Accessibility.getFullAXTree")["nodes"] if not n.get("ignored")]

            def backend_id(expression):
                result = cdp.send("Runtime.evaluate", {"expression": expression})["result"]
                if "objectId" not in result:
                    return None
                return cdp.send("DOM.describeNode", {"objectId": result["objectId"]})["node"]["backendNodeId"]

            def ax_focused():
                focused = [n for n in ax_nodes() if prop(n, "focused") and text(n, "role") != "RootWebArea"]
                return focused[0] if len(focused) == 1 else None

            def fuju_focus_id():
                return page.evaluate("() => { const e = document.querySelector('.fuju-a11y [data-fuju-focused]'); return e ? e.getAttribute('data-fuju-a11y-id') : null; }")

            def check_focus(what):
                # The element assistive technologies see as focused is the mirror of Fuju's focused element, and it is
                # not hidden from them.
                def settled():
                    node = ax_focused()
                    return node if node and node.get("backendDOMNodeId") == backend_id("document.querySelector('.fuju-a11y [data-fuju-focused]')") else None
                node = wait(settled, "the accessibility focus to reach Fuju's focused element (" + what + ")")
                hidden = page.evaluate("() => !!document.activeElement.closest('[aria-hidden=true]')")
                assert not hidden, "the focused element is inside aria-hidden (" + what + ")"
                return node

            def tab_to(test_id):
                for _ in range(12):
                    before = fuju_focus_id()
                    page.keyboard.press("Tab")
                    wait(lambda: fuju_focus_id() != before, "Fuju's focus to move")
                    node = check_focus("Tab")
                    if page.evaluate("() => document.querySelector('.fuju-a11y [data-fuju-focused]').getAttribute('data-testid')") == test_id:
                        return node
                raise AssertionError("Tab never reached " + test_id)

            def echo():
                return page.evaluate("() => document.querySelector('.fuju-a11y [data-testid=echo]').textContent")

            # Typing keeps the same element and the focus, keystroke after keystroke, and a composition commits.
            field = tab_to("field")
            assert text(field, "role") == "textbox" and text(field, "name") == "Name", f"field: {field}"
            # Every element of the mirror, the field among them, stays the same element while the text changes.
            page.evaluate("() => { window.__field = document.activeElement; window.__mirror = Array.from(document.querySelectorAll('.fuju-a11y [data-fuju-a11y-id]')); }")
            same = "() => document.activeElement === window.__field && window.__mirror.every(e => e.isConnected)"
            for ch in "ab":
                page.keyboard.type(ch)
                wait(lambda: page.evaluate(same), "the field to keep the focus after typing")
            wait(lambda: echo() == "Echo ab", "the text typed to arrive")
            assert page.evaluate(same), "the mirror's elements were replaced while typing"
            cdp.send("Input.imeSetComposition", {"text": "に", "selectionStart": 1, "selectionEnd": 1})
            cdp.send("Input.imeSetComposition", {"text": "にほ", "selectionStart": 2, "selectionEnd": 2})
            cdp.send("Input.insertText", {"text": "日本"})
            wait(lambda: echo() == "Echo ab日本", "the composition to commit")
            # A composition over text already there (a reconversion) replaces it.
            cdp.send("Input.imeSetComposition", {"text": "AB", "selectionStart": 2, "selectionEnd": 2, "replacementStart": 0, "replacementEnd": 2})
            cdp.send("Input.insertText", {"text": "AB"})
            wait(lambda: echo() == "Echo AB日本", "the reconversion to replace the text")
            assert page.evaluate(same), "the field lost the focus or the mirror its elements during the composition"
            field = wait(lambda: (lambda n: n if n and text(n, "value") == "AB日本" else None)(check_focus("field")),
                         "the field's value to reach the accessibility tree")

            # A toggle button is a button that is pressed or not.
            toggle = tab_to("toggle")
            assert text(toggle, "role") == "button" and prop(toggle, "pressed") in ("false", False), f"toggle: {toggle}"
            page.keyboard.press("Space")
            wait(lambda: prop(check_focus("toggle"), "pressed") in ("true", True), "the toggle button to be pressed")

            agree = tab_to("agree")
            assert text(agree, "role") == "checkbox" and prop(agree, "checked") in ("false", False), f"check box: {agree}"
            page.keyboard.press("Space")
            wait(lambda: prop(check_focus("agree"), "checked") in ("true", True), "the check box to be checked")

            # A list whose items are selected is a list box of options.
            fruits = tab_to("fruits")
            assert text(fruits, "role") == "listbox", f"list: {fruits}"
            page.keyboard.press("ArrowDown")
            options = lambda: [n for n in ax_nodes() if text(n, "role") == "option" and text(n, "name") in ("Apple", "Banana", "Cherry")]
            wait(lambda: any(prop(n, "selected") in ("true", True) for n in options()), "an option to be selected")
            assert len(options()) == 3, f"options: {options()}"

            # An announcement reaches a live region.
            tab_to("save")
            regions = "() => Array.from(document.querySelectorAll('.fuju-a11y [aria-live]')).map(r => r.textContent)"
            page.keyboard.press("Enter")
            wait(lambda: "Saved" in page.evaluate(regions), "the announcement")

            # Clipboard images: a PNG copied in the page round-trips through the browser's asynchronous Clipboard API.
            mirror_text = lambda test_id: page.evaluate("() => { const e = document.querySelector('.fuju-a11y [data-testid=" + test_id + "]'); return e ? e.textContent : null; }")
            tab_to("clipboard-copy")
            page.keyboard.press("Enter")
            wait(lambda: mirror_text("clipboard") == "copied", "the image copied to the clipboard")
            tab_to("clipboard-paste")
            page.keyboard.press("Enter")
            wait(lambda: mirror_text("clipboard") == "pasted 1x1", "the copied image pasted back")

            # A list box that takes several options says so.
            baskets = [n for n in ax_nodes() if text(n, "role") == "listbox" and text(n, "name") == "Baskets"]
            assert len(baskets) == 1 and prop(baskets[0], "multiselectable") in ("true", True), f"baskets: {baskets}"

            # A calendar is a grid of rows, a header row of column headers named by the days first, each row and cell at
            # its place as ARIA counts (from 1).
            calendar = "document.querySelector('.fuju-a11y [data-testid=calendar]')"
            grid = page.evaluate("() => { const g = " + calendar + ".querySelector('[role=grid]'); return [g.getAttribute('aria-rowcount'), g.getAttribute('aria-colcount')]; }")
            assert grid == ["7", "7"], f"grid: {grid}"
            rows = page.evaluate("() => Array.from(" + calendar + ".querySelectorAll('[role=row]')).map(r => r.getAttribute('aria-rowindex'))")
            assert rows == [str(i) for i in range(1, 8)], f"rows: {rows}"
            headers = [text(n, "name") for n in ax_nodes() if text(n, "role") == "columnheader"]
            assert headers == ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"], f"column headers: {headers}"
            fifteenth = page.evaluate("() => { const c = Array.from(" + calendar + ".querySelectorAll('[role=gridcell]')).find(e => (e.getAttribute('aria-label') || e.textContent) === 'March 15, 2025'); return c ? [c.getAttribute('aria-rowindex'), c.getAttribute('aria-colindex'), c.parentElement.getAttribute('role')] : null; }")
            assert fifteenth == ["4", "7", "row"], f"15 March: {fifteenth}"

            # A select-only combo box writes its value once, as its own content. Its popup, once open, is named by
            # aria-controls, is in the page, and follows the combo box whole instead of staying inside it.
            date = "document.querySelector('.fuju-a11y [data-testid=date]')"
            assert page.evaluate("() => " + date + ".children.length") == 0, "the date picker's value is written twice"
            tab_to("date")
            page.keyboard.press("Enter")
            controls = "() => { const d = " + date + "; const id = d.getAttribute('aria-controls'); const p = id && document.getElementById(id); return d.getAttribute('aria-expanded') === 'true' && p && p.closest('.fuju-a11y') && !d.contains(p) ? id : null; }"
            wait(lambda: page.evaluate(controls), "the open date picker to name its popup, outside it, with aria-controls")
            page.keyboard.press("Escape")
            wait(lambda: page.evaluate("() => !document.querySelector('.fuju-a11y [data-testid=date]').hasAttribute('aria-controls')"), "aria-controls to go with the popup")

            # File objects go through the same browser reader as picked files, after the drag has ended.
            drag = """(allowed) => {
                const canvas = document.querySelector('canvas');
                const box = document.querySelector('.fuju-a11y [data-testid=echo]').getBoundingClientRect();
                const transfer = new DataTransfer();
                // A synthetic DataTransfer has no browser drag session in which to set these properties.
                Object.defineProperties(transfer, {
                    effectAllowed: {value: allowed},
                    dropEffect: {value: 'none', writable: true}
                });
                transfer.items.add(new File(['hello'], '名.txt'));
                const effects = [];
                for (const type of ['dragenter', 'dragover', 'drop']) {
                    const event = new DragEvent(type, {bubbles: true, cancelable: true, dataTransfer: transfer,
                        clientX: box.left + box.width / 2, clientY: box.top + box.height / 2});
                    if (canvas.dispatchEvent(event)) throw new Error(type + ' was not handled');
                    effects.push(transfer.dropEffect);
                }
                return effects;
            }"""
            refused = page.evaluate(drag, "move")
            assert refused == ["none"] * 3, f"move-only file drop: {refused}"
            copied = page.evaluate(drag, "copy")
            assert copied == ["copy"] * 3, f"file drop: {copied}, errors: {errors}"
            wait(lambda: echo() == "Echo 名.txt hello", "the dropped file's name and contents")

            # Unloading the page ends the application: what App.Ending's handlers write is there after a reload.
            assert mirror_text("ended") == "Ended no", f"ended before unloading: {mirror_text('ended')}"
            page.reload(wait_until="domcontentloaded", timeout=60000)
            wait(lambda: mirror_text("ended") == "Ended yes", "the setting written as the page was unloaded")

            unlabelled = [n for n in ax_nodes() if text(n, "role") in ("textbox", "searchbox", "combobox", "spinbutton") and not text(n, "name")]
            assert not unlabelled, f"unlabelled text fields: {unlabelled}"
            assert not errors, f"page errors: {errors}"
            print("focus, typing, composition, toggle, check box, list boxes, calendar grid, aria-controls, clipboard image, announcement and unload checked")
            browser.close()
    finally:
        httpd.shutdown()
PY
    run $py_runner "$work/check_a11y.py" "$probe_site" "$chrome_bin"
    ok "$(tail -1 "$log")"
    fi
fi

echo "E2E PASS"
