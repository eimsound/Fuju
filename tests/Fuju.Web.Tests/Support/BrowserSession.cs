using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Fuju.Web.Tests.Support;

/// <summary>Modifier keys for synthesised input.</summary>
[Flags]
internal enum InputModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Meta = 4,
    Shift = 8,
}

/// <summary>
/// One installed browser, started with a temporary profile and driven through its own automation protocol. The
/// user's profiles, windows and sessions are never touched: each session owns its process and deletes its profile.
/// </summary>
/// <remarks>
/// Expressions are evaluated as <c>JSON.stringify(await (expression))</c>, so every result arrives as JSON text,
/// whatever the protocol's own value serialisation is. Coordinates are CSS pixels of the page's viewport.
/// </remarks>
internal abstract class BrowserSession : IAsyncDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _pending = new();
    private Process? _process;
    private string? _profile;
    private Task? _receive;
    private int _nextId;

    /// <summary>The name used in test rows: chrome, zen, zen-window.</summary>
    public abstract string Name { get; }

    /// <summary>The executable path of the launched browser binary.</summary>
    public string ExecutablePath { get; protected set; } = "";

    /// <summary>The product version reported by the browser automation endpoint, if available.</summary>
    public string Version { get; protected set; } = "";

    /// <summary>Console messages and uncaught errors reported by the page, for diagnostics.</summary>
    public ConcurrentQueue<string> Console { get; } = new();

    /// <summary>Whether the browser supports synthesised input-method compositions (only CDP does).</summary>
    public virtual bool CanCompose => false;

    /// <summary>Starts a browser of the named kind.</summary>
    public static async Task<BrowserSession> StartAsync(string name)
    {
        BrowserSession session = name switch
        {
            "chrome" => new ChromeSession(),
            "zen" => new FirefoxSession("zen", headless: true),
            "zen-window" => new FirefoxSession("zen-window", headless: false),
            _ => throw new ArgumentException("Unknown browser " + name, nameof(name)),
        };
        try
        {
            await session.LaunchAsync().ConfigureAwait(false);
        }
        catch
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw;
        }
        return session;
    }

    protected abstract Task LaunchAsync();

    /// <summary>Loads a URL and waits until the document has loaded.</summary>
    public abstract Task NavigateAsync(string url);

    /// <summary>Evaluates an expression (awaiting a promise) and returns its value as JSON text.</summary>
    public abstract Task<string> EvaluateAsync(string expression);

    /// <summary>A mouse event at a point: "move", "down" or "up".</summary>
    public abstract Task MouseAsync(string type, double x, double y, int button = 0, int clickCount = 1, InputModifiers modifiers = InputModifiers.None);

    /// <summary>Two presses at a point in quick succession, as one gesture.</summary>
    public virtual async Task DoubleClickAsync(double x, double y)
    {
        await MouseAsync("down", x, y, 0, 1).ConfigureAwait(false);
        await MouseAsync("up", x, y, 0, 1).ConfigureAwait(false);
        await MouseAsync("down", x, y, 0, 2).ConfigureAwait(false);
        await MouseAsync("up", x, y, 0, 2).ConfigureAwait(false);
    }

    /// <summary>A wheel event at a point, in pixels.</summary>
    public abstract Task WheelAsync(double x, double y, double deltaX, double deltaY);

    /// <summary>A touch that goes down and up at a point.</summary>
    public abstract Task TapAsync(double x, double y);

    /// <summary>A key press or release. <paramref name="key"/> is the W3C key value, <paramref name="code"/> the code value.</summary>
    public abstract Task KeyAsync(bool down, string key, string code, InputModifiers modifiers = InputModifiers.None);

    /// <summary>Text committed as an input method would commit it.</summary>
    public abstract Task InsertTextAsync(string text);

    /// <summary>Sets an input-method composition (CDP only).</summary>
    public virtual Task ComposeAsync(string text, int selectionStart, int selectionEnd) => throw new NotSupportedException();

    /// <summary>Sets the viewport's size and device pixel ratio.</summary>
    public abstract Task SetViewportAsync(int width, int height, double devicePixelRatio);

    /// <summary>A PNG screenshot of the viewport as the browser composites it, in device pixels.</summary>
    public abstract Task<byte[]> ScreenshotAsync();

    /// <summary>Emulates CSS media features (name, value pairs; empty to reset), where the protocol allows it.</summary>
    public virtual Task EmulateMediaAsync(params (string Name, string Value)[] features) =>
        throw new NotSupportedException(Name + " cannot emulate media features.");

    /// <summary>Lets the page use the asynchronous clipboard without a prompt, where the protocol allows it.</summary>
    public virtual Task GrantClipboardAsync(string origin) => Task.CompletedTask;

    /// <summary>A key press and release.</summary>
    public async Task PressAsync(string key, string code, InputModifiers modifiers = InputModifiers.None)
    {
        await KeyAsync(true, key, code, modifiers).ConfigureAwait(false);
        await KeyAsync(false, key, code, modifiers).ConfigureAwait(false);
    }

    /// <summary>A click: down and up at a point.</summary>
    public async Task ClickAsync(double x, double y, int clickCount = 1, InputModifiers modifiers = InputModifiers.None)
    {
        await MouseAsync("move", x, y, 0, 0, modifiers).ConfigureAwait(false);
        await MouseAsync("down", x, y, 0, clickCount, modifiers).ConfigureAwait(false);
        await MouseAsync("up", x, y, 0, clickCount, modifiers).ConfigureAwait(false);
    }

    /// <summary>Evaluates an expression and parses its JSON value.</summary>
    public async Task<JsonElement> EvaluateJsonAsync(string expression)
    {
        string json = await EvaluateAsync(expression).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>Waits until an expression is true.</summary>
    public async Task WaitAsync(string condition, TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            string value = await EvaluateAsync("!!(" + condition + ")").ConfigureAwait(false);
            if (value == "true")
                return;
            if (stopwatch.Elapsed > timeout)
                throw new TimeoutException("Timed out waiting for " + condition + " in " + Name + ". Console: " + string.Join(" | ", Console));
            await Task.Delay(50).ConfigureAwait(false);
        }
    }

    // ---- Process and socket plumbing shared by the protocols ----

    protected string CreateProfile()
    {
        _profile = Path.Combine(Path.GetTempPath(), "fuju-web-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_profile);
        return _profile;
    }

    protected void Start(string executable, IEnumerable<string> arguments, Action<ProcessStartInfo>? configure = null)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments)
            info.ArgumentList.Add(argument);
        configure?.Invoke(info);
        _process = Process.Start(info) ?? throw new InvalidOperationException("Could not start " + executable);
        _process.OutputDataReceived += (_, e) => { };
        _process.ErrorDataReceived += (_, e) => { };
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    protected async Task ConnectAsync(string url)
    {
        _socket.Options.KeepAliveInterval = TimeSpan.Zero;
        await _socket.ConnectAsync(new Uri(url), CancellationToken.None).ConfigureAwait(false);
        _receive = Task.Run(ReceiveLoop);
    }

    /// <summary>Sends a command: <paramref name="write"/> writes the members of "params".</summary>
    protected async Task<JsonElement> SendAsync(string method, Action<Utf8JsonWriter>? write, string? sessionId = null)
    {
        int id = Interlocked.Increment(ref _nextId);
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = completion;
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", id);
            writer.WriteString("method", method);
            if (sessionId is not null)
                writer.WriteString("sessionId", sessionId);
            writer.WriteStartObject("params");
            write?.Invoke(writer);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        await _socket.SendAsync(buffer.WrittenMemory, WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(false);
        Task finished = await Task.WhenAny(completion.Task, Task.Delay(TimeSpan.FromSeconds(60))).ConfigureAwait(false);
        if (finished != completion.Task)
            throw new TimeoutException(Name + ": no answer to " + method);
        return await completion.Task.ConfigureAwait(false);
    }

    /// <summary>An event that is not an answer.</summary>
    protected virtual void OnEvent(JsonElement message)
    {
    }

    private async Task ReceiveLoop()
    {
        byte[] chunk = new byte[1 << 16];
        var message = new MemoryStream();
        try
        {
            while (_socket.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result = await _socket.ReceiveAsync(chunk, CancellationToken.None).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                    break;
                message.Write(chunk, 0, result.Count);
                if (!result.EndOfMessage)
                    continue;
                using (JsonDocument document = JsonDocument.Parse(message.ToArray()))
                {
                    JsonElement root = document.RootElement;
                    if (root.TryGetProperty("id", out JsonElement idElement) && idElement.ValueKind == JsonValueKind.Number &&
                        _pending.TryRemove(idElement.GetInt32(), out TaskCompletionSource<JsonElement>? pending))
                    {
                        if (root.TryGetProperty("error", out JsonElement error))
                            pending.TrySetException(new InvalidOperationException(Name + ": " + error.ToString()));
                        else
                            pending.TrySetResult(root.Clone());
                    }
                    else
                    {
                        OnEvent(root);
                    }
                }
                message.SetLength(0);
            }
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or OperationCanceledException)
        {
            // The browser closed.
        }
        foreach (TaskCompletionSource<JsonElement> pending in _pending.Values)
            pending.TrySetException(new InvalidOperationException(Name + " closed the connection."));
    }

    public virtual async ValueTask DisposeAsync()
    {
        try
        {
            if (_socket.State == WebSocketState.Open)
                await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Closing anyway.
        }
        _socket.Dispose();
        if (_process is not null)
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                    await _process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                // Already gone.
            }
            _process.Dispose();
        }
        if (_profile is not null)
        {
            KillByProfile(_profile);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Directory.Delete(_profile, recursive: true);
                    break;
                }
                catch (IOException)
                {
                    await Task.Delay(300).ConfigureAwait(false);
                }
                catch (UnauthorizedAccessException)
                {
                    await Task.Delay(300).ConfigureAwait(false);
                }
            }
        }
        if (_receive is not null)
            await Task.WhenAny(_receive, Task.Delay(2000)).ConfigureAwait(false);
    }

    /// <summary>Ends every process whose command line names the temporary profile: only ours can.</summary>
    private static void KillByProfile(string profile)
    {
        try
        {
            using Process? pkill = Process.Start(new ProcessStartInfo("pkill", ["-9", "-f", profile]) { UseShellExecute = false });
            pkill?.WaitForExit(5000);
        }
        catch (Exception)
        {
            // pkill is missing; the main process was killed above.
        }
    }

    protected static async Task<string> WaitForFileAsync(string path, TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout)
        {
            if (File.Exists(path))
            {
                string text = await File.ReadAllTextAsync(path).ConfigureAwait(false);
                if (text.Contains('\n'))
                    return text;
            }
            await Task.Delay(100).ConfigureAwait(false);
        }
        throw new TimeoutException("The browser did not write " + path);
    }

    protected static string Wrap(string expression) =>
        "(async () => { const value = await (" + expression + "); return JSON.stringify(value === undefined ? null : value); })()";

    protected static string ResolveBrowserExecutable(string kind, string? envVar, string? fallbackEnvVar, bool checkPlaywrightChromium, params string[] candidates)
    {
        foreach (string? name in new[] { envVar, fallbackEnvVar })
        {
            if (string.IsNullOrEmpty(name))
                continue;
            string? value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
            {
                if (File.Exists(value))
                    return value;
                throw new FileNotFoundException(name + " points to missing " + kind + " executable: " + value, value);
            }
        }

        var checkedPaths = new List<string>();
        if (checkPlaywrightChromium && OperatingSystem.IsLinux())
        {
            string? home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string?[] roots =
            [
                Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH"),
                "/ms-playwright",
                string.IsNullOrEmpty(home) ? null : Path.Combine(home, ".cache", "ms-playwright"),
            ];
            foreach (string? root in roots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                    continue;
                string[] dirs = Directory.GetDirectories(root, "chromium-*");
                Array.Sort(dirs, StringComparer.Ordinal);
                for (int i = dirs.Length - 1; i >= 0; i--)
                {
                    string candidate = Path.Combine(dirs[i], "chrome-linux64", "chrome");
                    checkedPaths.Add(candidate);
                    if (File.Exists(candidate))
                        return candidate;
                }
            }
        }

        foreach (string candidate in candidates)
        {
            checkedPaths.Add(candidate);
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException("Could not find " + kind + " executable. Checked: " + string.Join(", ", checkedPaths) +
            (envVar is null ? "" : " (or set " + envVar + ")"));
    }
}

/// <summary>Chrome or Chromium over the DevTools Protocol, headless, with <c>--user-data-dir</c> a temporary directory.</summary>
internal sealed class ChromeSession : BrowserSession
{
    private TaskCompletionSource? _loaded;

    public override string Name => "chrome";

    public override bool CanCompose => true;

    private static string FindExecutable() => OperatingSystem.IsMacOS()
        ? ResolveBrowserExecutable("Chrome", "FUJU_WEB_CHROME", null, checkPlaywrightChromium: false,
            "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome")
        : ResolveBrowserExecutable("Chrome/Chromium", "FUJU_WEB_CHROME", null, checkPlaywrightChromium: true,
            "/usr/bin/google-chrome", "/usr/bin/google-chrome-stable", "/usr/bin/chromium", "/usr/bin/chromium-browser", "/usr/bin/chrome");

    protected override async Task LaunchAsync()
    {
        ExecutablePath = FindExecutable();
        string profile = CreateProfile();
        var arguments = new List<string>
        {
            "--headless=new", "--user-data-dir=" + profile, "--remote-debugging-port=0", "--no-first-run",
            "--no-default-browser-check", "--disable-background-networking", "--disable-component-update", "--disable-sync",
            "--window-size=1000,800",
        };
        if (OperatingSystem.IsLinux())
        {
            arguments.Add("--no-sandbox");
            arguments.Add("--disable-dev-shm-usage");
        }
        string? extraArgs = Environment.GetEnvironmentVariable("FUJU_WEB_CHROME_ARGS");
        if (!string.IsNullOrWhiteSpace(extraArgs))
        {
            arguments.AddRange(extraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
        else if (OperatingSystem.IsLinux())
        {
            // Headless Linux without a display needs explicit flags for Vulkan WebGPU (SwiftShader) and WebGL 2.
            arguments.AddRange([
                "--enable-unsafe-webgpu",
                "--enable-features=Vulkan",
                "--use-gl=angle",
                "--use-angle=swiftshader",
                "--use-vulkan=swiftshader",
                "--enable-unsafe-swiftshader",
                "--ignore-gpu-blocklist",
            ]);
        }
        arguments.Add("about:blank");

        Start(ExecutablePath, arguments);
        string active = await WaitForFileAsync(Path.Combine(profile, "DevToolsActivePort"), TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        string port = active.Split('\n')[0].Trim();

        using var http = new HttpClient();
        try
        {
            string versionJson = await http.GetStringAsync("http://127.0.0.1:" + port + "/json/version").ConfigureAwait(false);
            using JsonDocument versionDoc = JsonDocument.Parse(versionJson);
            if (versionDoc.RootElement.TryGetProperty("Browser", out JsonElement browserProp))
                Version = browserProp.GetString() ?? "";
        }
        catch (Exception)
        {
            // Version reporting is diagnostic only.
        }
        string list = await http.GetStringAsync("http://127.0.0.1:" + port + "/json/list").ConfigureAwait(false);
        using JsonDocument targets = JsonDocument.Parse(list);
        string? url = null;
        foreach (JsonElement target in targets.RootElement.EnumerateArray())
        {
            if (target.GetProperty("type").GetString() == "page")
            {
                url = target.GetProperty("webSocketDebuggerUrl").GetString();
                break;
            }
        }
        await ConnectAsync(url ?? throw new InvalidOperationException("Chrome has no page.")).ConfigureAwait(false);
        await SendAsync("Page.enable", null).ConfigureAwait(false);
        await SendAsync("Runtime.enable", null).ConfigureAwait(false);
        // A headless page never has the system focus; this makes it behave as the focused page of a window.
        await SendAsync("Emulation.setFocusEmulationEnabled", w => w.WriteBoolean("enabled", true)).ConfigureAwait(false);
    }

    protected override void OnEvent(JsonElement message)
    {
        string? method = message.TryGetProperty("method", out JsonElement m) ? m.GetString() : null;
        if (method == "Page.loadEventFired")
            _loaded?.TrySetResult();
        else if (method == "Runtime.consoleAPICalled")
            Console.Enqueue(message.GetProperty("params").ToString());
        else if (method == "Runtime.exceptionThrown")
            Console.Enqueue("exception: " + message.GetProperty("params").ToString());
    }

    public override async Task NavigateAsync(string url)
    {
        _loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await SendAsync("Page.navigate", w => w.WriteString("url", url)).ConfigureAwait(false);
        await Task.WhenAny(_loaded.Task, Task.Delay(30000)).ConfigureAwait(false);
    }

    public override async Task<string> EvaluateAsync(string expression)
    {
        JsonElement reply = await SendAsync("Runtime.evaluate", w =>
        {
            w.WriteString("expression", Wrap(expression));
            w.WriteBoolean("awaitPromise", true);
            w.WriteBoolean("returnByValue", true);
            w.WriteBoolean("userGesture", true);
        }).ConfigureAwait(false);
        JsonElement result = reply.GetProperty("result");
        if (result.TryGetProperty("exceptionDetails", out JsonElement exception))
            throw new InvalidOperationException("chrome: " + expression + " threw " + exception.ToString());
        return result.GetProperty("result").GetProperty("value").GetString() ?? "null";
    }

    private static int Modifiers(InputModifiers modifiers) => (int)modifiers;

    public override Task MouseAsync(string type, double x, double y, int button = 0, int clickCount = 1, InputModifiers modifiers = InputModifiers.None) =>
        SendAsync("Input.dispatchMouseEvent", w =>
        {
            w.WriteString("type", type == "move" ? "mouseMoved" : type == "down" ? "mousePressed" : "mouseReleased");
            w.WriteNumber("x", x);
            w.WriteNumber("y", y);
            w.WriteString("button", type == "move" ? "none" : button == 0 ? "left" : button == 2 ? "right" : "middle");
            if (type != "move")
                w.WriteNumber("clickCount", clickCount);
            w.WriteNumber("modifiers", Modifiers(modifiers));
        });

    public override Task WheelAsync(double x, double y, double deltaX, double deltaY) =>
        SendAsync("Input.dispatchMouseEvent", w =>
        {
            w.WriteString("type", "mouseWheel");
            w.WriteNumber("x", x);
            w.WriteNumber("y", y);
            w.WriteNumber("deltaX", deltaX);
            w.WriteNumber("deltaY", deltaY);
        });

    public override async Task TapAsync(double x, double y)
    {
        await Touch("touchStart", x, y).ConfigureAwait(false);
        await Touch("touchEnd", x, y).ConfigureAwait(false);
    }

    private Task Touch(string type, double x, double y) =>
        SendAsync("Input.dispatchTouchEvent", w =>
        {
            w.WriteString("type", type);
            w.WriteStartArray("touchPoints");
            if (type != "touchEnd")
            {
                w.WriteStartObject();
                w.WriteNumber("x", x);
                w.WriteNumber("y", y);
                w.WriteNumber("id", 7);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        });

    public override Task KeyAsync(bool down, string key, string code, InputModifiers modifiers = InputModifiers.None) =>
        SendAsync("Input.dispatchKeyEvent", w =>
        {
            bool printable = key.Length == 1 || char.IsSurrogate(key[0]);
            w.WriteString("type", down ? (printable && (modifiers & (InputModifiers.Control | InputModifiers.Meta)) == 0 ? "keyDown" : "rawKeyDown") : "keyUp");
            w.WriteString("key", key);
            w.WriteString("code", code);
            w.WriteNumber("modifiers", Modifiers(modifiers));
            w.WriteNumber("windowsVirtualKeyCode", VirtualKey(key, code));
            if (down && printable && (modifiers & (InputModifiers.Control | InputModifiers.Meta)) == 0)
                w.WriteString("text", key);
            InputModifiers clipboardModifier = OperatingSystem.IsMacOS() ? InputModifiers.Meta : InputModifiers.Control;
            if (down && (modifiers & clipboardModifier) != 0 && code is "KeyC" or "KeyV" or "KeyX")
            {
                // Chrome runs a shortcut's editing command only when told to: what the system's key bindings would do.
                w.WriteStartArray("commands");
                w.WriteStringValue(code == "KeyC" ? "copy" : code == "KeyV" ? "paste" : "cut");
                w.WriteEndArray();
            }
        });

    private static int VirtualKey(string key, string code)
    {
        if (code.StartsWith("Key", StringComparison.Ordinal) && code.Length == 4)
            return code[3];
        if (code.StartsWith("Digit", StringComparison.Ordinal) && code.Length == 6)
            return code[5];
        return code switch
        {
            "Enter" => 13,
            "Tab" => 9,
            "Backspace" => 8,
            "Escape" => 27,
            "Space" => 32,
            "ArrowLeft" => 37,
            "ArrowUp" => 38,
            "ArrowRight" => 39,
            "ArrowDown" => 40,
            "ShiftLeft" or "ShiftRight" => 16,
            "ControlLeft" or "ControlRight" => 17,
            "AltLeft" or "AltRight" => 18,
            "MetaLeft" or "MetaRight" => 91,
            "F1" => 112,
            _ => 0,
        };
    }

    public override Task InsertTextAsync(string text) => SendAsync("Input.insertText", w => w.WriteString("text", text));

    public override Task ComposeAsync(string text, int selectionStart, int selectionEnd) =>
        SendAsync("Input.imeSetComposition", w =>
        {
            w.WriteString("text", text);
            w.WriteNumber("selectionStart", selectionStart);
            w.WriteNumber("selectionEnd", selectionEnd);
        });

    public override async Task<byte[]> ScreenshotAsync()
    {
        JsonElement reply = await SendAsync("Page.captureScreenshot", w => w.WriteString("format", "png")).ConfigureAwait(false);
        return Convert.FromBase64String(reply.GetProperty("result").GetProperty("data").GetString()!);
    }

    public override Task SetViewportAsync(int width, int height, double devicePixelRatio) =>
        SendAsync("Emulation.setDeviceMetricsOverride", w =>
        {
            w.WriteNumber("width", width);
            w.WriteNumber("height", height);
            w.WriteNumber("deviceScaleFactor", devicePixelRatio);
            w.WriteBoolean("mobile", false);
        });

    public override Task EmulateMediaAsync(params (string Name, string Value)[] features) =>
        SendAsync("Emulation.setEmulatedMedia", w =>
        {
            w.WriteStartArray("features");
            foreach ((string name, string value) in features)
            {
                w.WriteStartObject();
                w.WriteString("name", name);
                w.WriteString("value", value);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        });

    public override Task GrantClipboardAsync(string origin) =>
        SendAsync("Browser.grantPermissions", w =>
        {
            w.WriteString("origin", origin);
            w.WriteStartArray("permissions");
            w.WriteStringValue("clipboardReadWrite");
            w.WriteStringValue("clipboardSanitizedWrite");
            w.WriteEndArray();
        });
}

/// <summary>Zen (Firefox's engine) over WebDriver BiDi, with <c>-no-remote -profile</c> a temporary directory.</summary>
internal sealed class FirefoxSession(string name, bool headless) : BrowserSession
{
    private string _context = "";

    public override string Name => name;

    private static string FindExecutable() => OperatingSystem.IsMacOS()
        ? ResolveBrowserExecutable("Zen", "FUJU_WEB_ZEN", null, checkPlaywrightChromium: false,
            "/Applications/Zen.app/Contents/MacOS/zen")
        : ResolveBrowserExecutable("Zen/Firefox", "FUJU_WEB_ZEN", "FUJU_WEB_FIREFOX", checkPlaywrightChromium: false,
            "/usr/bin/zen", "/usr/bin/firefox", "/usr/bin/firefox-esr");

    protected override async Task LaunchAsync()
    {
        ExecutablePath = FindExecutable();
        string profile = CreateProfile();
        await File.WriteAllTextAsync(Path.Combine(profile, "user.js"), string.Join('\n',
            "user_pref(\"browser.shell.checkDefaultBrowser\", false);",
            "user_pref(\"browser.aboutwelcome.enabled\", false);",
            "user_pref(\"browser.startup.homepage_override.mstone\", \"ignore\");",
            "user_pref(\"datareporting.policy.dataSubmissionEnabled\", false);",
            "user_pref(\"toolkit.telemetry.reportingpolicy.firstRun\", false);",
            "user_pref(\"app.update.enabled\", false);",
            "user_pref(\"zen.welcome-screen.seen\", true);",
            "")).ConfigureAwait(false);
        int port = FreePort();
        var arguments = new List<string>();
        if (headless)
            arguments.Add("--headless");
        arguments.AddRange(["-no-remote", "-profile", profile, "--remote-debugging-port", port.ToString(), "about:blank"]);
        Start(ExecutablePath, arguments, info =>
        {
            if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOZ_DISABLE_CONTENT_SANDBOX")))
                info.Environment["MOZ_DISABLE_CONTENT_SANDBOX"] = "1";
        });

        // A ClientWebSocket cannot be reused after a failed connection, so wait until the port accepts one first.
        bool listening = false;
        for (int attempt = 0; attempt < 150 && !listening; attempt++)
        {
            using var probe = new System.Net.Sockets.TcpClient();
            try
            {
                await probe.ConnectAsync(System.Net.IPAddress.Loopback, port).ConfigureAwait(false);
                listening = true;
            }
            catch (System.Net.Sockets.SocketException)
            {
                await Task.Delay(200).ConfigureAwait(false);
            }
        }
        if (!listening)
            throw new InvalidOperationException(name + " did not open WebDriver BiDi on port " + port.ToString() + ".");
        await Task.Delay(300).ConfigureAwait(false);
        await ConnectAsync("ws://127.0.0.1:" + port.ToString() + "/session").ConfigureAwait(false);

        JsonElement session = await SendAsync("session.new", w =>
        {
            w.WriteStartObject("capabilities");
            w.WriteEndObject();
        }).ConfigureAwait(false);
        if (session.TryGetProperty("result", out JsonElement sessionResult) &&
            sessionResult.TryGetProperty("capabilities", out JsonElement caps))
        {
            string browserName = caps.TryGetProperty("browserName", out JsonElement bn) ? bn.GetString() ?? "" : "";
            string browserVersion = caps.TryGetProperty("browserVersion", out JsonElement bv) ? bv.GetString() ?? "" : "";
            Version = (browserName + " " + browserVersion).Trim();
        }
        JsonElement tree = await SendAsync("browsingContext.getTree", null).ConfigureAwait(false);
        _context = tree.GetProperty("result").GetProperty("contexts")[0].GetProperty("context").GetString()!;
        if (headless)
            await SetViewportAsync(1000, 800, 1).ConfigureAwait(false);
        await SendAsync("session.subscribe", w =>
        {
            w.WriteStartArray("events");
            w.WriteStringValue("log.entryAdded");
            w.WriteEndArray();
        }).ConfigureAwait(false);
    }

    private static int FreePort()
    {
        var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        int port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    protected override void OnEvent(JsonElement message)
    {
        if (message.TryGetProperty("method", out JsonElement method) && method.GetString() == "log.entryAdded")
            Console.Enqueue(message.GetProperty("params").ToString());
    }

    public override Task NavigateAsync(string url) =>
        SendAsync("browsingContext.navigate", w =>
        {
            w.WriteString("context", _context);
            w.WriteString("url", url);
            w.WriteString("wait", "complete");
        });

    public override async Task<string> EvaluateAsync(string expression)
    {
        JsonElement reply = await SendAsync("script.evaluate", w =>
        {
            w.WriteString("expression", Wrap(expression));
            w.WriteStartObject("target");
            w.WriteString("context", _context);
            w.WriteEndObject();
            w.WriteBoolean("awaitPromise", true);
            w.WriteBoolean("userActivation", true);
        }).ConfigureAwait(false);
        JsonElement result = reply.GetProperty("result");
        if (result.GetProperty("type").GetString() == "exception")
            throw new InvalidOperationException(name + ": " + expression + " threw " + result.GetProperty("exceptionDetails").ToString());
        JsonElement value = result.GetProperty("result");
        return value.GetProperty("type").GetString() == "string" ? value.GetProperty("value").GetString()! : "null";
    }

    private Task Actions(Action<Utf8JsonWriter> source) =>
        SendAsync("input.performActions", w =>
        {
            w.WriteString("context", _context);
            w.WriteStartArray("actions");
            source(w);
            w.WriteEndArray();
        });

    private static void ModifierActions(Utf8JsonWriter w, InputModifiers modifiers, bool down)
    {
        if ((modifiers & InputModifiers.Shift) != 0) KeyAction(w, down, "\uE008");
        if ((modifiers & InputModifiers.Control) != 0) KeyAction(w, down, "\uE009");
        if ((modifiers & InputModifiers.Alt) != 0) KeyAction(w, down, "\uE00A");
        if ((modifiers & InputModifiers.Meta) != 0) KeyAction(w, down, "\uE03D");
    }

    private static void Pause(Utf8JsonWriter w)
    {
        w.WriteStartObject();
        w.WriteString("type", "pause");
        w.WriteEndObject();
    }

    private static void KeyAction(Utf8JsonWriter w, bool down, string value)
    {
        w.WriteStartObject();
        w.WriteString("type", down ? "keyDown" : "keyUp");
        w.WriteString("value", value);
        w.WriteEndObject();
    }

    public override Task MouseAsync(string type, double x, double y, int button = 0, int clickCount = 1, InputModifiers modifiers = InputModifiers.None) =>
        Actions(w =>
        {
            // Sources advance together, one action per tick: the modifiers go down first, the pointer acts, and
            // the modifiers come up again (the session's input state would otherwise keep them held).
            int held = int.PopCount((int)modifiers);
            int pointerActions = type == "move" ? 1 : 2;
            if (modifiers != InputModifiers.None)
            {
                w.WriteStartObject();
                w.WriteString("type", "key");
                w.WriteString("id", "modifiers");
                w.WriteStartArray("actions");
                ModifierActions(w, modifiers, true);
                for (int i = 0; i < pointerActions; i++)
                    Pause(w);
                ModifierActions(w, modifiers, false);
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteStartObject();
            w.WriteString("type", "pointer");
            w.WriteString("id", "mouse");
            w.WriteStartObject("parameters");
            w.WriteString("pointerType", "mouse");
            w.WriteEndObject();
            w.WriteStartArray("actions");
            for (int i = 0; i < held; i++)
                Pause(w);
            w.WriteStartObject();
            w.WriteString("type", "pointerMove");
            w.WriteNumber("x", (int)Math.Round(x));
            w.WriteNumber("y", (int)Math.Round(y));
            w.WriteEndObject();
            if (type != "move")
            {
                w.WriteStartObject();
                w.WriteString("type", type == "down" ? "pointerDown" : "pointerUp");
                w.WriteNumber("button", button);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        });

    // WebDriver actions have no click count: the browser counts presses in one sequence as a user's.
    public override Task DoubleClickAsync(double x, double y) =>
        Actions(w =>
        {
            w.WriteStartObject();
            w.WriteString("type", "pointer");
            w.WriteString("id", "mouse");
            w.WriteStartObject("parameters");
            w.WriteString("pointerType", "mouse");
            w.WriteEndObject();
            w.WriteStartArray("actions");
            w.WriteStartObject();
            w.WriteString("type", "pointerMove");
            w.WriteNumber("x", (int)Math.Round(x));
            w.WriteNumber("y", (int)Math.Round(y));
            w.WriteEndObject();
            for (int i = 0; i < 2; i++)
            {
                w.WriteStartObject();
                w.WriteString("type", "pointerDown");
                w.WriteNumber("button", 0);
                w.WriteEndObject();
                w.WriteStartObject();
                w.WriteString("type", "pointerUp");
                w.WriteNumber("button", 0);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        });

    public override Task WheelAsync(double x, double y, double deltaX, double deltaY) =>
        Actions(w =>
        {
            w.WriteStartObject();
            w.WriteString("type", "wheel");
            w.WriteString("id", "wheel");
            w.WriteStartArray("actions");
            w.WriteStartObject();
            w.WriteString("type", "scroll");
            w.WriteNumber("x", (int)Math.Round(x));
            w.WriteNumber("y", (int)Math.Round(y));
            w.WriteNumber("deltaX", (int)Math.Round(deltaX));
            w.WriteNumber("deltaY", (int)Math.Round(deltaY));
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteEndObject();
        });

    public override Task TapAsync(double x, double y) =>
        Actions(w =>
        {
            w.WriteStartObject();
            w.WriteString("type", "pointer");
            w.WriteString("id", "finger");
            w.WriteStartObject("parameters");
            w.WriteString("pointerType", "touch");
            w.WriteEndObject();
            w.WriteStartArray("actions");
            w.WriteStartObject();
            w.WriteString("type", "pointerMove");
            w.WriteNumber("x", (int)Math.Round(x));
            w.WriteNumber("y", (int)Math.Round(y));
            w.WriteEndObject();
            w.WriteStartObject();
            w.WriteString("type", "pointerDown");
            w.WriteNumber("button", 0);
            w.WriteEndObject();
            w.WriteStartObject();
            w.WriteString("type", "pointerUp");
            w.WriteNumber("button", 0);
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteEndObject();
        });

    public override Task KeyAsync(bool down, string key, string code, InputModifiers modifiers = InputModifiers.None) =>
        Actions(w =>
        {
            w.WriteStartObject();
            w.WriteString("type", "key");
            w.WriteString("id", "keyboard");
            w.WriteStartArray("actions");
            if (down)
                ModifierActions(w, modifiers, true);
            KeyAction(w, down, WebDriverKey(key));
            if (!down)
                ModifierActions(w, modifiers, false);
            w.WriteEndArray();
            w.WriteEndObject();
        });

    /// <summary>The WebDriver value of a key: the character itself, or its code point in the WebDriver key table.</summary>
    private static string WebDriverKey(string key) => key switch
    {
        "Enter" => "\uE006",
        "Tab" => "\uE004",
        "Backspace" => "\uE003",
        "Escape" => "\uE00C",
        "ArrowLeft" => "\uE012",
        "ArrowUp" => "\uE013",
        "ArrowRight" => "\uE014",
        "ArrowDown" => "\uE015",
        "Shift" => "\uE008",
        "Control" => "\uE009",
        "Alt" => "\uE00A",
        "Meta" => "\uE03D",
        "F1" => "\uE031",
        _ => key,
    };

    public override async Task InsertTextAsync(string text)
    {
        foreach (char c in text)
            await PressAsync(c.ToString(), "").ConfigureAwait(false);
    }

    public override async Task<byte[]> ScreenshotAsync()
    {
        JsonElement reply = await SendAsync("browsingContext.captureScreenshot", w => w.WriteString("context", _context)).ConfigureAwait(false);
        return Convert.FromBase64String(reply.GetProperty("result").GetProperty("data").GetString()!);
    }

    public override Task SetViewportAsync(int width, int height, double devicePixelRatio) =>
        SendAsync("browsingContext.setViewport", w =>
        {
            w.WriteString("context", _context);
            w.WriteStartObject("viewport");
            w.WriteNumber("width", width);
            w.WriteNumber("height", height);
            w.WriteEndObject();
            w.WriteNumber("devicePixelRatio", devicePixelRatio);
        });

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await SendAsync("browser.close", null).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The process is killed below in any case.
        }
        await base.DisposeAsync().ConfigureAwait(false);
    }
}
