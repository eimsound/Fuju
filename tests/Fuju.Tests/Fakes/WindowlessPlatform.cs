using Fuju.Platform;
using Fuju.Testing;
using Fuju.Typography;

namespace Fuju.Tests.Fakes;

/// <summary>
/// A platform without windows of its own, as a server is (<see cref="IPlatform.HasWindows"/> is false): a loop that
/// runs what is posted, in order, sleeping while nothing is, until <see cref="Quit"/>; settings in memory; no window.
/// A loop that waits a few seconds for work that never comes fails the test instead of hanging it.
/// </summary>
internal sealed class WindowlessPlatform : IPlatform, IPlatformSettingsStore
{
    private readonly Queue<Action> _posted = new();
    private readonly TestTextSystem _text = new();
    private bool _quit;

    public ITextSystem TextSystem => _text;

    public bool HasWindows => false;

    /// <summary>How many times <see cref="Post"/> has been called.</summary>
    public int PostCount { get; private set; }

    public bool QuitRequested => _quit;

    public Dictionary<string, string> Settings { get; } = [];

    /// <summary>Runs inside <see cref="Run"/> after the ready callback, as the loop's first work after it.</summary>
    public Action<WindowlessPlatform>? Script { get; set; }

    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) =>
        throw new NotSupportedException("A platform without windows opens none.");

    public void Run(Action onReady)
    {
        Post(onReady);
        if (Script is { } script)
            Post(() => script(this));
        while (!_quit)
            RunNext(TimeSpan.FromSeconds(5));
    }

    public void Quit()
    {
        lock (_posted)
        {
            _quit = true;
            Monitor.PulseAll(_posted);
        }
    }

    public void Post(Action action)
    {
        lock (_posted)
        {
            _posted.Enqueue(action);
            PostCount++;
            Monitor.PulseAll(_posted);
        }
    }

    /// <summary>Runs what is posted until nothing is; returns how many ran.</summary>
    public int Drain()
    {
        int count = 0;
        while (true)
        {
            Action? action;
            lock (_posted)
            {
                if (!_posted.TryDequeue(out action))
                    return count;
            }

            action();
            count++;
        }
    }

    /// <summary>Waits for the next posted action, up to <paramref name="timeout"/>, and runs it.</summary>
    public void RunNext(TimeSpan timeout)
    {
        Action? action;
        lock (_posted)
        {
            while (!_posted.TryDequeue(out action))
            {
                if (_quit)
                    return;
                if (!Monitor.Wait(_posted, timeout))
                    throw new TimeoutException("Nothing was posted to the loop.");
            }
        }

        action();
    }

    public string? ReadSetting(string key) => Settings.TryGetValue(key, out string? value) ? value : null;

    public void WriteSetting(string key, string? value)
    {
        if (value is null)
            Settings.Remove(key);
        else
            Settings[key] = value;
    }
}
