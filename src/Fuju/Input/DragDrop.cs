using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Input;

/// <summary>
/// A node's drop target and drag source: what the <see cref="DragDropModifiers"/> set. Allocated on first use; it
/// tells the window's <see cref="DropRouter"/> when a drop target mounts, and follows the pointer during a press when
/// the node is a drag source.
/// </summary>
internal sealed class DragDropBehavior : NodeBehavior, IPointerTracker
{
    private const DragEffects AllEffects = DragEffects.Copy | DragEffects.Move | DragEffects.Link;

    private readonly Node _node;
    private WindowHost? _host;

    // Drag source: the press that may become a drag.
    private Point _pressedAt;
    private bool _armed;
    private bool _touch;           // A finger pressed: inside a scroller it drags only once held, else the scroller pans.
    private long _pressedTicks;

    private DragDropBehavior(Node node)
    {
        _node = node;
        BuildScope = Scope.Current;
    }

    /// <summary>The scope the node was built in: handlers and providers run in it.</summary>
    public Scope? BuildScope { get; }

    // ---- Drop target ----

    public bool IsDropTarget;
    public DragEffects Effects = AllEffects;
    public DataFormat[] Accepts = [];
    public Action<DropEventArgs>? Enter;
    public Action<DropEventArgs>? Over;
    public Action? Leave;
    public Action<DropEventArgs>? Drop;
    public Func<DropEventArgs, Task>? DropAsync;

    // ---- Drag source ----

    public Func<DragContent?>? Start;
    public IItemPress? Press; // The control's own press on the node, which goes on until a drag starts.
    public Action<DragResult>? Ended;

    /// <summary>The node's behaviour, created on first use. A drop target on a mounted node starts receiving at once.</summary>
    public static DragDropBehavior Of(Node node)
    {
        Interaction interaction = node.Interaction;
        if (interaction.Behavior is DragDropBehavior existing)
            return existing;
        if (interaction.Behavior is not null)
            throw new InvalidOperationException("The node already has another behaviour.");
        var behavior = new DragDropBehavior(node);
        interaction.Behavior = behavior;
        return behavior;
    }

    /// <summary>Marks the node a drop target; registers the window if the node is already on screen.</summary>
    public DragDropBehavior MakeDropTarget()
    {
        if (!IsDropTarget)
        {
            IsDropTarget = true;
            if (_node.IsMounted && _node.Host is { } host)
                Mounted(_node, host);
        }

        return this;
    }

    /// <summary>Whether a drag offering these formats can be dropped here.</summary>
    public bool AcceptsFormats(DragData data)
    {
        DataFormat[] accepts = Accepts;
        if (accepts.Length == 0)
            return data.Formats.Length > 0;
        foreach (DataFormat format in accepts)
        {
            if (data.Contains(format))
                return true;
        }

        return false;
    }

    private static readonly SendOrPostCallback s_registerLater = static state => ((DragDropBehavior)state!).RegisterIfMounted();

    public override void Mounted(Node node, WindowHost host)
    {
        _host = host;
        if (!IsDropTarget && Start is null)
            return;
        if (host.WindowIfCreated is null)
        {
            // A popup mounts its tree before it has a surface: register once the surface exists, which is before the
            // event loop can deliver a drag to it.
            UIDispatcher.Current?.Context.Post(s_registerLater, this);
            return;
        }

        Register(host);
    }

    private void RegisterIfMounted()
    {
        if (_host is { IsClosed: false, WindowIfCreated: not null } host && _node.IsMounted && _node.Host == host)
            Register(host);
    }

    /// <summary>Registers the window as a drop target, or readies the system's drag gesture, as the node needs.</summary>
    private void Register(WindowHost host)
    {
        if (IsDropTarget)
        {
            DropRouter.For(host);
            RegisterFormats();
        }

        if (Start is not null)
            DragGesture.For(host);
    }

    /// <summary>Tells the platform the formats this target accepts, for systems that deliver drags by registered type.</summary>
    public void RegisterFormats()
    {
        if (Accepts.Length > 0 && _host is { IsClosed: false } host && host.WindowIfCreated is IPlatformDropTarget platform)
            platform.AddDropFormats(Accepts);
    }

    public override void Unmounted(Node node)
    {
        _armed = false;
        if (IsDropTarget && _host is { } host)
            DropRouter.Find(host)?.OnTargetUnmounted(node);
        if (node.InteractionState is { } interaction)
            interaction.IsDragOver = false; // Here rather than in Node.Unmount, so that applications without drag and drop do not carry it.
        _host = null;
    }

    // ---- IPointerTracker: the threshold of a drag source, attached as the node's tracker by .DragSource(...) ----
    //
    // A drag source ends its press differently from .Draggable(...): past the threshold the system's drag loop takes
    // the pointer and the release never reaches the window, so the source cancels the press itself (BeginDrag) instead
    // of reporting a drag from PointerReleased. A release before the threshold is an ordinary click.

    void IPointerTracker.PointerPressed(in PointerEvent pointerEvent)
    {
        _touch = TouchScroll.Pans(pointerEvent.PointerType);
        _pressedTicks = _host?.InputNow ?? 0;
        Press?.PointerPressed(pointerEvent);
        ((IPointerTracker)this).PointerPressed(pointerEvent.Position);
    }

    // A finger (or a pen's tip) on a drag source inside a scroller pans the scroller, unless it was first held still for the system's
    // long-press time: then it lifts the item, as a held finger does in WinUI's lists. Where the system lifts items with a
    // gesture of its own (iOS, Android), that gesture decides.
    bool IPointerTracker.ClaimsPan(PointerType pointer, Point moved) => _touch && IsHeld;

    bool IPointerTracker.LiftsOnHold => _touch && IsHeld;

    private bool InScroller()
    {
        for (Node? node = _node.Parent; node is not null; node = node.Parent)
        {
            if (node is Scroller)
                return true;
        }

        return false;
    }

    private bool IsHeld =>
        _armed && _host is { } host && DragGesture.Find(host) is not { IsEnabled: true } &&
        host.InputNow - _pressedTicks >= host.SystemAppearance.LongPressOrDefault * TimeSpan.TicksPerMillisecond;

    void IPointerTracker.PointerPressed(Point position)
    {
        _pressedAt = position;
        // A tracker replaced by another behaviour (.Draggable) is no longer called; one still attached starts drags.
        _armed = Start is not null && !DragSession.InProgressOn(_host) && _node.IsEffectivelyEnabled;
    }

    void IPointerTracker.PointerMoved(Point position)
    {
        if (!_armed || _host is not { } host || host.Window is not IPlatformDragDrop platform || DragGesture.Find(host) is { IsEnabled: true })
            return;
        if (_touch && !IsHeld && InScroller())
            return; // The scroller around decides at its slop; it pans, or leaves the finger to nothing.
        float dx = position.X - _pressedAt.X;
        float dy = position.Y - _pressedAt.Y;
        float threshold = platform.DragThreshold;
        if (dx * dx + dy * dy < threshold * threshold)
            return;
        _armed = false;
        BeginDrag(host, platform, position);
    }

    bool IPointerTracker.PointerReleased(Point position)
    {
        _armed = false;
        return Press?.PointerReleased(position) ?? false;
    }

    void IPointerTracker.PointerCancelled()
    {
        _armed = false;
        Press?.PointerCancelled();
    }

    /// <summary>The system recognised its drag gesture during this node's press: starts the drag as the threshold would.</summary>
    internal void StartFromGesture(Point position)
    {
        if (!_armed || _host is not { } host || host.Window is not IPlatformDragDrop platform)
            return;
        _armed = false;
        BeginDrag(host, platform, position);
    }

    private void BeginDrag(WindowHost host, IPlatformDragDrop platform, Point position)
    {
        DragContent? content;
        Scope.Activation activation = BuildScope is null ? Scope.EnterNone() : BuildScope.Enter();
        try
        {
            content = Start!();
        }
        finally
        {
            Scope.Exit(activation);
        }

        if (content is null || host.IsClosed || !_node.IsMounted)
            return;

        var session = new DragSession(content, BuildScope, Ended, host);
        DragImage image = content.NoImage ? default : DragImageRenderer.Render(content.Image ?? _node, host, _pressedAt);

        // The press ends here, on the core's side: no click follows, whatever the pointer does next.
        host.OnPointer(new PointerEvent(PointerEventKind.Cancel, position, PointerButton.None));
        if (host.IsClosed)
            return;
        DragSession.Begin(session);
        try
        {
            platform.BeginDrag(session, image);
        }
        catch
        {
            DragSession.End(session);
            throw;
        }
    }
}

/// <summary>
/// The system's own gesture for starting drags in one window, where it has one (<see cref="IPlatformDragDrop.EnableDragGesture"/>):
/// readied when the window's first drag source mounts; when the system recognises it, the drag source pressed starts its
/// drag.
/// </summary>
internal sealed class DragGesture : WindowExtension
{
    private static readonly WindowExtensionSlot<DragGesture> s_slot = new();

    private readonly WindowHost _host;

    private DragGesture(WindowHost host)
    {
        _host = host;
    }

    /// <summary>Whether the platform starts this window's drags with its own gesture, not past the drag threshold.</summary>
    public bool IsEnabled { get; private set; }

    /// <summary>The window's gesture, if a drag source has mounted in it.</summary>
    public static DragGesture? Find(WindowHost host) => host.GetExtension(s_slot);

    /// <summary>The window's gesture, readied with the platform on first use.</summary>
    public static void For(WindowHost host)
    {
        if (Find(host) is not null || host.IsClosed || host.WindowIfCreated is not IPlatformDragDrop platform)
            return;
        var gesture = new DragGesture(host);
        host.SetExtension(s_slot, gesture);
        gesture.IsEnabled = platform.EnableDragGesture(gesture.Recognised);
    }

    private void Recognised(Point position)
    {
        if (!_host.IsClosed && _host.PressTracker(out Node? owner) is DragDropBehavior behavior)
            _host.RunAsHandler(owner!, () => behavior.StartFromGesture(position));
    }
}

/// <summary>
/// One window's drop targets: routes the platform's drag events to them by hit testing, as pointer events are
/// routed, and keeps the state of the drag that is over the window. Created when the window's first drop target
/// mounts, which is when the window is registered with the system.
/// </summary>
/// <remarks>
/// <para>
/// <b>The target</b> is the nearest node at or above the deepest node under the pointer that is a drop target,
/// accepts one of the drag's formats and shares an effect with the source, and has not refused the drag. Disabled
/// nodes and everything inside them are skipped. When the pointer reaches another such node, that node's enter handler
/// runs first and may refuse (set the effect to none): the drag then goes on to the next node above, and the refusing
/// node stays refused while the pointer remains inside it. Once a node accepts, the old target gets its leave handler
/// (after the new target's enter, as in browsers). Moves within the target call its over handler.
/// </para>
/// <para>
/// The target shows its <c>DragOver</c> style from enter until leave or drop. Removing it from the tree while the drag
/// is over it calls its leave handler. Steady moves allocate nothing.
/// </para>
/// </remarks>
internal sealed class DropRouter : WindowExtension, IDropEvents
{
    private static readonly WindowExtensionSlot<DropRouter> s_slot = new();
    private static readonly SendOrPostCallback s_dropFinished = static state => ((DropCompletion)state!).Finish();

    private readonly WindowHost _host;
    private readonly DropEventArgs _args;
    private readonly List<Node> _refused = [];
    private DragData? _data;
    private Node? _target;
    private DragDropBehavior? _targetBehavior;

    private DropRouter(WindowHost host)
    {
        _host = host;
        _args = new DropEventArgs(host);
    }

    /// <summary>The window's router, if it has one.</summary>
    public static DropRouter? Find(WindowHost host) => host.GetExtension(s_slot);

    /// <summary>The window's router, created and registered with the platform on first use; null where the platform has no drag and drop.</summary>
    public static DropRouter? For(WindowHost host)
    {
        if (Find(host) is { } existing)
            return existing;
        if (host.IsClosed || host.WindowIfCreated is not IPlatformDropTarget platform)
            return null;
        var router = new DropRouter(host);
        host.SetExtension(s_slot, router);
        platform.EnableDrop(router);
        return router;
    }

    /// <summary>The node that is the drop target now, for tests.</summary>
    internal Node? Target => _target;

    public override void OnClosed()
    {
        _target = null;
        _targetBehavior = null;
        _refused.Clear();
        ReleaseData();
    }

    // ---- IDropEvents ----

    public DragEffects DragEnter(IPlatformDragData data, Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(data);
        using WindowHost.HandlingScope handling = _host.Handle();
        // A drag that entered without leaving (a platform that missed a leave) starts over.
        LeaveTarget();
        ReleaseData();
        _refused.Clear();
        _data = new DragData(data);
        return Update(position, allowed, modifiers);
    }

    public DragEffects DragOver(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        using WindowHost.HandlingScope handling = _host.Handle();
        return _data is null ? DragEffects.None : Update(position, allowed, modifiers);
    }

    public void DragLeave()
    {
        using WindowHost.HandlingScope handling = _host.Handle();
        try
        {
            LeaveTarget();
        }
        finally
        {
            _refused.Clear();
            ReleaseData();
        }
    }

    public DragEffects Drop(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        if (_data is not { } data)
            return DragEffects.None;
        using WindowHost.HandlingScope handling = _host.Handle();
        DragEffects effect;
        try
        {
            effect = Update(position, allowed, modifiers);
        }
        catch
        {
            DragLeave();
            throw;
        }

        Node? target = _target;
        DragDropBehavior? behavior = _targetBehavior;
        _data = null;
        _refused.Clear();
        if (target is null || behavior is null || effect == DragEffects.None)
        {
            LeaveTarget(callHandler: true);
            data.Release();
            return DragEffects.None;
        }

        // The drop ends the hover without a leave.
        LeaveTarget(callHandler: false);
        data.AllowReading();
        DragEffects possible = allowed & behavior.Effects;
        var args = new DropEventArgs(_host);
        args.Reset(target, data, position, possible, modifiers, effect);
        bool pending = false;
        try
        {
            _host.ObserveDrop(target, position);
            if (behavior.DropAsync is { } handler)
            {
                Scope? scope = behavior.BuildScope;
                CancellationToken stopping = UIDispatcher.Current?.Stopping ?? default;
                CancellationToken token = scope?.CancellationToken ?? default;
                Task task = AsyncInvoke.Start(scope, _ => handler(args), token);
                var completion = new DropCompletion(task, data, token);
                if (task.IsCompleted)
                    completion.Finish();
                else
                {
                    // A read can outlive the target and even the window. Only the end of the event
                    // loop can prevent the handler from resuming and releasing the native data.
                    completion.ReleaseOnShutdown(stopping);
                    UIDispatcher.WhenDone(task, scope, s_dropFinished, completion);
                    pending = true;
                }
            }
            else if (behavior.Drop is { } drop)
            {
                Scope.Activation activation = behavior.BuildScope is { } scope ? scope.Enter() : Scope.EnterNone();
                try
                {
                    drop(args);
                }
                finally
                {
                    Scope.Exit(activation);
                }
            }
        }
        finally
        {
            if (!pending)
                data.Release();
        }

        return Mask(args.Effect, possible);
    }

    // ---- Routing ----

    private DragEffects Update(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        DragData data = _data!;
        Node? hit = _host.HitTest(position);
        PruneRefused(hit);

        Node? topDisabled = null;
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled)
                topDisabled = node;
        }

        bool skipping = topDisabled is not null;
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (!skipping && node.InteractionState?.Behavior is DragDropBehavior { IsDropTarget: true } behavior && !IsRefused(node) &&
                behavior.AcceptsFormats(data))
            {
                DragEffects possible = allowed & behavior.Effects;
                if (possible != DragEffects.None)
                {
                    if (node == _target)
                    {
                        _args.Reset(node, data, position, possible, modifiers, Choose(possible, data.IsLocal));
                        Invoke(behavior, behavior.Over, _args);
                        return Mask(_args.Effect, possible);
                    }

                    // The new target is asked first, as browsers do: one that refuses must not make the current one
                    // leave and enter again.
                    _args.Reset(node, data, position, possible, modifiers, Choose(possible, data.IsLocal));
                    Invoke(behavior, behavior.Enter, _args);
                    DragEffects effect = Mask(_args.Effect, possible);
                    if (effect != DragEffects.None && node.IsMounted && node.Host == _host)
                    {
                        LeaveTarget();
                        _target = node;
                        _targetBehavior = behavior;
                        SetDragOver(node, true);
                        return effect;
                    }

                    _refused.Add(node);
                }
            }

            if (node == topDisabled)
                skipping = false;
        }

        LeaveTarget();
        return DragEffects.None;
    }

    private static void Invoke(DragDropBehavior behavior, Action<DropEventArgs>? handler, DropEventArgs args)
    {
        if (handler is null)
            return;
        Scope.Activation activation = behavior.BuildScope is { } scope ? scope.Enter() : Scope.EnterNone();
        try
        {
            handler(args);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private void LeaveTarget(bool callHandler = true)
    {
        if (_target is not { } target)
            return;
        DragDropBehavior behavior = _targetBehavior!;
        _target = null;
        _targetBehavior = null;
        SetDragOver(target, false);
        if (callHandler && behavior.Leave is { } leave)
        {
            Scope.Activation activation = behavior.BuildScope is { } scope ? scope.Enter() : Scope.EnterNone();
            try
            {
                leave();
            }
            finally
            {
                Scope.Exit(activation);
            }
        }
    }

    /// <summary>A drop target is leaving the tree.</summary>
    public void OnTargetUnmounted(Node node)
    {
        _refused.Remove(node);
        if (node == _target)
            LeaveTarget();
    }

    private static void SetDragOver(Node node, bool value)
    {
        if (node.InteractionState is not { } interaction || interaction.IsDragOver == value)
            return;
        interaction.IsDragOver = value;
        // Repaints the node if it has a drag-over style, and the nodes that show its state (.InteractionStateFrom).
        interaction.OnStateChanged(node, interaction.DragOver);
    }

    private bool IsRefused(Node node)
    {
        for (int i = 0; i < _refused.Count; i++)
        {
            if (_refused[i] == node)
                return true;
        }

        return false;
    }

    /// <summary>Forgets refusals by nodes the pointer is no longer inside.</summary>
    private void PruneRefused(Node? hit)
    {
        for (int i = _refused.Count - 1; i >= 0; i--)
        {
            if (!_refused[i].IsAncestorOrSelf(hit))
                _refused.RemoveAt(i);
        }
    }

    private void ReleaseData()
    {
        DragData? data = _data;
        _data = null;
        data?.Release();
    }

    /// <summary>
    /// The framework's choice of effect among those possible: move first for a drag within the application (the usual
    /// meaning of rearranging), copy first for one from elsewhere (dropping a file into an application does not take
    /// it away from where it was), then the other, then link.
    /// </summary>
    internal static DragEffects Choose(DragEffects possible, bool local)
    {
        DragEffects first = local ? DragEffects.Move : DragEffects.Copy;
        DragEffects second = local ? DragEffects.Copy : DragEffects.Move;
        if ((possible & first) != 0)
            return first;
        if ((possible & second) != 0)
            return second;
        return possible & DragEffects.Link;
    }

    /// <summary>One effect out of what a handler set: itself if it is a single possible effect, else the framework's choice among those it named.</summary>
    private static DragEffects Mask(DragEffects chosen, DragEffects possible)
    {
        DragEffects masked = chosen & possible;
        return masked is DragEffects.Copy or DragEffects.Move or DragEffects.Link or DragEffects.None ? masked : Choose(masked, false);
    }

    /// <summary>Releases a drop's data, and reports a failure, once an asynchronous drop handler has finished.</summary>
    private sealed class DropCompletion(Task task, DragData data, CancellationToken token)
    {
        private CancellationTokenRegistration _disposal;

        public void ReleaseOnShutdown(CancellationToken stopping) =>
            _disposal = stopping.UnsafeRegister(static d => ((DragData)d!).Release(), data);

        public void Finish()
        {
            _disposal.Dispose();
            data.Release();
            if (AsyncErrors.FailureOf(task, token) is { } failure)
                AsyncErrors.Report(failure);
        }
    }
}

/// <summary>
/// A drag this application started: the source's content, its lazily read values, and the result callback. A drop
/// within the application reads from it directly.
/// </summary>
internal sealed class DragSession : IPlatformDragSource
{
    private readonly DragContent _content;
    private readonly Scope? _scope;
    private readonly Action<DragResult>? _ended;
    private readonly object?[] _values;
    private readonly bool[] _read;
    private bool _done;

    public DragSession(DragContent content, Scope? scope, Action<DragResult>? ended, WindowHost? host = null)
    {
        Host = host;
        _content = content;
        _scope = scope;
        _ended = ended;
        ReadOnlySpan<DataFormat> custom = content.CustomFormats;
        int count = custom.Length + (content.Files is null ? 0 : 1) + (content.Url is null ? 0 : 1) + (content.Text is null ? 0 : 1);
        var formats = new DataFormat[count];
        int n = 0;
        foreach (DataFormat format in custom)
            formats[n++] = format;
        if (content.Files is not null)
            formats[n++] = DataFormat.Files;
        if (content.Url is not null)
            formats[n++] = DataFormat.Url;
        if (content.Text is not null)
            formats[n++] = DataFormat.Text;
        Formats = formats;
        _values = new object?[custom.Length];
        _read = new bool[custom.Length];
        AllowedEffects = content.AllowedEffects;
    }

    private static List<DragSession>? s_active; // The drags in progress: a system allows one at a time, so one per platform.

    /// <summary>A drag starts.</summary>
    internal static void Begin(DragSession session)
    {
        List<DragSession> active = s_active ??= [];
        active.RemoveAll(static s => s.Host is not { IsClosed: false }); // A drag whose window closed is over.
        active.Add(session);
    }

    /// <summary>A drag ended, or did not start.</summary>
    internal static void End(DragSession session) => s_active?.Remove(session);

    /// <summary>
    /// Whether a drag is in progress, whose window is still open, on the platform of <paramref name="window"/> (on any,
    /// without one). A drag whose window closed no longer blocks a new one, nor does a drag on another platform (a
    /// second platform's user).
    /// </summary>
    internal static bool InProgressOn(WindowHost? window)
    {
        if (s_active is not { } active)
            return false;
        foreach (DragSession session in active)
        {
            if (session.Host is { IsClosed: false } host && (window is null || ReferenceEquals(host.Platform, window.Platform)))
                return true;
        }

        return false;
    }

    /// <summary>The window the drag started in.</summary>
    internal WindowHost? Host { get; }

    /// <summary>How many times a custom value was serialised, for tests that check drops within the application never do.</summary>
    internal int Serializations { get; private set; }

    public DataFormat[] Formats { get; }

    public DragEffects AllowedEffects { get; }

    public bool IsExportable(DataFormat format) => format.Kind switch
    {
        DataFormatKind.Text => _content.Text is not null,
        DataFormatKind.Url => _content.Url is not null,
        DataFormatKind.Files => _content.Files is not null,
        _ => _content.IndexOf(format) is int i && i >= 0 && _content.SerializerAt(i) is not null,
    };

    /// <summary>For a target in another process: strings, paths, or serialised bytes. Never throws.</summary>
    public object? Provide(DataFormat format)
    {
        try
        {
            if (format.Kind != DataFormatKind.Custom)
                return Standard(format, paths: true);
            int index = _content.IndexOf(format);
            if (index < 0 || _content.SerializerAt(index) is not { } serialize || Value(format) is not { } value)
                return null;
            Serializations++;
            return Run(serialize, value);
        }
        catch (Exception e)
        {
            AsyncErrors.Report(e);
            return null;
        }
    }

    /// <summary>For a target in this process: strings, <see cref="StorageItem"/>s, or a custom format's bytes, read without the platform.</summary>
    public object? Read(DataFormat format)
    {
        if (format.Kind != DataFormatKind.Custom)
            return Standard(format, paths: false);
        int index = _content.IndexOf(format);
        if (index < 0 || _content.SerializerAt(index) is not { } serialize || Value(format) is not { } value)
            return null;
        Serializations++;
        return Run(serialize, value);
    }

    /// <summary>The application's object for a custom format, provided once per drag.</summary>
    public object? Value(DataFormat format)
    {
        int index = _content.IndexOf(format);
        if (index < 0)
            return null;
        if (!_read[index])
        {
            _values[index] = Run(_content.ValueAt(index));
            _read[index] = true;
        }

        return _values[index];
    }

    public void Ended(DragEffects effect)
    {
        if (_done)
            return;
        _done = true;
        End(this);
        if (_ended is not { } ended || _scope is { IsDisposed: true })
            return;
        Scope.Activation activation = _scope is null ? Scope.EnterNone() : _scope.Enter();
        try
        {
            ended(new DragResult(effect));
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private object? Standard(DataFormat format, bool paths)
    {
        switch (format.Kind)
        {
            case DataFormatKind.Text:
                return _content.Text is { } text ? Run(text) : null;
            case DataFormatKind.Url:
                return _content.Url is { } url ? Run(url) : null;
            case DataFormatKind.Files:
            {
                if (_content.Files is not { } files || Run(files) is not { } list)
                    return null;
                if (paths)
                    return list;
                var items = new StorageItem[list.Length];
                for (int i = 0; i < list.Length; i++)
                    items[i] = StorageItem.FromPath(list[i]);
                return items;
            }
            default:
                return null;
        }
    }

    private T Run<T>(Func<T> provider)
    {
        Scope.Activation activation = _scope is null ? Scope.EnterNone() : _scope.Enter();
        try
        {
            return provider();
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private byte[] Run(Func<object, byte[]> serialize, object value)
    {
        Scope.Activation activation = _scope is null ? Scope.EnterNone() : _scope.Enter();
        try
        {
            return serialize(value);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }
}

/// <summary>Renders a mounted node and its subtree offscreen, for the picture that follows the pointer during a drag.</summary>
internal static class DragImageRenderer
{
    /// <summary>The largest side of a drag image, in device pixels; larger nodes are cut off at their bottom and end.</summary>
    internal const int MaxSide = 1024;

    /// <summary>
    /// Paints <paramref name="node"/> as it looks now, with what it inherits from its ancestors (theme, foreground,
    /// disabled), onto a transparent target of its size at the window's scale, and reads the pixels back.
    /// </summary>
    /// <param name="node">A node mounted in <paramref name="host"/>.</param>
    /// <param name="host">The window.</param>
    /// <param name="pointer">Where the press was, in logical window coordinates: the image's hotspot.</param>
    public static DragImage Render(Node node, WindowHost host, Point pointer)
    {
        if (!SceneRendering.IsSupported || node.Host != host || host.UsesPaintSink || host.Atlas is not { } atlas || host.IsClosed)
            return default;
        float scale = host.Scale;
        IRenderer renderer = host.Window.Renderer;
        int limit = Math.Min(MaxSide, renderer.MaxTextureSize);
        int width = Math.Min(limit, (int)MathF.Ceiling(node.Size.Width * scale));
        int height = Math.Min(limit, (int)MathF.Ceiling(node.Size.Height * scale));
        if (width <= 0 || height <= 0)
            return default;

        var scene = new Scene();
        scene.Clear();
        var target = new ScenePaintTarget(atlas, host.Images, renderer);
        var context = new PaintContext(target);
        context.SetReducesTransparency(host.ReducesTransparency);
        PaintEnvironment environment = host.PaintEnvironment;
        PaintEnvironment.Saved saved = environment.Save();
        try
        {
            Inherit(node, environment, host.Theme, host.ReducesTransparency);
            target.PaintDetached(context, node, scene, host.Scene, scale);
        }
        finally
        {
            environment.Restore(saved);
        }

        scene.Finish();
        byte[] pixels = new byte[width * height * 4];
        renderer.RenderToPixels(scene, new PixelSize(width, height), Color.Transparent, pixels);
        return new DragImage(pixels, new PixelSize(width, height), scale, PointerTracking.ToLocal(node, pointer));
    }

    /// <summary>Sets up what the node inherits: the window's theme, then each ancestor's override, foreground and disabled state.</summary>
    private static void Inherit(Node node, PaintEnvironment environment, Theme theme, bool reducesTransparency)
    {
        environment.Reset(theme, reducesTransparency);
        int depth = 0;
        for (Node? n = node.Parent; n is not null; n = n.Parent)
            depth++;
        if (depth == 0)
            return;
        var ancestors = new Node[depth];
        int i = depth;
        for (Node? n = node.Parent; n is not null; n = n.Parent)
            ancestors[--i] = n;
        foreach (Node ancestor in ancestors)
        {
            if (!ancestor.IsEnabled)
                environment.DisabledDepth++;
            if (ancestor.StyleDataOrNull is not { } style)
                continue;
            if (style.HasThemeOverride)
                environment.Theme = style.ThemeFor(environment.Theme);
            if (style.Current.HasForeground)
            {
                environment.Foreground = style.Current.Foreground;
                environment.HasForeground = true;
            }
        }
    }
}
