namespace Fuju;

/// <summary>
/// An entry point for data produced on other threads: <see cref="Send"/> may be called from any thread,
/// and the handler runs on the UI thread, once per item, in the order the items were sent.
/// </summary>
/// <remarks>
/// <para>
/// An inbox belongs to the scope it is created in. Its handler runs in that scope, and once the scope is
/// disposed (or the inbox is) items still waiting are dropped and <see cref="Send"/> ignores new ones.
/// Items sent from one thread arrive in the order that thread sent them; items from several threads
/// arrive in the order their <see cref="Send"/> calls took effect.
/// </para>
/// <para>
/// Items that arrive together are handled in one work item on the UI thread, so a fast producer costs
/// one wake-up per batch rather than one per item. An exception thrown by the handler leaves the work
/// item, as one thrown by a synchronous event handler does; the items after it are still delivered.
/// Without a running application or an open window there is no UI thread to deliver to: items wait,
/// and the first <see cref="Send"/> after one appears delivers them.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed class Inbox<T> : IDisposable
{
    private static readonly SendOrPostCallback s_deliver = static i => ((Inbox<T>)i!).Deliver();
    private static readonly Action<object?> s_close = static i => ((Inbox<T>)i!).Dispose();

    private readonly Action<T> _handler;
    private readonly Scope? _scope;
    private readonly Lock _gate = new();
    private readonly CancellationTokenRegistration _registration;
    private readonly Queue<T> _items = new();
    private bool _scheduled;
    private volatile bool _closed;

    /// <summary>Creates an inbox in the current scope. Call it on the UI thread.</summary>
    /// <param name="handler">Handles one item on the UI thread.</param>
    public Inbox(Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
        _scope = Scope.Current;
        if (_scope is not null)
        {
            _closed = _scope.IsDisposed;
            _registration = _scope.CancellationToken.UnsafeRegister(s_close, this);
        }
    }

    /// <summary>Whether the inbox has stopped accepting items, because it or its scope was disposed.</summary>
    public bool IsClosed => _closed;

    /// <summary>Queues an item for the handler. May be called from any thread.</summary>
    /// <returns>Whether the item was accepted; <see langword="false"/> once the inbox is closed.</returns>
    public bool Send(T item)
    {
        bool post = false;
        lock (_gate)
        {
            if (_closed)
                return false;
            _items.Enqueue(item);
            if (!_scheduled)
                _scheduled = post = true;
        }

        if (post)
            Schedule();
        return true;
    }

    /// <summary>Closes the inbox: waiting items are dropped and later ones are ignored.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed)
                return;
            _closed = true;
            _items.Clear();
        }

        _registration.Dispose();
    }

    private void Schedule()
    {
        // Without a dispatcher (no application running and no window open) the items wait; the next
        // send that finds one delivers them all.
        if (UIDispatcher.Current is { } dispatcher)
        {
            dispatcher.Post(s_deliver, this, _scope, requireLiveScope: true);
            return;
        }

        lock (_gate)
            _scheduled = false;
    }

    private void Deliver()
    {
        // The items waiting now; later ones have scheduled a delivery of their own. Items are taken one
        // at a time, so a nested event loop inside the handler keeps delivering them in order.
        int budget;
        lock (_gate)
        {
            _scheduled = false;
            budget = _items.Count;
        }

        bool finished = false;
        try
        {
            while (budget-- > 0)
            {
                T item;
                lock (_gate)
                {
                    if (_closed || !_items.TryDequeue(out item!))
                        break;
                }

                _handler(item);
            }

            finished = true;
        }
        finally
        {
            if (!finished)
                Reschedule();
        }
    }

    /// <summary>After a handler threw, makes sure the items behind it are still delivered.</summary>
    private void Reschedule()
    {
        bool post = false;
        lock (_gate)
        {
            if (!_closed && _items.Count > 0 && !_scheduled)
                _scheduled = post = true;
        }

        if (post)
            Schedule();
    }
}

/// <summary>Consumes asynchronous streams on the UI thread.</summary>
public static class Inbox
{
    /// <summary>
    /// Enumerates an asynchronous stream on the thread pool and hands each item to a handler on the UI
    /// thread, in order, through an <see cref="Inbox{T}"/> in the current scope.
    /// </summary>
    /// <remarks>
    /// Enumeration stops when the current scope is disposed: the stream's token is cancelled and items
    /// still waiting are dropped. If the stream fails, the exception goes to
    /// <see cref="App.OnUnhandledException"/> after the items before it have been handled.
    /// </remarks>
    /// <param name="source">The stream.</param>
    /// <param name="handler">Handles one item on the UI thread.</param>
    /// <returns>The inbox the items go through; disposing it stops the consumption.</returns>
    public static Inbox<T> Consume<T>(IAsyncEnumerable<T> source, Action<T> handler)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(handler);
        var inbox = new Inbox<T>(handler);
        Scope? scope = Scope.Current;
        CancellationToken token = scope?.CancellationToken ?? CancellationToken.None;
        _ = Task.Run(() => Pump(source, inbox, scope, token), token);
        return inbox;
    }

    private static async Task Pump<T>(IAsyncEnumerable<T> source, Inbox<T> inbox, Scope? scope, CancellationToken token)
    {
        try
        {
            await foreach (T item in source.WithCancellation(token).ConfigureAwait(false))
            {
                if (!inbox.Send(item))
                    return;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || inbox.IsClosed)
        {
        }
        catch (Exception e)
        {
            // Behind the items already sent, and dropped with them if the scope goes first.
            if (UIDispatcher.Current is { } dispatcher)
                dispatcher.Post(static e => AsyncErrors.Report((Exception)e!), e, scope, requireLiveScope: true);
            else
                AsyncErrors.Report(e);
        }
    }
}
