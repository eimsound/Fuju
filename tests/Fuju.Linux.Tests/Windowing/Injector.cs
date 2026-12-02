using System.Diagnostics;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Drives <c>wl_inject</c> (Injector/wl_inject.c): virtual pointer and keyboard input, and optionally an input method,
/// on a <see cref="Sway"/> server. Each command returns once the compositor has processed it; the platform still has to
/// pump its own loop to receive the resulting events.
/// </summary>
internal sealed class Injector : IDisposable
{
    private readonly Process _process;
    private readonly List<string> _events = [];

    public const uint BtnLeft = 272;
    public const uint BtnRight = 273;

    public Injector(Sway server, bool inputMethod = false)
    {
        if (InjectorBuild.Path.Length == 0)
            throw new InvalidOperationException("wl_inject was not built (it needs wayland-scanner, cc and the -devel headers).");
        ProcessStartInfo info = new(InjectorBuild.Path, inputMethod ? "--im" : "")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.Environment["XDG_RUNTIME_DIR"] = server.RuntimeDirectory;
        foreach ((string name, string value) in server.ClientEnvironment())
            info.Environment[name] = value;
        _process = Process.Start(info) ?? throw new InvalidOperationException("Could not start wl_inject.");
        string? first = _process.StandardOutput.ReadLine();
        if (first != "ready")
            throw new InvalidOperationException("wl_inject did not start: " + first + _process.StandardError.ReadToEnd());
    }

    /// <summary>The input method events received so far ("activate", "content_type 0 0", "done", ...).</summary>
    public List<string> Events => _events;

    /// <summary>Sends one command and waits for its acknowledgement.</summary>
    public void Send(string command)
    {
        _process.StandardInput.WriteLine(command);
        _process.StandardInput.Flush();
        while (true)
        {
            string? line = _process.StandardOutput.ReadLine();
            if (line is null)
                throw new InvalidOperationException("wl_inject exited: " + _process.StandardError.ReadToEnd());
            if (line == "ok")
                return;
            if (line == "error")
                throw new InvalidOperationException("wl_inject rejected '" + command + "'.");
            if (line.StartsWith("event ", StringComparison.Ordinal))
                _events.Add(line.Substring(6));
        }
    }

    /// <summary>Sets the extent of absolute motion: the output layout's size in logical pixels.</summary>
    public void Extent(int width, int height) => Send("extent " + width + " " + height);

    public void Move(int x, int y) => Send("move " + x + " " + y);

    public void Button(uint code, bool down) => Send("button " + code + (down ? " down" : " up"));

    public void Click(int x, int y)
    {
        Move(x, y);
        Button(BtnLeft, true);
        Button(BtnLeft, false);
    }

    /// <summary>A key press or release by evdev code.</summary>
    public void Key(uint evdev, bool down) => Send("key " + evdev + (down ? " down" : " up"));

    public void Tap(uint evdev)
    {
        Key(evdev, true);
        Key(evdev, false);
    }

    public void Modifiers(uint depressed, uint latched, uint locked, uint group) =>
        Send("mods " + depressed + " " + latched + " " + locked + " " + group);

    /// <summary>Replaces the virtual keyboard's keymap.</summary>
    public void Keymap(string layout, string variant = "-", string options = "-") => Send("keymap " + layout + " " + variant + " " + options);

    public void Dispose()
    {
        try
        {
            _process.StandardInput.Close();
            if (!_process.WaitForExit(2000))
                _process.Kill();
        }
        catch (InvalidOperationException)
        {
        }
        _process.Dispose();
    }
}
