# Asynchronous work

This page covers work that takes time: event handlers that `await`, computations moved off the UI thread,
commands, data that loads, and data that arrives from other threads. In Fuju, code after an `await` comes back to
the UI thread by itself, and asynchronous work started by a component stops when the component goes. Read
[State and structure](state.md) first, in particular [components](state.md#components) and
[threads](state.md#threads).

## Asynchronous handlers

`Button` and the `.Clickable` modifier accept an asynchronous lambda. The framework starts it on a click, waits
for its task and handles how it ends:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Handlers.cs#handler -->
```csharp
public sealed partial class NoteEditor(INoteStore store) : Component
{
    [State] public partial string Draft { get; set; } = "";
    [State] public partial string Status { get; set; } = "";

    protected override Node Build() =>
        Column(
            TextField(() => Draft, v => Draft = v),
            Button("Save", async ct =>
            {
                await store.SaveAsync(Draft, ct);
                Status = "Saved"; // on the UI thread, in this component
            }).TestId("save"),
            Text(() => Status).TestId("status")
        );
}
```
<!-- endsnippet -->

- **The control is disabled while the task runs.** It shows its disabled style and ignores clicks, so the handler
  never runs twice at once; when the task ends the control is enabled again. While it runs, the handler owns the
  control's enabled state: a control that must also be disabled for other reasons is better bound to a
  [`Command`](#command).
- **The handler may take a `CancellationToken`** (`async ct => ...`, as above). It is the token of the scope the
  button was built in, cancelled when that scope is disposed; see [Cancellation](#cancellation).
- **A failure goes to `App.OnUnhandledException`**, on the UI thread. Cancellation through the handler's own token
  is not a failure. An asynchronous lambda always picks these overloads, so a handler is never `async void`.

`OnUnhandledException` receives every exception that escapes asynchronous work and nothing else handles: a
handler, a stream consumed with `Inbox.Consume`, a callback registered on a scope's token. Its default rethrows
the exception with its stack trace, which means what an exception thrown by a synchronous click handler means:
the event loop ends and `App.Run` throws. Override it to log or show the error and carry on:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Handlers.cs#unhandled -->
```csharp
public sealed class NotesApp(INoteStore store) : App
{
    public string? LastError { get; private set; }

    protected override Window MainWindow() => Window("Notes", () => new NoteEditor(store));

    // The default rethrows, which ends the application. This one keeps it running.
    protected override void OnUnhandledException(Exception exception) => LastError = exception.Message;
}
```
<!-- endsnippet -->

Errors of a `Command` and of a `Resource<T>` do not go there; they are kept in their `Error` properties.

## Where `await` resumes

Code after an `await` in a handler, a `Build`, an effect or a binding resumes on the UI thread, in the scope it
started in, so it can read and write state. This holds for any task you await, not only Fuju's. The exception is
`ConfigureAwait(false)`, which resumes on the thread pool: do not use it in code that touches state (in
development builds, state touched there throws; see [threads](state.md#threads)).

## Background work

`Background.Run` runs work on the thread pool, and the code after the `await` is back on the UI thread:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Handlers.cs#background -->
```csharp
public sealed partial class PrimeCounter : Component
{
    [State] public partial int Limit { get; set; } = 100_000;
    [State] public partial string Result { get; set; } = "";

    protected override Node Build() =>
        Column(
            Button("Count primes", async () =>
            {
                int limit = Limit; // read state here, on the UI thread
                int count = await Background.Run(ct => CountPrimes(limit, ct));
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
```
<!-- endsnippet -->

The work itself must not touch state: it receives its inputs as captured values (`limit`, read before the call)
and hands its output back as the result. Called on the UI thread, `Background.Run` ties the work to the current
scope: the token it passes (`ct` above) is the scope's, and if the scope is disposed before the work ends, the
returned task never completes, so nothing after the `await` runs. There are overloads for actions and functions,
with and without the token, and for asynchronous work (`Background.Run(async ct => ...)`), whose own awaits stay on
the thread pool.

## Cancellation

Every component, `Show` branch, `For` item and `Dynamic` run has a scope, which owns what was created in it. When
the scope is disposed, its `CancellationToken` is cancelled, and asynchronous work that belongs to it is
abandoned: an `await` that has not resumed yet never resumes. Code after the cancellation point does not run,
including `finally` blocks and the disposal at the end of a `using`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Handlers.cs#cancellation -->
```csharp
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
                Status = "Time is up";
            }
            finally
            {
                cleanUp(); // not called if the component unmounts during the delay
            }
        });
}
```
<!-- endsnippet -->

If the component unmounts during the delay, neither "Time is up" nor `cleanUp()` runs. This is deliberate: code
that resumed there would write state of a component that no longer exists. The analyzer reports a `finally` block
or a `using` that encloses an `await` in a component (FUJU0108), so the mistake does not pass silently. Cleanup
that must happen when the component goes belongs in a callback registered on the component's token, `Unmounted`,
which runs synchronously, on the UI thread, while the component's scope is disposed:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Handlers.cs#scope-token -->
```csharp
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
```
<!-- endsnippet -->

The token reaches your code in several ways:

- as the parameter of an asynchronous handler (`async ct => ...`), of `Background.Run(ct => ...)`, of a command's
  action and of a resource's loader;
- as the component's `Unmounted`, cancelled when its current mount ends (it is the token of the scope `Build` runs
  in, the same one its asynchronous handlers receive), as above;
- as `Scope.CurrentScope!.CancellationToken` anywhere else the framework runs your code: in a `Show` branch, a
  `For` item, a `Dynamic` run, or any synchronous or asynchronous event handler Fuju invokes (a click, a key, a shortcut,
  a menu item, an accessibility action), which runs in the scope of the code that built its node.
  `Scope.CurrentScope` is `null` outside any scope, hence the `!`.

Pass it on to what you call (`HttpClient`, `Task.Delay`, file reads), so that the work itself stops too: abandoning
an `await` does not stop the operation it waits for.

## Command

A `Command` is an asynchronous action with tracked state: whether it is running (`IsRunning`), whether it can run
(`CanExecute`) and how its last execution failed (`Error`). Bound to a button, it enables and disables the button by
itself:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Loading.cs#command -->
```csharp
public sealed partial class Publisher(IPublishing api) : Component
{
    [State] public partial string Title { get; set; } = "";

    public Command Publish => field ??= new(
        ct => api.PublishAsync(Title, ct),
        canExecute: () => Title.Length > 0);

    protected override Node Build() =>
        Column(
            TextField(() => Title, v => Title = v).TestId("title"),
            Button("Publish", Publish).TestId("publish"),
            Text(() => Publish.IsRunning ? "Publishing" : Publish.Error?.Message ?? "").TestId("status")
        );
}
```
<!-- endsnippet -->

- The button is enabled exactly while `CanExecute` holds: the `canExecute` condition (tracked, like a binding)
  holds and, by default, the command is not running.
- What executing it while it runs does is the `reentrancy` argument: `CommandReentrancy.Disallow` (the default)
  ignores the new execution; `CancelPrevious` cancels the running one, ignores its outcome and starts the new one,
  for searches and refreshes; `Allow` runs them side by side.
- Each execution belongs to the scope that started it (the clicked button's) and gets a token that is cancelled by
  `Cancel()` and when that scope is disposed. The command itself is an ordinary state object that belongs to no
  scope, so one command can be shared by several buttons or components.
- A failure sets `Error` and is not reported to `App.OnUnhandledException`: showing `Error` is how a command's
  failure is handled. Starting an execution clears it; so does `ClearError()`. Cancellation is not a failure.
- `Execute()` starts an execution from code; `ExecuteAsync()` also returns a task that completes when it ends (and
  never fails; the failure is in `Error`).

The `field ??= new(...)` form creates the command when it is first read, which is the usual declaration.

## Loading data: `Await`

Data that loads is part of the structure of the interface: a subtree while it loads, one if it failed, one with
the result. `Await` shows exactly that, and loads again when the tracked input changes:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Loading.cs#await -->
```csharp
public sealed partial class UserCard(IUserDirectory users) : Component
{
    [State] public partial int UserId { get; set; } = 1;

    protected override Node Build() =>
        Await(
            source: () => UserId,
            load: (id, ct) => users.GetNameAsync(id, ct),
            loading: () => Text("Loading"),
            error: e => Text($"Could not load the user: {e.Message}"),
            content: name => Text(name).TestId("name"));
}
```
<!-- endsnippet -->

- `source` is tracked. When the value it returns changes (compared with `EqualityComparer<T>.Default`), the running
  load is cancelled through its token and `load` runs again with the new value. `load` itself is not tracked.
- Only the latest load can change what is shown: a superseded load's result or failure is ignored, even if it
  arrives after the newer one.
- Each subtree is built in a scope of its own when its state begins and destroyed when it ends, as with `Show`. A
  new result is a new state, so `content` runs once per completed load. Passing `null` for `loading` or `error`
  shows nothing in that state.
- A second form takes only a loader, `Await(ct => users.GetNameAsync(UserId, ct), loading, error, content)`: what
  the loader reads before its first `await` is tracked, and a change starts a new load.
- The load belongs to the scope the `Await` was created in, so removing its component cancels it.

## `Resource<T>`

`Await` is built on `Resource<T>`: asynchronous derived data, with tracked `Value`, `HasValue`, `IsLoading` and
`Error`. Create one yourself when you need its state in more than one place, or a debounce:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Loading.cs#resource -->
```csharp
public sealed partial class UserSearch(IUserDirectory users, TimeProvider time) : Component
{
    [State] public partial string Query { get; set; } = "";

    protected override Node Build()
    {
        Resource<string[]> results = Resource.Create(
            source: () => Query,
            load: (query, ct) => users.SearchAsync(query, ct),
            debounce: TimeSpan.FromMilliseconds(300),
            timeProvider: time);

        return Column(
            TextField(() => Query, v => Query = v).TestId("query"),
            Text(() => results.IsLoading ? "Searching" : "").TestId("busy"),
            Text(() => string.Join(", ", results.Value ?? [])).TestId("results")
        );
    }
}
```
<!-- endsnippet -->

- **Debounce.** After a change of the source, the load starts only once the source has stayed unchanged for the
  debounce time (300 ms above), so typing a word starts one search, not one per letter. The first load starts at
  once. The `timeProvider` is the clock of the debounce (`TimeProvider.System` by default); tests pass a
  `ManualTimeProvider`. The `Await` forms that take a source or a loader have no debounce: pass a resource to
  `Await(resource, loading, error, content)` for one.
- **Superseded requests are cancelled.** A change of the source cancels the pending load through its token, a
  debounce wait included, and its outcome is ignored.
- **While a load is pending**, `IsLoading` is true and `Value` keeps the last loaded value, so the old results stay
  on screen until the new ones arrive. A successful load sets `Value` and clears `Error`; a failed one sets `Error`
  and keeps `Value`; a cancelled one changes nothing.
- A resource belongs to the scope it is created in and stops with it. `Reload()` loads again at once; `Dispose()`
  stops it earlier.
- `Resource.Create(ct => ...)` with only a loader tracks what the loader reads before its first `await`, like the
  second form of `Await`.

## Data from other threads

Data produced on another thread (a device callback, a socket, a file watcher) comes in through an `Inbox<T>`.
`Send` may be called on any thread; the handler runs on the UI thread, once per item, in the order the items were
sent:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Inboxes.cs#inbox -->
```csharp
public sealed partial class TemperatureView(IThermometer thermometer) : Component
{
    [State] public partial double Celsius { get; set; }

    protected override Node Build()
    {
        // Send may be called on any thread; the handler runs on the UI thread, in this component.
        var readings = new Inbox<double>(value => Celsius = value);
        thermometer.Subscribe(readings.Send);

        return Text(() => $"{Celsius:0.0} degrees").TestId("temperature");
    }
}
```
<!-- endsnippet -->

- The inbox belongs to the scope it is created in (create it on the UI thread, in `Build` say). Its handler runs in
  that scope, and once the scope is disposed, items still waiting are dropped and `Send` returns `false`.
- Items that arrive together are handled in one pass on the UI thread, so a fast producer costs one wake-up per
  batch, not one per item.
- An exception thrown by the handler leaves that pass as one thrown by a synchronous event handler does; the items
  after it are still delivered.

An asynchronous stream (`IAsyncEnumerable<T>`) is consumed with `Inbox.Consume`, which enumerates it on the thread
pool and hands each item to a handler on the UI thread:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Inboxes.cs#consume -->
```csharp
public sealed class ChatView(IAsyncEnumerable<string> messages) : Component
{
    public StateList<string> Messages { get; } = new();

    protected override Node Build()
    {
        // Enumerated on the thread pool, handled on the UI thread, stopped when the component unmounts.
        Inbox.Consume(messages, message => Messages.Add(message));

        return Text(() => Messages.Count == 0 ? "No messages" : $"{Messages.Count} messages, the last: {Messages[^1]}")
            .TestId("chat");
    }
}
```
<!-- endsnippet -->

Enumeration stops when the current scope is disposed: the stream's token is cancelled and items still waiting are
dropped. If the stream fails, the exception goes to `App.OnUnhandledException` after the items before it have been
handled. `Consume` returns the inbox; disposing it stops the consumption earlier.

## What the first `Task` costs

Fuju's asynchronous model is the base library's `Task`. The first use of tasks in an application brings the
library's task machinery and thread pool into the executable; it is paid once, and every later handler, resource,
image or file dialog shares it. An application without any asynchronous code carries none of
it.

## Testing asynchronous code

`Fuju.Testing` runs a component's asynchronous work on the test's own thread, when the test says so (see
[Testing](testing.md#asynchronous-work)):

- `ui.RunUntilIdle()` runs everything posted to the UI thread (continuations after `await`, inbox deliveries) and
  waits for `Background.Run` work the component awaits. Every action (`Click`, `Type`) ends with it.
- `ui.Await(task)` runs the window until a task completes and returns its result.
- `ui.RunUntil(() => condition)` runs it until a condition holds, for work that other threads post (an inbox fed
  from another thread, a stream).
- A `ManualTimeProvider` is a clock that moves only in `Advance`: pass it as the `timeProvider` of a resource or to
  `Task.Delay(delay, time, ct)`. `ui.AdvanceTime` moves the test's own clock, `ui.Time`, with the frames.
- A `TaskCompletionSource` in a fake service lets the test decide when a call completes and how.

The tests of the examples on this page are in
[`tests/Fuju.Docs.Tests/Guide/Async/AsyncTests.cs`](../../tests/Fuju.Docs.Tests/Guide/Async/AsyncTests.cs).

Next: [Testing](testing.md), [Desktop integration](desktop-integration.md).
