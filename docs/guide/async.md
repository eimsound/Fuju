# Asynchronous work

When you click Save, the handler starts on the UI thread. If the save is still in progress at `await`, the
handler gives the thread back to the event loop. The window can respond to input while the operation runs.
When the operation finishes, the handler continues on the UI thread, even if the editor has closed.

Choose the lifetime that fits the work.

| Intent | What to use | When the UI goes away |
| --- | --- | --- |
| Finish a save or a deletion the user confirmed | `async () => ...` | The method continues and can update shared state. |
| Stop a refresh or a timer | `async ct => ...` | Fuju requests cancellation. Pass the token on and check it before updating that page. |
| Show data for the current selection | [`Await`](#loading-data-await) or [`Resource<T>`](#resourcet) | Fuju cancels the load and ignores late results and errors. |
| Display events from a worker | [`Inbox`](#data-from-other-threads) | Pending and future deliveries stop. |

These rules apply while the application's event loop is running. See also [components](state.md#components)
and [threads](state.md#threads).

## Asynchronous handlers

`Button` and the `.Clickable` modifier accept an asynchronous lambda. The framework starts it on a click, waits
for its task and handles how it ends. Here the user has asked for a save, so the button passes no cancellation token.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Handlers.cs#handler -->
```csharp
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
```
<!-- endsnippet -->

- **The control is disabled while the task runs.** A second click cannot start another save. When the task
  ends, Fuju enables the control again if it is still present. Use a [`Command`](#command) to combine this
  with other conditions.
- **The handler can take a `CancellationToken`** (`async ct => ...`). Its lifetime is the scope where the button
  was built. See [Cancellation](#cancellation).
- **An unhandled failure reaches `App.OnUnhandledException`** on the UI thread, even after the button goes.
  Cancellation through the handler's own token is expected. An asynchronous lambda picks the overload that
  returns a task, so the framework can observe how it ends.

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

Fuju installs a `SynchronizationContext` while it runs a handler, a build, an effect or a binding. An ordinary
`await` captures that context when it has to wait. The rest of the method runs on the UI thread with the
original scope current. This works for tasks from your own services too. `ConfigureAwait(false)` lets code
continue on another thread, so avoid it where you read or write UI state.

A continuation can update a shared list even if the confirmation dialog that started the deletion has closed.
`Toast.Show` and `Dialog.Show` still target the original window. If it has also closed, the toast is skipped,
the dialog returns `ContentDialogResult.None`, and `AppWindow.TryGetCurrent` returns `false`. For an action
specific to the old page, such as navigating away after a save, check its token first.

An application that must finish saving before it exits can await the save in `Window.CanCloseAsync`. Once
the event loop stops, Fuju can no longer run UI continuations.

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
```
<!-- endsnippet -->

Read state on the UI thread before starting the worker and return its output as the result. The worker's own
awaits stay on the thread pool. Use `Background.Run(() => ...)` for independent work. The overload
`Background.Run(token => ...)` passes the current scope's token and can skip work cancelled before it starts.
Either way the task finishes with the worker's result, cancellation or error. The last check above covers
the case where the calculation finished just before the page disappeared.

## Cancellation

Each component mount, `Show` branch, `For` item and `Dynamic` run has a [scope](state.md#components).
Removing just one row cancels the token of a button built in that row. Other rows and the surrounding
component can stay active.

Cancellation is cooperative. Passing `ct` to `Task.Delay` lets the delay stop early. If the operation
ignores the token, it can still finish successfully. Call `ct.ThrowIfCancellationRequested()` after the
`await` to skip any action that only makes sense while this UI is present.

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
                ct.ThrowIfCancellationRequested();
                Status = "Time is up";
            }
            finally
            {
                cleanUp(); // runs on success, cancellation or failure
            }
        });
}
```
<!-- endsnippet -->

Unmounting during the delay makes `await` throw `OperationCanceledException`. The assignment of "Time is up"
is skipped and `finally` runs. Use ordinary `using`, `await using` or `finally` to release a file or a lock
when the operation ends.

For something that must stop **at unmount**, such as an event subscription, register the cleanup on
`Unmounted`. The callback runs synchronously on the UI thread during disposal.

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

- A handler's `ct` and the token passed by `Background.Run` come from the scope that started the work.
  A command or a resource can also request cancellation independently.
- `Unmounted` belongs to the component's current mount. Capture it **before** awaiting if you need to
  guard a particular mount. The same instance can mount again and then has a new token.
- `Scope.CurrentScope` gives you the exact scope running your code, or `null` outside a scope. After
  an `await` it may be disposed. Its token is then cancelled and creating a new effect in it does nothing.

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
        () => api.PublishAsync(Title),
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

- The button follows `CanExecute`, which combines the tracked condition with the reentrancy policy.
  The default, `CommandReentrancy.Disallow`, ignores another execution while the command is running.
- `CancelPrevious` requests cancellation of the previous action, ignores its outcome and starts the new
  one immediately. `Allow` runs actions side by side. In all cases `IsRunning` stays true until every
  started action has finished, including asynchronous cleanup.
- Each execution has its own token. Calling `Cancel()` or disposing the starting scope cancels that token.
  An action without a token, like Publish above, can finish even after the button goes. Several components
  can share one command and see the same busy state.
- A failure sets `Error`, even if the initiating button has gone. The next execution or `ClearError()` clears it.
  Cancellation through the command's token leaves `Error` empty.
- `Execute()` starts the action. `ExecuteAsync()` returns a task you can await until the action finishes.
  It completes as cancelled if the action honoured cancellation or a later execution superseded it.
  Other failures are available through `Error`.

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

`.KeepContentWhileReloading()` leaves the content in place while the data loads again, instead of going back to the
loading subtree: a list that refreshes keeps its scroll position and the focus inside it. A new value then rebuilds the
content, unless it equals the one shown (`EqualityComparer<T>.Default`; the same list instance with other items in it
counts as equal), and a failure shows the error. The first load, and one after a failure, still show the loading
subtree. The resource's `IsLoading` says that a reload is in progress:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Async/Loading.cs#keep-content -->
```csharp
public sealed partial class TeamList(IUserDirectory users) : Component
{
    protected override Node Build()
    {
        Resource<string[]> team = Resource.Create(ct => users.SearchAsync("", ct));
        return Column(
            Button("Refresh", () => team.Reload()),
            Text(() => team.IsLoading ? "Updating" : "").TestId("updating"),
            Await(team,
                loading: () => Text("Loading"),
                error: e => Text(e.Message),
                content: names => Column(names.Select(name => Text(name)).ToArray<Node>())).KeepContentWhileReloading());
    }
}
```
<!-- endsnippet -->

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
image or file picker shares it. An application without any asynchronous code carries none of
it.

## Testing asynchronous code

`Fuju.Testing` runs a component's asynchronous work on the test's own thread, when the test says so (see
[Testing](testing.md#asynchronous-work)):

- `ui.RunUntilIdle()` runs everything posted to the UI thread (continuations after `await`, inbox deliveries) and
  waits for `Background.Run` work started on the UI thread, even after unmount. Every action (`Click`, `Type`) ends with it.
- `ui.Await(task)` runs the window until a task completes and returns its result.
- `ui.RunUntil(() => condition)` runs it until a condition holds, for work that other threads post (an inbox fed
  from another thread, a stream).
- A `ManualTimeProvider` is a clock that moves only in `Advance`: pass it as the `timeProvider` of a resource or to
  `Task.Delay(delay, time, ct)`. `ui.AdvanceTime` moves the test's own clock, `ui.Time`, with the frames.
- A `TaskCompletionSource` in a fake service lets the test decide when a call completes and how.

The tests of the examples on this page are in
[`tests/Fuju.Docs.Tests/Guide/Async/AsyncTests.cs`](../../tests/Fuju.Docs.Tests/Guide/Async/AsyncTests.cs).

Next: [Testing](testing.md), [Desktop integration](desktop-integration.md).
