using Fuju;
using static Fuju.UI;

namespace Async;

public interface INoteStore
{
    Task SaveAsync(string text);
}

// snippet: handler
public sealed partial class NoteEditor(INoteStore store) : Component
{
    [State] public partial string Draft { get; set; } = "";
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() =>
        Column(
            TextField(() => Draft, v => Draft = v),
            Button("Save", async () =>
            {
                await store.SaveAsync(Draft);
                Status = "Saved"; // back on the UI thread, even if the editor has gone
            }).TestId("save"),
            Text(() => Status).TestId("status")
        );
}
// endsnippet: handler

// snippet: unhandled
public sealed class NotesApp(INoteStore store) : App
{
    public string? LastError { get; private set; }

    protected override Window MainWindow() => Window("Notes", () => new NoteEditor(store));

    // The default rethrows, which ends the application. This one keeps it running.
    protected override void OnUnhandledException(Exception exception) => LastError = exception.Message;
}
// endsnippet: unhandled

// snippet: background
public sealed partial class PrimeCounter : Component
{
    [State] public partial int Limit { get; set; } = 100_000;
    [State] public partial string Result { get; set; } = "";

    protected override Node Build() =>
        Column(
            Button("Count primes", async ct =>
            {
                int limit = Limit; // read state here, on the UI thread
                int count = await Background.Run(token => CountPrimes(limit, token));
                ct.ThrowIfCancellationRequested();
                Result = $"{count} primes below {limit}";
            }),
            Text(() => Result).TestId("result")
        );

    // Runs on the thread pool: it gets its input as a parameter and touches no state.
    private static int CountPrimes(int limit, CancellationToken cancellationToken)
    {
        int count = 0;
        for (int n = 2; n < limit; n++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool prime = true;
            for (int d = 2; d * d <= n && prime; d++)
                prime = n % d != 0;
            if (prime)
                count++;
        }
        return count;
    }
}
// endsnippet: background

// snippet: cancellation
public sealed partial class Reminder(TimeProvider time, Action cleanUp) : Component
{
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() =>
        Button("Remind me in a minute", async ct =>
        {
            try
            {
                Status = "Waiting";
                await Task.Delay(TimeSpan.FromMinutes(1), time, ct);
                ct.ThrowIfCancellationRequested();
                Status = "Time is up";
            }
            finally
            {
                cleanUp(); // runs on success, cancellation or failure
            }
        });
}
// endsnippet: cancellation

public interface IFeed
{
    void Open();
    void Close();
}

// snippet: scope-token
public sealed class LiveIndicator(IFeed feed) : Component
{
    protected override Node Build()
    {
        feed.Open();
        // Cancelled when the component unmounts; the callback runs then, on the UI thread.
        Unmounted.Register(feed.Close);

        return Text("Live");
    }
}
// endsnippet: scope-token
