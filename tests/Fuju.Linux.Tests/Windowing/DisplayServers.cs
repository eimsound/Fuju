using System.Diagnostics;
using System.Text;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// A display server started for one test: headless sway or weston (Wayland), or Xvfb (X11). Each gets a runtime
/// directory of its own; the platform connects to it by absolute socket path or display name, so nothing depends on
/// the test process's environment. A server that cannot be started fails the test with the reason.
/// </summary>
internal abstract class DisplayServer : IDisposable
{
    private static int s_counter;
    private readonly List<Process> _processes = [];

    protected DisplayServer()
    {
        RuntimeDirectory = Path.Combine(Path.GetTempPath(), "fuju-test-" + Environment.ProcessId + "-" + Interlocked.Increment(ref s_counter));
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("Display servers run on Linux only.");
        if (Directory.Exists(RuntimeDirectory))
            Directory.Delete(RuntimeDirectory, recursive: true);
        Directory.CreateDirectory(RuntimeDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    /// <summary>The server's XDG_RUNTIME_DIR.</summary>
    public string RuntimeDirectory { get; }

    /// <summary>What <see cref="LinuxPlatform"/> connects to.</summary>
    public abstract string ConnectionName { get; }

    /// <summary>The server's own output so far, for failure messages.</summary>
    public string Log => File.Exists(LogPath) ? File.ReadAllText(LogPath) : "";

    protected string LogPath => Path.Combine(RuntimeDirectory, "server.log");

    /// <summary>Starts a process with the server's environment; its output goes to the log.</summary>
    protected Process Start(string file, string arguments, params (string Name, string Value)[] environment)
    {
        ProcessStartInfo info = new(file, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.Environment["XDG_RUNTIME_DIR"] = RuntimeDirectory;
        info.Environment.Remove("WAYLAND_DISPLAY");
        info.Environment.Remove("DISPLAY");
        foreach ((string name, string value) in environment)
            info.Environment[name] = value;
        Process process = Process.Start(info) ?? throw new InvalidOperationException("Could not start " + file + ".");
        StreamWriter log = new(LogPath, append: true) { AutoFlush = true };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _processes.Add(process);
        return process;
    }

    /// <summary>Runs a helper to completion and returns its standard output; throws if it fails.</summary>
    public string Run(string file, string arguments, string? input = null, params (string Name, string Value)[] environment)
    {
        ProcessStartInfo info = new(file, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = input is not null,
            UseShellExecute = false,
        };
        info.Environment["XDG_RUNTIME_DIR"] = RuntimeDirectory;
        foreach ((string name, string value) in ClientEnvironment())
            info.Environment[name] = value;
        foreach ((string name, string value) in environment)
            info.Environment[name] = value;
        using Process process = Process.Start(info) ?? throw new InvalidOperationException("Could not start " + file + ".");
        if (input is not null)
        {
            process.StandardInput.Write(input);
            process.StandardInput.Close();
        }
        Task<string> error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(20_000))
        {
            process.Kill();
            throw new TimeoutException(file + " " + arguments + " did not finish.");
        }
        if (process.ExitCode != 0)
            throw new InvalidOperationException(file + " " + arguments + " failed with " + process.ExitCode + ": " + error.Result + output);
        return output;
    }

    /// <summary>The environment a client of this server needs (WAYLAND_DISPLAY or DISPLAY).</summary>
    public abstract (string Name, string Value)[] ClientEnvironment();

    /// <summary>Waits until <paramref name="ready"/> holds, failing with the log if the server exits or takes too long.</summary>
    protected void WaitUntil(Func<bool> ready, Process process, string what)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (!ready())
        {
            if (process.HasExited)
                throw new InvalidOperationException(what + " exited with " + process.ExitCode + " before it was ready:\n" + Log);
            if (watch.Elapsed > TimeSpan.FromSeconds(15))
                throw new TimeoutException(what + " was not ready after 15 s:\n" + Log);
            Thread.Sleep(5);
        }
    }

    public virtual void Dispose()
    {
        for (int i = _processes.Count - 1; i >= 0; i--)
        {
            Process process = _processes[i];
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
            }
            catch (InvalidOperationException)
            {
            }
            process.Dispose();
        }
        _processes.Clear();
        try
        {
            Directory.Delete(RuntimeDirectory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

/// <summary>Headless sway (wlroots): fractional scales, xdg-decoration, cursor-shape-v1, text-input-v3, virtual input.</summary>
internal sealed class Sway : DisplayServer
{
    private readonly string _socket;
    private string? _ipc;

    /// <param name="scale">The output's scale.</param>
    /// <param name="extraConfig">More lines for sway's configuration.</param>
    public Sway(float scale = 1, string extraConfig = "")
    {
        _socket = Path.Combine(RuntimeDirectory, "wayland-1");
        string config = Path.Combine(RuntimeDirectory, "sway.conf");
        File.WriteAllText(config, new StringBuilder()
            .Append("output HEADLESS-1 resolution ").Append(Width).Append('x').Append(Height).Append(" position 0 0 scale ")
            .Append(scale.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n')
            .Append("for_window [app_id=\".*\"] floating enable, border none, move position 0 0\n")
            .Append("focus_follows_mouse no\n")
            .Append("xwayland disable\n")
            .Append(extraConfig).Append('\n')
            .ToString());
        Process sway = Start("sway", "-c " + config,
            ("WLR_BACKENDS", "headless"), ("WLR_RENDERER", "pixman"), ("WLR_LIBINPUT_NO_DEVICES", "1"));
        WaitUntil(() => File.Exists(_socket) && FindIpc() is not null, sway, "sway");
    }

    /// <summary>The output's size in device pixels.</summary>
    public const int Width = 1024;

    /// <inheritdoc cref="Width"/>
    public const int Height = 768;

    public override string ConnectionName => _socket;

    public override (string Name, string Value)[] ClientEnvironment() => [("WAYLAND_DISPLAY", _socket), ("SWAYSOCK", _ipc ?? "")];

    /// <summary>Runs a sway command (swaymsg) and returns its reply.</summary>
    public string Message(string command) => Run("swaymsg", "-s " + _ipc + " -- " + command);

    /// <summary>sway's layout tree, as JSON.</summary>
    public string Tree() => Run("swaymsg", "-s " + _ipc + " -t get_tree");

    /// <summary>
    /// The view titled <paramref name="title"/> in sway's layout tree: its rectangle on the output (logical pixels) and
    /// its border mode ("none", "csd", ...); null when there is none.
    /// </summary>
    public (int X, int Y, int Width, int Height, string Border)? View(string title)
    {
        using System.Text.Json.JsonDocument tree = System.Text.Json.JsonDocument.Parse(Tree());
        return Find(tree.RootElement, title);

        static (int, int, int, int, string)? Find(System.Text.Json.JsonElement node, string title)
        {
            if (node.TryGetProperty("name", out System.Text.Json.JsonElement name) && name.ValueKind == System.Text.Json.JsonValueKind.String &&
                name.GetString() == title && node.TryGetProperty("pid", out _))
            {
                System.Text.Json.JsonElement rect = node.GetProperty("rect");
                string border = node.TryGetProperty("border", out System.Text.Json.JsonElement b) ? b.GetString() ?? "" : "";
                return (rect.GetProperty("x").GetInt32(), rect.GetProperty("y").GetInt32(), rect.GetProperty("width").GetInt32(), rect.GetProperty("height").GetInt32(), border);
            }
            foreach (string children in (ReadOnlySpan<string>)["nodes", "floating_nodes"])
            {
                if (!node.TryGetProperty(children, out System.Text.Json.JsonElement list))
                    continue;
                foreach (System.Text.Json.JsonElement child in list.EnumerateArray())
                {
                    if (Find(child, title) is { } found)
                        return found;
                }
            }
            return null;
        }
    }

    /// <summary>Takes a screenshot of the output with grim, as RGB rows top to bottom.</summary>
    public (int Width, int Height, byte[] Rgb) Screenshot()
    {
        string file = Path.Combine(RuntimeDirectory, "shot.ppm");
        Run("grim", "-t ppm " + file);
        return Ppm.Read(File.ReadAllBytes(file));
    }

    private string? FindIpc()
    {
        if (_ipc is not null)
            return _ipc;
        foreach (string file in Directory.GetFiles(RuntimeDirectory, "sway-ipc.*.sock"))
            return _ipc = file;
        return null;
    }
}

/// <summary>Headless weston: no xdg-decoration (client-side decorations), no fractional scale.</summary>
internal sealed class Weston : DisplayServer
{
    private readonly string _socket;

    public Weston(int scale = 1)
    {
        _socket = Path.Combine(RuntimeDirectory, "weston-1");
        Process weston = Start("weston", "--backend=headless --renderer=pixman --socket=weston-1 --width=1024 --height=768 --idle-time=0 --scale=" + scale);
        WaitUntil(() => File.Exists(_socket), weston, "weston");
        // weston creates the socket before its shell is up; a client's first round trip then waits for it.
    }

    public override string ConnectionName => _socket;

    public override (string Name, string Value)[] ClientEnvironment() => [("WAYLAND_DISPLAY", _socket)];
}

/// <summary>
/// weston nested in headless sway (its Wayland back end, a window at sway's origin), so that sway's virtual input
/// reaches weston's clients: the way to drive weston's own input handling (its popup grabs check serials) from a test. Its kiosk shell makes the client's window fill weston's output, so a press in sway's output lands in it.
/// </summary>
internal sealed class NestedWeston : DisplayServer
{
    private readonly string _socket;

    public NestedWeston(Sway sway)
    {
        _socket = Path.Combine(RuntimeDirectory, "weston-nested");
        Process weston = Start("weston", "--backend=wayland --renderer=pixman --width=1000 --height=740 --shell=kiosk --socket=weston-nested --idle-time=0",
            ("WAYLAND_DISPLAY", sway.ConnectionName));
        WaitUntil(() => File.Exists(_socket), weston, "weston");
        string needle = "\"pid\": " + weston.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        WaitUntil(() => sway.Tree().Contains(needle, StringComparison.Ordinal), weston, "nested weston view in sway");
    }

    public override string ConnectionName => _socket;

    public override (string Name, string Value)[] ClientEnvironment() => [("WAYLAND_DISPLAY", _socket)];
}

/// <summary>Reads binary PPM (P6) images.</summary>
internal static class Ppm
{
    public static (int Width, int Height, byte[] Rgb) Read(byte[] data)
    {
        int position = 0;
        string magic = Token(data, ref position);
        if (magic != "P6")
            throw new InvalidDataException("Not a binary PPM.");
        int width = int.Parse(Token(data, ref position), System.Globalization.CultureInfo.InvariantCulture);
        int height = int.Parse(Token(data, ref position), System.Globalization.CultureInfo.InvariantCulture);
        int max = int.Parse(Token(data, ref position), System.Globalization.CultureInfo.InvariantCulture);
        if (max != 255)
            throw new InvalidDataException("Only 8-bit PPM is supported.");
        position++; // One whitespace byte after the header.
        byte[] rgb = new byte[width * height * 3];
        Array.Copy(data, position, rgb, 0, rgb.Length);
        return (width, height, rgb);
    }

    private static string Token(byte[] data, ref int position)
    {
        while (position < data.Length && (char.IsWhiteSpace((char)data[position]) || data[position] == '#'))
        {
            if (data[position] == '#')
            {
                while (position < data.Length && data[position] != '\n')
                    position++;
            }
            position++;
        }
        int start = position;
        while (position < data.Length && !char.IsWhiteSpace((char)data[position]))
            position++;
        return Encoding.ASCII.GetString(data, start, position - start);
    }
}

/// <summary>Xvfb (X11) without a window manager; xdotool (XTEST) for input, xclip for the clipboard, xwd for pixels.</summary>
internal sealed class Xvfb : DisplayServer
{
    private readonly string _display;
    private readonly FileStream? _claimFile;
    private readonly string? _claimPath;

    /// <param name="dpi">An <c>Xft.dpi</c> resource to set before any client connects, or 0 for none.</param>
    /// <param name="windowManager">Whether to run openbox on the display (started before any client connects).</param>
    /// <param name="extraArgs">Extra command-line arguments passed to Xvfb.</param>
    public Xvfb(int dpi = 0, bool windowManager = false, string extraArgs = "")
    {
        (int number, _claimFile, _claimPath) = ClaimDisplayNumber();
        try
        {
            _display = ":" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string socket = "/tmp/.X11-unix/X" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string extra = string.IsNullOrEmpty(extraArgs) ? "" : " " + extraArgs;
            Process xvfb = Start("Xvfb", _display + " -screen 0 " + Width + "x" + Height + "x24 -nolisten tcp -noreset" + extra);
            WaitUntil(() => File.Exists(socket) && TryRun("xdpyinfo", ""), xvfb, "Xvfb");
            if (dpi > 0)
                Resources("Xft.dpi: " + dpi.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (windowManager)
            {
                Process openbox = Start("openbox", "--sm-disable", ("DISPLAY", _display));
                WaitUntil(() => TryRun("sh", "-c \"xprop -root _NET_SUPPORTING_WM_CHECK | grep -q 'window id'\""), openbox, "openbox");
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>xwininfo's absolute position and size of a window.</summary>
    public (int X, int Y, int Width, int Height) Geometry(uint window)
    {
        string info = Run("xwininfo", "-id " + window.ToString(System.Globalization.CultureInfo.InvariantCulture));
        int Field(string name)
        {
            int i = info.IndexOf(name, StringComparison.Ordinal);
            if (i < 0)
                throw new InvalidDataException("xwininfo printed no " + name + ":\n" + info);
            int start = i + name.Length;
            int end = info.IndexOf('\n', start);
            return int.Parse(info.AsSpan(start, (end < 0 ? info.Length : end) - start).Trim(), System.Globalization.CultureInfo.InvariantCulture);
        }
        return (Field("Absolute upper-left X:"), Field("Absolute upper-left Y:"), Field("Width:"), Field("Height:"));
    }

    /// <summary>xwininfo's line for a field ("Depth:", "Map State:", "Override Redirect State:").</summary>
    public string Info(uint window, string field)
    {
        string info = Run("xwininfo", "-id " + window.ToString(System.Globalization.CultureInfo.InvariantCulture));
        int i = info.IndexOf(field, StringComparison.Ordinal);
        if (i < 0)
            return "";
        int end = info.IndexOf('\n', i);
        return info.Substring(i + field.Length, (end < 0 ? info.Length : end) - i - field.Length).Trim();
    }

    /// <summary>The pixels of one window with xwd, as 32-bit values (alpha in the top byte for a 32-bit visual).</summary>
    public (int Width, int Height, uint[] Pixels) WindowPixels(uint window)
    {
        string file = System.IO.Path.Combine(RuntimeDirectory, "window.xwd");
        Run("sh", "-c \"xwd -id " + window.ToString(System.Globalization.CultureInfo.InvariantCulture) + " -silent > " + file + "\"");
        byte[] data = File.ReadAllBytes(file);
        uint Field(int index) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(index * 4));
        int headerSize = (int)Field(0);
        int width = (int)Field(4);
        int height = (int)Field(5);
        bool lsbFirst = Field(7) == 0;
        int bitsPerPixel = (int)Field(11);
        int bytesPerLine = (int)Field(12);
        int colors = (int)Field(19);
        if (bitsPerPixel != 32)
            throw new InvalidDataException("xwd wrote " + bitsPerPixel + " bits per pixel.");
        int start = headerSize + colors * 12;
        uint[] pixels = new uint[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = start + y * bytesPerLine + x * 4;
                pixels[y * width + x] = lsbFirst
                    ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i))
                    : System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(i));
            }
        }
        return (width, height, pixels);
    }

    /// <summary>The screen's size.</summary>
    public const int Width = 1024;

    /// <inheritdoc cref="Width"/>
    public const int Height = 768;

    public override string ConnectionName => _display;

    public override (string Name, string Value)[] ClientEnvironment() => [("DISPLAY", _display)];

    /// <summary>Replaces the screen's resources (RESOURCE_MANAGER) with xrdb.</summary>
    public void Resources(string text) => Run("xrdb", "-load -", text + "\n");

    /// <summary>Runs xdotool.</summary>
    public string XDoTool(string arguments) => Run("xdotool", arguments);

    /// <summary>Loads an XKB keymap built from includes (layout "de", ...) with xkbcomp.</summary>
    public void Layout(string layout)
    {
        string file = Path.Combine(RuntimeDirectory, "keymap.xkb");
        File.WriteAllText(file, "xkb_keymap {\n" +
            "  xkb_keycodes { include \"evdev+aliases(qwertz)\" };\n" +
            "  xkb_types { include \"complete\" };\n" +
            "  xkb_compat { include \"complete\" };\n" +
            "  xkb_symbols { include \"pc+" + layout + "+inet(evdev)\" };\n" +
            "  xkb_geometry { include \"pc(pc105)\" };\n" +
            "};\n");
        Run("xkbcomp", "-w0 " + file + " " + _display);
    }

    /// <summary>A screenshot of the root window, as RGB rows top to bottom (xwd's ZPixmap, 32 bits per pixel).</summary>
    public (int Width, int Height, byte[] Rgb) Screenshot()
    {
        string file = Path.Combine(RuntimeDirectory, "shot.xwd");
        Run("sh", "-c \"xwd -root -silent > " + file + "\"");
        byte[] data = File.ReadAllBytes(file);
        uint Field(int index) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(index * 4));
        int headerSize = (int)Field(0);
        int width = (int)Field(4);
        int height = (int)Field(5);
        bool lsbFirst = Field(7) == 0;
        int bitsPerPixel = (int)Field(11);
        int bytesPerLine = (int)Field(12);
        int colors = (int)Field(19);
        // 32 bits per pixel usually; 24 (packed) has been seen while a depth-32 window (an ARGB popup) is mapped.
        if (bitsPerPixel != 32 && bitsPerPixel != 24)
            throw new InvalidDataException("xwd wrote " + bitsPerPixel + " bits per pixel.");
        int bytesPerPixel = bitsPerPixel / 8;
        int start = headerSize + colors * 12;
        byte[] rgb = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = start + y * bytesPerLine + x * bytesPerPixel;
                uint pixel = bytesPerPixel == 4
                    ? (lsbFirst
                        ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i))
                        : System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(i)))
                    : (lsbFirst
                        ? (uint)(data[i] | (data[i + 1] << 8) | (data[i + 2] << 16))
                        : (uint)((data[i] << 16) | (data[i + 1] << 8) | data[i + 2]));
                int o = (y * width + x) * 3;
                rgb[o] = (byte)(pixel >> 16);
                rgb[o + 1] = (byte)(pixel >> 8);
                rgb[o + 2] = (byte)pixel;
            }
        }
        return (width, height, rgb);
    }

    private bool TryRun(string file, string arguments)
    {
        try
        {
            Run(file, arguments);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static (int Number, FileStream Claim, string ClaimPath) ClaimDisplayNumber()
    {
        int start = 40 + (Environment.ProcessId * 37) % 200;
        for (int offset = 0; offset < 500; offset++)
        {
            int n = 40 + (start - 40 + offset) % 500;
            string suffix = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (File.Exists("/tmp/.X" + suffix + "-lock") || File.Exists("/tmp/.X11-unix/X" + suffix))
                continue;
            string claimPath = "/tmp/.fuju-x-claim-" + suffix;
            try
            {
                var claim = new FileStream(claimPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                if (!File.Exists("/tmp/.X" + suffix + "-lock") && !File.Exists("/tmp/.X11-unix/X" + suffix))
                    return (n, claim, claimPath);
                claim.Dispose();
                try { File.Delete(claimPath); } catch (IOException) { }
            }
            catch (IOException)
            {
            }
        }

        throw new InvalidOperationException("No free X11 display number found in 40..539.");
    }

    public override void Dispose()
    {
        try
        {
            base.Dispose();
        }
        finally
        {
            if (_claimPath is not null)
            {
                try
                {
                    File.Delete(_claimPath);
                }
                catch (IOException)
                {
                }
            }
            _claimFile?.Dispose();
        }
    }
}
