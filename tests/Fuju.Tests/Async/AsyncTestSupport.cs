using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

/// <summary>An application for tests: one window on given content, and a record of unhandled errors.</summary>
internal sealed class TestApp(Func<Node> content, bool handleErrors = true) : App
{
    public List<Exception> Errors { get; } = [];

    protected override Window MainWindow() => Window("Test", new Size(400, 300), content);

    protected override void OnUnhandledException(Exception exception)
    {
        if (!handleErrors)
        {
            base.OnUnhandledException(exception);
            return;
        }

        Assert.AreEqual(ThreadAccess.Owner, Environment.CurrentManagedThreadId, "Errors arrive on the UI thread.");
        Errors.Add(exception);
    }
}

/// <summary>A component whose state an asynchronous handler writes after an await.</summary>
internal sealed class Saver : Component
{
    public TaskCompletionSource Gate { get; set; } = new();

    public int Saved { get => Get(ref field); set => Set(ref field, value); }

    public int Started { get; private set; }

    public CancellationToken Token { get; private set; }

    public StackLayout SaveButton { get; private set; } = null!;

    protected override Node Build() =>
        Column(
            Text(() => "Saved " + Saved.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            SaveButton = Button("Save", async ct =>
            {
                Started++;
                Token = ct;
                await Gate.Task;
                Saved++;
            }));
}

internal static class Wait
{
    /// <summary>Waits for a signal from another thread; fails the test instead of hanging.</summary>
    public static void For(ManualResetEventSlim signal)
    {
        if (!signal.Wait(TimeSpan.FromSeconds(10)))
            throw new TimeoutException("A background step never happened.");
    }

    public static void For(Task task)
    {
        if (!task.Wait(TimeSpan.FromSeconds(10)))
            throw new TimeoutException("A background task never finished.");
    }
}
