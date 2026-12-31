using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Fuju.Accessibility.AccessKit;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Graphics;

namespace Fuju.Accessibility;

/// <summary>
/// A window's semantic tree: the elements assistive technologies see, derived from the node tree and kept current
/// while an assistive technology is attached. One per window; the window's popups are part of it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Which nodes are elements.</b> A node is exposed if it is a control (it is clickable, has a behaviour that
/// implements <see cref="ISemanticBehaviour"/>, or is explicitly focusable), if its type is (text, a scroll
/// container, a list, a text field, an image, a separator, a progress bar, a popup), or if the application set
/// accessibility data on it. Other nodes are transparent: their exposed descendants are children of the nearest
/// exposed ancestor. Inside an element that takes its name from its content (<see cref="FoldsContent"/>), text and
/// images are folded into the name and not exposed. Hidden and exiting nodes, and nodes marked
/// <c>.AccessibilityHidden()</c>, are left out with their subtrees. An image or icon is decoration unless the
/// application describes it (a name, a role, a describer): decoration is left out too, never sent as an element flagged
/// hidden. An element stays in the tree with <see cref="AccessibleElement.IsHidden"/> set only when a describer asks for
/// it (<see cref="SemanticsBuilder.Hidden"/>), and the built-in images do so only when the application gave one a role or
/// a describer but no name. A popup's content is the child of its
/// <see cref="PopupNode"/>, which places it where the popup's surface is.
/// </para>
/// <para>
/// <b>Lazy.</b> Nothing exists until <see cref="Activate"/>, which an assistive technology's first question
/// triggers: until then the hooks in the nodes find <see cref="WindowHost.ActiveSemantics"/> null and return.
/// </para>
/// <para>
/// <b>Incremental.</b> Each element is described by a tracked computation, so state its describers read (a
/// checkbox's value, a scroll offset) marks it like any binding. Changes the computations cannot see come through
/// hooks that use the framework's own invalidation: children added, removed, shown or hidden; text changed; a
/// node laid out (its size, and its children's places); a paint-time transform painted; focus moved; a popup
/// opened, placed or closed. Each hook marks the nearest element and queues it; <see cref="AfterFrame"/> looks at
/// the queued elements once per frame and sends only those that differ. A frame in which nothing was marked costs
/// one check and allocates nothing.
/// </para>
/// </remarks>
internal sealed unsafe class SemanticTree : AccessibilityTree, IDisposable
{
    private const string SwitchName = "Fuju.Accessibility.IsSupported";

    private readonly WindowHost _host;
    private readonly Dictionary<ulong, SemanticRecord> _records = [];
    private readonly List<SemanticRecord> _queue = [];
    private readonly List<SemanticRecord> _pending = [];
    private readonly Stack<List<Node>> _nodeLists = new();
    private readonly Stack<List<SemanticRecord>> _recordLists = new();
    private readonly Stack<List<ulong>> _keyLists = new();
    private readonly SemanticsBuilder _builder = new();
    private readonly Dictionary<Node, AffineTransform> _transformed = [];
    private IPlatformAccessibility? _platform;
    private SemanticRecord? _root;
    private GCHandle _handle;
    private ulong _nextId;
    private ulong _sentFocus;
    private float _scale = 1;
    private bool _active;
    private bool _attached;
    private bool _disposed;
    private bool _sendAll;
    private bool _focusChanged;
    private bool _flushing;
    private bool _activationPosted;
    private SemanticRecord? _announcer;
    private readonly List<SemanticRecord> _related = []; // Elements with relations, sent again when any element goes.

    private SemanticTree(WindowHost host)
    {
        _host = host;
    }

    /// <summary>
    /// Whether applications keep accessibility: the feature switch <c>Fuju.Accessibility.IsSupported</c>, true unless
    /// an application turns it off (<c>&lt;FujuAccessibility&gt;false&lt;/FujuAccessibility&gt;</c>), in which case
    /// trimming removes the semantic tree, the AccessKit bindings and the platforms' adapters.
    /// </summary>
    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => !AppContext.TryGetSwitch(SwitchName, out bool enabled) || enabled;

    /// <summary>Connects a top-level window's tree to its platform window; null where the platform has no accessibility.</summary>
    internal static SemanticTree? Connect(WindowHost host, IPlatformWindow window)
    {
        var tree = new SemanticTree(host);
        IPlatformAccessibility? platform = window.ConnectAccessibility(tree);
        if (platform is null)
            return null;
        tree._platform = platform;
        return tree;
    }

    /// <inheritdoc/>
    public override bool IsActive => _active;

    /// <summary>The window element, while active.</summary>
    internal SemanticRecord? Root => _root;

    /// <summary>How many elements exist, for tests.</summary>
    internal int Count => _records.Count;

    /// <summary>How many flushes sent something, for tests.</summary>
    internal int Updates { get; private set; }

    /// <summary>What the last update sent, for tests: the elements written (all of them for a full update).</summary>
    internal int LastUpdateSize { get; private set; }

    /// <inheritdoc/>
    public override float CoordinateScale
    {
        get => _scale;
        set
        {
            if (value == _scale || !(value > 0))
                return;
            _scale = value;
            if (_root is not null)
                MarkPending(_root);
            SendSoon();
        }
    }

    /// <inheritdoc/>
    public override nint AccessKitUserData
    {
        get
        {
            if (!_handle.IsAllocated)
                _handle = GCHandle.Alloc(this);
            return GCHandle.ToIntPtr(_handle);
        }
    }

    // ---- Activation ----

    /// <inheritdoc/>
    public override void Activate()
    {
        if (_active || _disposed || _host.Root is not { } root)
            return;
        _active = true;
        ShareWith(_host, this);
        _ = root;
        _root = CreateRecord(null, null, SemanticRecordKind.Window);
        Build(_root);
        _sendAll = true;
        _focusChanged = true;
    }

    /// <inheritdoc/>
    public override void RequestActivation()
    {
        if (_activationPosted)
            return;
        _activationPosted = true;
        _host.Platform.Post(() =>
        {
            _activationPosted = false;
            if (_disposed || _active)
                return;
            Activate();
            _platform?.TreeChanged();
        });
    }

    /// <inheritdoc/>
    public override bool HasAssistiveTechnology => _attached;

    /// <inheritdoc/>
    /// <remarks>Posted, also from the UI thread: the application's state must not change inside the system's question.</remarks>
    public override void AssistiveTechnologyAttached() => _host.Platform.Post(() =>
    {
        if (!_disposed)
            SetAttached(true);
    });

    private void SetAttached(bool attached)
    {
        if (attached == _attached)
            return;
        _attached = attached;
        _host.OnAssistiveTechnologyChanged(attached);
    }

    /// <inheritdoc/>
    public override void Deactivate() => _host.Platform.Post(DeactivateNow);

    private void DeactivateNow()
    {
        SetAttached(false);
        if (!_active || _disposed)
            return;
        ShareWith(_host, null);
        foreach (SemanticRecord record in _records.Values)
            Release(record);
        _records.Clear();
        _queue.Clear();
        _pending.Clear();
        _transformed.Clear();
        _root = null;
        _announcer = null;
        _active = false;
        _sendAll = false;
    }

    /// <summary>Points a host and its open popups at the active tree, or at nothing.</summary>
    private static void ShareWith(WindowHost host, SemanticTree? tree)
    {
        host.ActiveSemantics = tree;
        foreach (WindowHost popup in host.OpenPopupHosts)
            ShareWith(popup, tree);
    }

    /// <summary>The window closed: drops everything and disconnects the platform.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        ShareWith(_host, null);
        SetAttached(false);
        _disposed = true;
        _active = false;
        foreach (SemanticRecord record in _records.Values)
            Release(record);
        _records.Clear();
        _queue.Clear();
        _pending.Clear();
        _root = null;
        IPlatformAccessibility? platform = _platform;
        _platform = null;
        platform?.Dispose();
        if (_handle.IsAllocated)
            _handle.Free();
    }

    // ---- Hooks: called by nodes and hosts, only while active ----

    /// <summary>Children of <paramref name="node"/> were added, removed or moved.</summary>
    internal void OnChildrenChanged(Node node) => Mark(Element(node), SemanticDirt.Children);

    /// <summary><paramref name="node"/> was shown or hidden, or its accessibility data changed whether it is exposed.</summary>
    internal void OnPresenceChanged(Node node)
    {
        if (SemanticParent(node) is { } parent)
            Mark(Element(parent), SemanticDirt.Children);
        // A control that becomes an element, or stops being one, takes its test identifier from its stand-in or gives it back.
        OnPropertiesChangedIfElement(node.SemanticStandIn);
    }

    /// <summary>Something <paramref name="node"/>'s own element reports changed; nothing if it has none.</summary>
    internal void OnPropertiesChangedIfElement(Node? node)
    {
        if (node is not null)
            Mark(Find(node), SemanticDirt.Properties);
    }

    /// <summary>The enabled state of <paramref name="node"/> changed: every element inside it is described again.</summary>
    internal void OnEnabledChanged(Node node)
    {
        if (node.SemanticRecord is { } own)
        {
            MarkSubtree(own, SemanticDirt.Properties);
            return;
        }

        if (Element(node) is not { } element)
            return;
        // The elements below the node are children of the nearest element above it.
        for (int i = 0; i < element.ChildCount; i++)
        {
            SemanticRecord child = element.Children[i];
            if (child.Node is not null && node.IsAncestorOrSelf(child.Node))
                MarkSubtree(child, SemanticDirt.Properties);
        }
    }

    /// <summary>The language stated for the text of <paramref name="node"/>'s subtree may have changed: every element inside it, and the one its text is folded into, is described again.</summary>
    internal void OnLanguageChanged(Node node)
    {
        OnEnabledChanged(node);
        OnPropertiesChanged(node);
    }

    /// <summary>Something <paramref name="node"/> exposes changed that its computation cannot see (text, an image's source).</summary>
    internal void OnPropertiesChanged(Node node) => Mark(Element(node), SemanticDirt.Properties);

    /// <summary>The application said that something <paramref name="node"/> exposes changed (<see cref="Node.InvalidateSemantics"/>): its element and its items.</summary>
    internal void OnInvalidated(Node node)
    {
        OnPropertiesChanged(node);
        if (node.SemanticRecord is { Items: not null })
            OnItemsChanged(node);
    }

    /// <summary><paramref name="node"/>'s items changed: they are listed and described again, and the focus may have moved among them.</summary>
    /// <summary>A node's <see cref="SemanticText"/> changed without a layout: its lines are read again.</summary>
    internal void OnSemanticTextChanged(Node node)
    {
        if (node.SemanticRecord is { } record)
            Mark(record, SemanticDirt.TextRuns | SemanticDirt.Properties);
    }

    internal void OnItemsChanged(Node node)
    {
        if (Find(node) is not { } record)
            return;
        Mark(record, SemanticDirt.Children);
        if (record.Items is { } items)
        {
            foreach (SemanticRecord item in items.Values)
                Mark(item, SemanticDirt.Properties | SemanticDirt.Children);
        }

        if (_host.KeyboardHost.FocusedNode == node)
            _focusChanged = true;
    }

    /// <summary>The application changed <paramref name="node"/>'s accessibility data.</summary>
    internal void OnSemanticsDataChanged(Node node)
    {
        if (node.SemanticRecord is { } record)
            Mark(record, SemanticDirt.Properties | SemanticDirt.Children);
        OnPresenceChanged(node); // The data can make the node exposed, or hide it.
    }

    /// <summary><paramref name="node"/> was laid out: its size and its children's places may have changed.</summary>
    internal void OnMeasured(Node node)
    {
        if (node.SemanticRecord is { } record)
        {
            // Text is laid out again when it, its selection or its scrolling changes: describe it and its lines again.
            SemanticDirt text = HasTextRuns(record) ? SemanticDirt.TextRuns | SemanticDirt.Properties : SemanticDirt.None;
            Mark(record, SemanticDirt.Geometry | SemanticDirt.ChildGeometry | text);
            if (node is ListNode)
            {
                // A list lays out when its source changes: its items' places in the set (read untracked) and the count
                // its container reports (a table's rows) may have changed even when the same items exist.
                MarkChildren(record, SemanticDirt.Properties);
                Mark(record.Parent, SemanticDirt.Properties);
            }

            // Items are placed by the node's layout, which a describer need not read as tracked state.
            if (record.Items is { } items)
            {
                foreach (SemanticRecord item in items.Values)
                    Mark(item, SemanticDirt.Properties);
            }
        }
        else
        {
            Mark(Element(node), SemanticDirt.ChildGeometry);
        }

        if (node == _host.Root && _root is { } window)
            Mark(window, SemanticDirt.Geometry); // The window's size.
    }

    /// <summary>Whether any node is known to paint with a transform, so that painting reports transforms that end.</summary>
    internal bool HasTransformedNodes => _transformed.Count > 0;

    /// <summary>
    /// <paramref name="node"/> painted with its own transform (<paramref name="map"/>, its style's map as shown), or
    /// without one after having had one.
    /// </summary>
    internal void OnTransformPainted(Node node, in AffineTransform map)
    {
        bool identity = map.IsIdentity;
        bool fromNothing = false;
        if (_transformed.TryGetValue(node, out AffineTransform known))
        {
            if (known == map)
                return;
            fromNothing = !known.IsInvertible && map.IsInvertible;
            if (identity)
                _transformed.Remove(node);
            else
                _transformed[node] = map;
        }
        else
        {
            if (identity)
                return;
            _transformed[node] = map;
        }

        if (fromNothing && Element(node) is { } element)
            MarkSubtree(element, SemanticDirt.Geometry); // Everything inside was placed at its origin (UpdateGeometry).
        else if (node.SemanticRecord is { } record)
            Mark(record, SemanticDirt.Geometry);
        else
            Mark(Element(node), SemanticDirt.ChildGeometry);
    }

    /// <summary>Focus moved in the window or one of its popups.</summary>
    internal void OnFocusChanged()
    {
        _focusChanged = true;
        // Promptly, but never before the element is in the tree: outside a frame, send at once if nothing else waits.
        if (!_flushing && _queue.Count == 0 && FocusTarget() is { Sent: true })
            Send();
        else
            SendSoon();
    }

    /// <summary>An overlay (a dialog, the toasts) was shown or removed, or became passive.</summary>
    internal void OnOverlaysChanged()
    {
        if (_root is { } window)
            Mark(window, SemanticDirt.Children);
    }

    /// <summary>The window's title changed.</summary>
    internal void OnTitleChanged() => Mark(_root, SemanticDirt.Properties);

    /// <summary>A popup of <paramref name="node"/> opened or closed.</summary>
    internal void OnPopupChanged(PopupNode node) => Mark(Element(node), SemanticDirt.Children | SemanticDirt.Properties);

    /// <summary>A popup of <paramref name="node"/> moved.</summary>
    internal void OnPopupPlaced(PopupNode node) => Mark(Element(node), SemanticDirt.ChildGeometry);

    /// <summary><paramref name="node"/> is leaving the tree: its element, if any, and its known transform go with it.</summary>
    internal void OnUnmounting(Node node)
    {
        if (node.SemanticRecord is { } record)
            Drop(record);
        if (_transformed.Count > 0)
            _transformed.Remove(node);
    }

    /// <summary>Announces a message through a live region of the window.</summary>
    internal void Announce(string message, LiveRegion urgency)
    {
        if (urgency == LiveRegion.Off)
            urgency = LiveRegion.Polite;
        _platform?.Announced(message, urgency);
        if (!_active || _root is null)
            return;
        // A new element each time, so that the same message is announced again.
        if (_announcer is { } old)
            Drop(old);
        var record = new SemanticRecord(++_nextId, null, SemanticRecordKind.Announcement);
        _records.Add(record.Id, record);
        record.Parent = _root;
        record.Properties.Role = SemanticRole.Status;
        record.Properties.Name = message;
        record.Properties.Language = _host.Language;
        record.Properties.Live = urgency;
        record.Properties.Flags = SemanticFlags.LiveAtomic;
        _announcer = record;
        MarkPending(record);
        Mark(_root, SemanticDirt.Children);
    }

    // ---- Marking ----

    /// <summary>The element a node belongs to: its own, or the nearest above it (through popups to the node that opened them).</summary>
    internal static SemanticRecord? ElementAt(Node? node)
    {
        for (; node is not null; node = SemanticParent(node))
        {
            if (node.SemanticRecord is { Dropped: false } record)
                return record;
        }

        return null;
    }

    /// <summary>The element a node belongs to, or the window's when it is above every element.</summary>
    private SemanticRecord? Element(Node? node) => ElementAt(node) ?? _root;

    /// <summary>A node's parent for the semantic tree: its parent, or for a popup's root the popup node that opened it.</summary>
    private static Node? SemanticParent(Node node)
    {
        if (node.Parent is { } parent)
            return parent;
        WindowHost? host = node.Host;
        return host is not null && host.Root == node && host.IsPopup ? host.PopupNode : null;
    }

    private void Mark(SemanticRecord? record, SemanticDirt dirt)
    {
        if (record is null || record.Dropped || dirt == SemanticDirt.None)
            return;
        record.Dirt |= dirt;
        if (!record.Queued)
        {
            record.Queued = true;
            _queue.Add(record);
        }

        SendSoon();
    }

    private void MarkSubtree(SemanticRecord record, SemanticDirt dirt)
    {
        Mark(record, dirt);
        for (int i = 0; i < record.ChildCount; i++)
            MarkSubtree(record.Children[i], dirt);
    }

    private void MarkPending(SemanticRecord record)
    {
        if (record.Pending || record.Dropped)
            return;
        record.Pending = true;
        _pending.Add(record);
    }

    /// <summary>Makes sure a frame comes, at whose end <see cref="AfterFrame"/> sends.</summary>
    private void SendSoon()
    {
        if (!_flushing)
            _host.RequestSemanticsFrame();
    }

    // ---- Flushing ----

    /// <summary>After a frame of the window or one of its popups: looks at what was marked and sends what differs.</summary>
    internal void AfterFrame()
    {
        if (_queue.Count == 0 && _pending.Count == 0 && !_focusChanged)
            return;
        Flush();
        if (_pending.Count > 0 || _focusChanged || _sendAll)
            Send();
    }

    private void Flush()
    {
        _flushing = true;
        try
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                SemanticRecord record = _queue[i];
                record.Queued = false;
                SemanticDirt dirt = record.Dirt;
                record.Dirt = SemanticDirt.None;
                if (record.Dropped)
                    continue;
                if ((dirt & SemanticDirt.Properties) != 0)
                    Describe(record);
                if ((dirt & SemanticDirt.Children) != 0)
                    UpdateChildren(record);
                if ((dirt & SemanticDirt.Geometry) != 0)
                    UpdateGeometry(record);
                if ((dirt & SemanticDirt.ChildGeometry) != 0)
                    UpdateChildGeometry(record);
                if ((dirt & SemanticDirt.TextRuns) != 0)
                    UpdateTextRuns(record);
            }

            _queue.Clear();
        }
        finally
        {
            _flushing = false;
        }
    }

    private void Send()
    {
        int updates = Updates;
        _platform?.TreeChanged();
        // A platform whose adapter is not active yet (none created, or AccessKit's inactive state) does not take the
        // changes: they are dropped, since the activation sends the whole tree.
        if (Updates == updates)
            Acknowledge();
    }

    /// <inheritdoc/>
    public override int Acknowledge()
    {
        int count = 0;
        foreach (SemanticRecord record in _pending)
        {
            record.Pending = false;
            if (!record.Dropped)
            {
                record.Sent = true;
                count++;
            }
        }

        _pending.Clear();
        _focusChanged = false;
        _sendAll = false;
        return count;
    }

    /// <inheritdoc/>
    public override AccessibleElement? ReadRoot()
    {
        if (!_active)
            Activate();
        return _root is { } root ? AccessibleElement.ReadTree(root) : null;
    }

    /// <inheritdoc/>
    public override ulong FocusedElementId => FocusId;

    /// <summary>The element that has focus: the focused node's in the window or the popup that takes the keyboard, else the window.</summary>
    private SemanticRecord? FocusTarget()
    {
        WindowHost keyboard = _host.KeyboardHost;
        SemanticRecord? focused = ElementAt(keyboard.FocusedNode);
        // The item the focused node says has the focus among its items (a chart's current point).
        if (focused is { Items: { } items, Node: { } node } && node == keyboard.FocusedNode && node.SemanticItems is { FocusedItem: not 0 and var key } &&
            items.TryGetValue(key, out SemanticRecord? item) && !item.Dropped)
            return item;
        return focused ?? _root;
    }

    /// <summary>The identifier of the focused element, as it is to be sent.</summary>
    internal ulong FocusId => FocusTarget()?.Id ?? _root?.Id ?? 0;

    /// <summary>The identifier of the focused element in the last update sent.</summary>
    internal ulong SentFocus => _sentFocus;

    /// <summary>
    /// Collects what is to be sent: every element (<paramref name="full"/>) or those that changed, and marks them sent.
    /// The span is valid until the next call.
    /// </summary>
    internal ReadOnlySpan<SemanticRecord> TakeUpdate(bool full, List<SemanticRecord> into)
    {
        into.Clear();
        if (full)
        {
            foreach (SemanticRecord record in _records.Values)
                into.Add(record);
        }
        else
        {
            foreach (SemanticRecord record in _pending)
            {
                if (!record.Dropped)
                    into.Add(record);
            }
        }

        foreach (SemanticRecord record in _pending)
            record.Pending = false;
        _pending.Clear();
        foreach (SemanticRecord record in into)
            record.Sent = true;
        _sentFocus = FocusId;
        _focusChanged = false;
        _sendAll = false;
        Updates++;
        LastUpdateSize = into.Count;
        return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(into);
    }

    /// <summary>Whether the next update must be the full tree (the first after an activation).</summary>
    internal bool NeedsFullUpdate => _sendAll;

    // ---- Building ----

    private SemanticRecord CreateRecord(Node? node, SemanticRecord? parent, SemanticRecordKind kind, Node? itemOwner = null, ulong itemKey = 0,
        SemanticRecord? itemHost = null)
    {
        var record = new SemanticRecord(++_nextId, node, kind) { Parent = parent, ItemOwner = itemOwner, ItemKey = itemKey, ItemHost = itemHost };
        _records.Add(record.Id, record);
        if (node is not null)
        {
            node.SemanticRecord = record;
            OnPropertiesChangedIfElement(node.SemanticStandIn); // A control that became an element takes its identifier back.

            // An element that relates to a node which only now has an element (or holds one) is sent again, since a
            // relation is written only to an element already sent.
            for (int i = 0; i < _related.Count; i++)
            {
                if (!_related[i].Dropped)
                    MarkPending(_related[i]);
            }
        }

        if ((node ?? itemOwner) is { } described)
        {
            WindowHost host = described.Host ?? _host;
            Scope.Activation activation = host.RootScope.Enter();
            try
            {
                record.Computation = new SemanticComputation(this, record);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        return record;
    }

    /// <summary>Describes a new element and builds everything below it.</summary>
    private void Build(SemanticRecord record)
    {
        Describe(record);
        UpdateGeometry(record);
        UpdateChildren(record);
        UpdateTextRuns(record);
        MarkPending(record);
    }

    /// <summary>Runs the element's describers (tracked, through its computation) and keeps the result if it differs.</summary>
    internal void Describe(SemanticRecord record)
    {
        if (record.Computation is { } computation)
            computation.Run();
        else if (record.Kind == SemanticRecordKind.Window)
            Compute(record);
    }

    /// <summary>The body of an element's computation.</summary>
    internal void Compute(SemanticRecord record)
    {
        if (record.Dropped)
            return;
        SemanticProperties properties = record.Scratch;
        properties.Reset();
        Node? node = record.Node;
        bool namedByContent = false;
        if (record.Kind == SemanticRecordKind.Window)
        {
            properties.Role = SemanticRole.Window;
            properties.Name = _host.Title;
            properties.Language = _host.Language;
        }
        else if (record.Kind == SemanticRecordKind.Item)
        {
            if (record.ItemOwner is not { } owner || owner.SemanticItems is not { } items)
                return;
            _builder.Begin(owner, properties);
            items.Describe(record.ItemKey, _builder);
            if (properties.Name is null && properties.First(SemanticRelation.LabelledBy) is null)
                properties.Name = _builder.FallbackName;
            if (!owner.IsEffectivelyEnabled)
                properties.Flags |= SemanticFlags.Disabled;
            if (properties.Role == SemanticRole.None)
                properties.Role = properties.Name is not null ? SemanticRole.Group : SemanticRole.GenericContainer;
            Rect bounds = items.GetBounds(record.ItemKey);
            if (bounds != record.ItemBounds)
            {
                record.ItemBounds = bounds;
                UpdateGeometry(record);
                for (int i = 0; i < record.ChildCount; i++)
                    UpdateGeometry(record.Children[i]); // Its items are placed relative to it.
            }
        }
        else if (node is not null)
        {
            _builder.Begin(node, properties);
            DescribeNode(node, _builder);
            if (!node.IsEffectivelyEnabled)
                properties.Flags |= SemanticFlags.Disabled;
            if (node.SemanticRoleHint == SemanticRole.Label && properties.Role != SemanticRole.Label)
            {
                // Text given another role (a heading, a cell): its text is its name, not its value.
                properties.Name ??= node.SemanticLabelText;
                properties.Value = null;
            }

            if (properties.Name is null && FoldsContent(properties.Role))
            {
                properties.Name = TextContent(node);
                namedByContent = properties.Name is not null;
            }

            // The live regions ARIA's roles imply, so that their changes are announced on every system.
            if (properties.Live == LiveRegion.Off)
                properties.Live = properties.Role switch
                {
                    SemanticRole.Alert => LiveRegion.Assertive,
                    SemanticRole.Status or SemanticRole.Log => LiveRegion.Polite,
                    _ => LiveRegion.Off,
                };
        }
        else
        {
            return;
        }

        if ((properties.Flags & SemanticFlags.Invalid) != 0 || properties.Current != 0 ||
            properties.SortDirection != 0 || node?.SemanticText is not null)
            properties.Strings = ControlStrings.Current;

        // Null until something states a language, so that an application that never does carries none of the lookup.
        if (properties.Language is null && Typography.TextLanguage.Resolver is { } language && (node ?? record.ItemOwner) is { } speaker)
            properties.Language = (namedByContent ? ContentLanguage(speaker) : null) ?? language(speaker);

        bool folds = FoldsContent(properties.Role);
        if (folds != record.Folds)
        {
            record.Folds = folds;
            Mark(record, SemanticDirt.Children);
        }

        if (!record.Related && HasRelations(properties))
        {
            record.Related = true;
            _related.Add(record);
        }

        if (!properties.SameAs(record.Properties))
        {
            bool sizeOfSet = properties.SizeOfSet != record.Properties.SizeOfSet;
            // A row that moved in a virtualised table (rows added or removed above it): its cells' row index follows it.
            if (properties.Role == SemanticRole.Row && properties.RowIndex != record.Properties.RowIndex)
                MarkChildren(record, SemanticDirt.Properties);
            // The lines of the selection's ends are exposed wherever they are: a selection that moved without a layout
            // (a caret moved into a line out of view) reads the lines again.
            // So does a language that changed, which each line carries.
            if ((properties.SelectionAnchor != record.Properties.SelectionAnchor || properties.SelectionFocus != record.Properties.SelectionFocus ||
                 !Typography.TextLanguage.Same(properties.Language, record.Properties.Language)) &&
                node?.SemanticText is not null)
                Mark(record, SemanticDirt.TextRuns);
            record.Scratch = record.Properties;
            record.Properties = properties;
            MarkPending(record);
            // AccessKit keeps the size of a set on its container: the nearest that is not a generic container.
            for (SemanticRecord? parent = record.Parent; sizeOfSet && parent is not null; parent = parent.Parent)
            {
                MarkPending(parent);
                if (parent.Properties.Role != SemanticRole.GenericContainer)
                    break;
            }
            if (node is Scroller)
                Mark(record, SemanticDirt.ChildGeometry); // A scroll moved the children.
            if (node is ISemanticBehaviour)
                MarkChildren(record, SemanticDirt.Properties); // A field it is the behaviour of may be named as it is.
            if (node is not null)
            {
                // The description of an element described by this one, or whose error message this is, is sent resolved:
                // send it again.
                for (int i = 0; i < _related.Count; i++)
                {
                    SemanticProperties related = _related[i].Properties;
                    if (related.Relates(SemanticRelation.DescribedBy, node) || related.Relates(SemanticRelation.ErrorMessage, node))
                        MarkPending(_related[i]);
                }
            }

            SendSoon();
        }
    }

    /// <summary>Runs a node's describers in order: its type, its behaviour, its interaction defaults, its place in a list, the application's data.</summary>
    private static void DescribeNode(Node node, SemanticsBuilder builder)
    {
        SemanticProperties properties = builder.Properties;
        properties.Role = node.SemanticRoleHint;
        node.DescribeSemantics(builder);

        Interaction? interaction = node.InteractionState;
        if (interaction?.Click is not null)
        {
            if (properties.Role == SemanticRole.None)
                properties.Role = SemanticRole.Button;
            properties.Actions |= SemanticActions.Click;
        }

        if (node.Parent is ListNode list)
        {
            // Before the behaviour, which knows better (a tree item's place among its siblings, a table row's index).
            if (properties.Role is SemanticRole.None or SemanticRole.Label)
            {
                // An item of text is a list item named by its text.
                if (properties.Role == SemanticRole.Label)
                    properties.Name ??= node.SemanticLabelText;
                properties.Role = SemanticRole.ListItem;
            }

            int index = list.ItemIndexOf(node);
            if (index >= 0)
                builder.PositionInSet(index + 1, list.Count);
        }

        if (interaction?.Semantics is ISemanticBehaviour behaviour)
            behaviour.Describe(builder);
        if (interaction?.AttachedSemantics is { } attached)
        {
            // What popups add (a tooltip's description, a menu's or flyout's popup and actions), in the order attached.
            foreach (ISemanticBehaviour contribution in attached)
                contribution.Describe(builder);
        }
        if (WindowInput.IsFocusable(node))
            properties.Actions |= SemanticActions.Focus;

        node.SemanticsDataOrNull?.Apply(builder);
        if (properties.Name is null && properties.First(SemanticRelation.LabelledBy) is null)
            properties.Name = builder.FallbackName;
        if (properties.Name is null && properties.First(SemanticRelation.LabelledBy) is null &&
            (IsTextField(properties.Role) ? interaction?.Semantics as Node : properties.Role == SemanticRole.TabList ? node.StandsInFor : null) is { } owner &&
            owner != node && owner.IsAncestorOrSelf(node) && owner.SemanticsDataOrNull is { } ownerData)
        {
            // A tab view's tab list, which stands for it, is named as the tab view is.
            // A text field that is part of a control (a number box's, whose behaviour the control is) and has no name of
            // its own is named as the control is: the field takes the focus and the typing, and the name or label the
            // application gave went on the control's node.
            if (ownerData.HasName)
                properties.Name = ownerData.Name;
            else
                properties.SetRelation(SemanticRelation.LabelledBy, ownerData.Relation(SemanticRelation.LabelledBy));
        }

        properties.AuthorId = node.TestIdentifier ?? StoodForIdentifier(node);
        if (node.ClipsContent || node.ClipShape is not null)
            properties.Flags |= SemanticFlags.ClipsChildren;
        if (properties.Role == SemanticRole.None)
            properties.Role = properties.Name is not null ? SemanticRole.Group : SemanticRole.GenericContainer;
    }

    /// <summary>
    /// The test identifier of the control an element stands for (<see cref="Node.SemanticStandIn"/>) while the control has
    /// no element of its own, so that exactly one element carries it.
    /// </summary>
    private static string? StoodForIdentifier(Node node) =>
        node.StandsInFor is { } control && control.SemanticStandIn == node && control.IsAncestorOrSelf(node) && !IsExposed(control, fold: false)
            ? control.TestIdentifier
            : null;

    private static bool IsTextField(SemanticRole role) => role is SemanticRole.TextInput or SemanticRole.MultilineTextInput or
        SemanticRole.PasswordInput or SemanticRole.SearchInput or SemanticRole.EditableComboBox or SemanticRole.SpinButton or SemanticRole.NumberInput;

    private static bool HasRelations(SemanticProperties p) => p.Relations.Count > 0;

    /// <summary>Whether an element of a role takes its name from the text inside it, which is then not exposed separately.</summary>
    internal static bool FoldsContent(SemanticRole role) => role switch
    {
        SemanticRole.Button or SemanticRole.DefaultButton or SemanticRole.CheckBox or SemanticRole.Switch or SemanticRole.RadioButton or
            SemanticRole.Link or SemanticRole.MenuItem or SemanticRole.MenuItemCheckBox or SemanticRole.MenuItemRadio or SemanticRole.Tab or
            SemanticRole.ListBoxOption or SemanticRole.Heading or SemanticRole.ColumnHeader or SemanticRole.RowHeader or SemanticRole.Cell or
            SemanticRole.GridCell or SemanticRole.Tooltip or SemanticRole.DisclosureTriangle or SemanticRole.TreeItem or SemanticRole.ListItem => true,
        _ => false,
    };

    /// <summary>The text of a node and everything inside it, joined with spaces (a tooltip's, for its owner's description); null if there is none.</summary>
    internal static string? PlainText(Node node)
    {
        string? result = node.SemanticLabelText is { Length: > 0 } own ? own : null;
        foreach (Node child in node.Children)
        {
            if (child.IsSemanticallyOut || PlainText(child) is not { } text)
                continue;
            result = result is null ? text : string.Concat(result, " ", text);
        }

        return result;
    }

    /// <summary>The text inside a node that is not inside another element, joined with spaces; null if there is none.</summary>
    private string? TextContent(Node node)
    {
        string? result = null;
        AppendText(node, ref result);
        return result;

        static void AppendText(Node node, ref string? result)
        {
            foreach (Node child in node.Children)
            {
                if (child.IsSemanticallyOut)
                    continue;
                string? text = FoldedText(child);
                if (text is not null)
                {
                    if (text.Length > 0)
                        result = result is null ? text : string.Concat(result, " ", text);
                    continue;
                }

                if (!IsExposed(child, fold: true))
                    AppendText(child, ref result);
            }
        }
    }

    /// <summary>The language of the text folded into a node's name (<see cref="TextContent"/>) where all of it states the same; else null.</summary>
    private static string? ContentLanguage(Node node)
    {
        string? language = null;
        return Same(node, ref language) ? language : null;

        static bool Same(Node node, ref string? language)
        {
            foreach (Node child in node.Children)
            {
                if (child.IsSemanticallyOut)
                    continue;
                if (FoldedText(child) is { } text)
                {
                    if (text.Length == 0)
                        continue;
                    if (child.LanguageAt() is not { } own || (language is not null && !Typography.TextLanguage.Same(language, own)))
                        return false;
                    language = own;
                }
                else if (!IsExposed(child, fold: true) && !Same(child, ref language))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>The text a node contributes to the name of an element that folds its content: a text node's text, a named image's name.</summary>
    private static string? FoldedText(Node node)
    {
        SemanticRole hint = node.SemanticRoleHint;
        if (hint is not (SemanticRole.Label or SemanticRole.Image))
            return null;
        NodeSemantics? data = node.SemanticsDataOrNull;
        if (data is { HasName: true })
            return data.Name ?? "";
        return hint == SemanticRole.Label ? node.SemanticLabelText ?? "" : "";
    }

    /// <summary>Whether a node is an element of its own; see the remarks of the type.</summary>
    internal static bool IsExposed(Node node, bool fold)
    {
        if (node.IsFragment)
            return false;
        SemanticRole hint = node.SemanticRoleHint;
        if (fold && hint is SemanticRole.Label or SemanticRole.Image)
            return false;
        if (node.SemanticsDataOrNull is { } data &&
            (data.Role != SemanticRole.None || data.HasName || data.HasDescription || data.Describe is not null || data.Live != LiveRegion.Off || data.Items is not null || data.Text is not null ||
             data.CustomActionNames is not null || data.Relations is not null || data.Current is not null || data.HeadingLevel > 0 || data.Behaviour is not null))
            return true;
        if (node.InteractionState is { } interaction &&
            (interaction.Click is not null || interaction.Semantics is ISemanticBehaviour || interaction.AttachedSemantics is not null ||
             interaction.Input?.Focusability == Focusability.Focusable))
            return true;

        // An image or icon the application said nothing about is decoration: not an element at all, like a node marked
        // .AccessibilityHidden(), rather than an element flagged hidden.
        return hint is not (SemanticRole.None or SemanticRole.Image);
    }

    /// <summary>Finds the exposed children of an element and builds the new ones; drops the ones that went.</summary>
    private void UpdateChildren(SemanticRecord record)
    {
        Node? node = record.Node;
        if (node is null && record.Kind is not (SemanticRecordKind.Window or SemanticRecordKind.Item))
            return;
        List<Node> nodes = RentNodes();
        List<SemanticRecord> children = RentRecords();
        try
        {
            if (node is not null)
            {
                Collect(node, record.Folds, nodes);
            }
            else if (record.Kind == SemanticRecordKind.Item)
            {
                // An item's children are items only.
            }
            else
            {
                // The window's content (its root, if exposed, else what is inside), then its overlays (a dialog, the
                // toasts). While a modal overlay is shown, the content behind it is inert and left out, as ARIA's
                // modal dialogs make it for assistive technologies.
                if (_host.Root is { } root && _host.FocusRoot == root)
                    CollectOne(root, fold: false, nodes);
                foreach (Node overlay in _host.OverlayRoots)
                    CollectOne(overlay, fold: false, nodes);
            }
            foreach (Node child in nodes)
            {
                SemanticRecord? existing = child.SemanticRecord;
                if (existing is null || existing.Dropped)
                {
                    existing = CreateRecord(child, record, SemanticRecordKind.Node);
                    Build(existing);
                }
                else if (existing.Parent != record)
                {
                    existing.Parent = record; // An element in between became exposed, or stopped being exposed.
                    UpdateGeometry(existing);
                    MarkPending(existing);
                }

                children.Add(existing);
            }

            AppendItems(record, children);
            AppendMadeChildren(record, children);
            if (record.SameChildren(children))
                return;
            foreach (SemanticRecord child in children)
                child.Seen = true;
            for (int i = 0; i < record.ChildCount; i++)
            {
                SemanticRecord old = record.Children[i];
                if (old.Parent == record && !old.Seen)
                    Drop(old);
            }

            foreach (SemanticRecord child in children)
                child.Seen = false;
            record.SetChildren(children);
            MarkPending(record);
            if (record.Node is ListNode)
                MarkChildren(record, SemanticDirt.Properties); // Positions in the set follow the items.
        }
        finally
        {
            ReturnNodes(nodes);
            ReturnRecords(children);
        }
    }

    /// <summary>Adds the elements the tree makes under an element: a text field's lines, the window's announcement.</summary>
    private void AppendMadeChildren(SemanticRecord record, List<SemanticRecord> children)
    {
        for (int i = 0; i < record.ChildCount; i++)
        {
            SemanticRecord child = record.Children[i];
            if (child.Node is null && child.Kind != SemanticRecordKind.Item && !child.Dropped)
                children.Add(child);
        }

        if (record == _root && _announcer is { Dropped: false } announcer && !children.Contains(announcer))
            children.Add(announcer);
    }

    /// <summary>Adds the items a node (or an item) lists under its element, making elements for the new ones.</summary>
    private void AppendItems(SemanticRecord record, List<SemanticRecord> children)
    {
        SemanticRecord? host = record.Kind == SemanticRecordKind.Item ? record.ItemHost : record;
        Node? owner = record.Kind == SemanticRecordKind.Item ? record.ItemOwner : record.Node;
        if (host is null || owner?.SemanticItems is not { } items)
            return;
        items.Attach(owner);
        List<ulong> keys = RentKeys();
        try
        {
            items.GetChildren(record.Kind == SemanticRecordKind.Item ? record.ItemKey : 0, keys);
            if (keys.Count == 0)
                return;
            Dictionary<ulong, SemanticRecord> known = host.Items ??= [];
            foreach (ulong key in keys)
            {
                if (key == 0)
                    continue;
                if (!known.TryGetValue(key, out SemanticRecord? item) || item.Dropped)
                {
                    item = CreateRecord(null, record, SemanticRecordKind.Item, owner, key, host);
                    known[key] = item;
                    Build(item);
                }
                else if (item.Parent != record)
                {
                    item.Parent = record; // Moved to another parent item.
                    UpdateGeometry(item);
                    MarkPending(item);
                }

                if (!item.Seen)
                {
                    item.Seen = true; // A key listed twice is one element.
                    children.Add(item);
                }
            }

            foreach (SemanticRecord child in children)
                child.Seen = false;
        }
        finally
        {
            keys.Clear();
            _keyLists.Push(keys);
        }
    }

    private List<ulong> RentKeys() => _keyLists.TryPop(out List<ulong>? list) ? list : [];

    private void MarkChildren(SemanticRecord record, SemanticDirt dirt)
    {
        for (int i = 0; i < record.ChildCount; i++)
            Mark(record.Children[i], dirt);
    }

    /// <summary>The exposed nodes below <paramref name="node"/>, not looking inside exposed ones, in tree order.</summary>
    private static void Collect(Node node, bool fold, List<Node> into)
    {
        foreach (Node child in node.Children)
            CollectOne(child, fold, into);
        if (node.SemanticContentRoot is { } extra)
            CollectOne(extra, fold: false, into);
        // Fragments attached to the node (its flyout, tooltip, context menu): never folded into its name.
        if (node.AttachedFragment is { } attached)
            CollectOne(attached, fold: false, into);
    }

    private static void CollectOne(Node child, bool fold, List<Node> into)
    {
        if (child.IsSemanticallyOut)
            return;
        if (IsExposed(child, fold))
            into.Add(child);
        else
            Collect(child, fold, into);
    }

    // ---- Geometry ----

    private void UpdateChildGeometry(SemanticRecord record)
    {
        for (int i = 0; i < record.ChildCount; i++)
            UpdateGeometry(record.Children[i]);
    }

    /// <summary>Places an element relative to its parent: its size, and the transform from its coordinates to its parent's.</summary>
    private void UpdateGeometry(SemanticRecord record)
    {
        AffineTransform transform;
        Size size;
        if (record.Node is { } node)
        {
            transform = ToWindow(node);
            KnowTransforms(node, record.Parent?.Node);
            if (record.Parent?.Node is { } parentNode)
            {
                // A parent its transform flattens (a scale of zero) has everything inside it at its origin with no size,
                // whatever this transform is: it is not found by undoing the flat map. Leaving it places the whole
                // subtree again (OnTransformPainted).
                transform = ToWindow(parentNode).TryInvert(out AffineTransform fromParent)
                    ? transform * fromParent
                    : AffineTransform.Identity;
            }

            size = node.Size;
        }
        else if (record.Kind == SemanticRecordKind.Window)
        {
            transform = AffineTransform.Identity;
            size = _host.Size;
        }
        else if (record.Kind == SemanticRecordKind.Item)
        {
            // In its owner's coordinates, which are its owner's element's; relative to a parent item's corner.
            Rect bounds = record.ItemBounds;
            Point origin = record.Parent is { Kind: SemanticRecordKind.Item } parentItem ? parentItem.ItemBounds.Origin : default;
            transform = AffineTransform.CreateTranslation(bounds.X - origin.X, bounds.Y - origin.Y);
            size = bounds.Size;
        }
        else
        {
            return;
        }

        if (transform == record.Transform && size.Width == record.Width && size.Height == record.Height)
            return;
        record.Transform = transform;
        record.Width = size.Width;
        record.Height = size.Height;
        MarkPending(record);
    }

    /// <summary>
    /// Records the paint-time transforms of <paramref name="node"/> and its ancestors below <paramref name="parent"/>,
    /// which placed the element, so that painting them without a transform later is seen as a change even when
    /// nothing painted them while the tree was active.
    /// </summary>
    private void KnowTransforms(Node node, Node? parent)
    {
        for (Node? current = node; current is not null && current != parent; current = current.Parent)
        {
            if (current.StyleDataOrNull is { Current.HasTransform: true } style)
                _transformed[current] = style.Current.MapIn(current.Size, keepZeroScale: true);
        }
    }

    /// <summary>
    /// The transform from a node's own coordinates to its top-level window's content coordinates, as drawn: layout
    /// positions (which include scroll offsets), the nodes' own transforms as shown, the scales parents apply to their
    /// children, and popups' placements.
    /// </summary>
    internal static AffineTransform ToWindow(Node node)
    {
        AffineTransform map = AffineTransform.Identity;
        Node? current = node;
        while (current is not null)
        {
            map *= current.ToParent();
            if (current.Parent is { } parent)
            {
                current = parent;
                continue;
            }

            // A popup's root: its content sits at the popup's placement in the coordinates of the window that declared it.
            WindowHost? host = current.Host;
            if (host is null || !host.IsPopup || host.PopupNode is not { } popup)
                break;
            Point position = current.Position;
            Rect placement = popup.PlacementUntracked;
            float x = placement.X - position.X, y = placement.Y - position.Y;
            current = null;
            // The declaring window's content coordinates, which for a nested popup are again a popup's.
            WindowHost? declaring = popup.Host;
            while (declaring is { IsPopup: true, PopupNode: { } outer, Root: { } outerRoot })
            {
                Rect outerPlacement = outer.PlacementUntracked;
                x += outerPlacement.X - outerRoot.Position.X;
                y += outerPlacement.Y - outerRoot.Position.Y;
                declaring = outer.Host;
            }

            map *= AffineTransform.CreateTranslation(x, y);
        }

        return map;
    }

    // ---- Text ----

    private static bool HasTextRuns(SemanticRecord record) => record.Node?.SemanticText is not null;

    /// <summary>Makes, updates or drops the lines of a text field or selectable text.</summary>
    private void UpdateTextRuns(SemanticRecord record)
    {
        if (record.Node is not { } node)
            return;
        SemanticTextRuns.Update(this, record, node);
    }

    /// <summary>Creates an element the tree makes itself (a text run) under <paramref name="parent"/>.</summary>
    internal SemanticRecord CreateMade(SemanticRecord parent, SemanticRecordKind kind)
    {
        var record = new SemanticRecord(++_nextId, null, kind) { Parent = parent };
        _records.Add(record.Id, record);
        return record;
    }

    /// <summary>Replaces the made children of an element (its text runs) with <paramref name="made"/>, dropping the others.</summary>
    internal void SetMadeChildren(SemanticRecord record, List<SemanticRecord> made)
    {
        List<SemanticRecord> children = RentRecords();
        try
        {
            foreach (SemanticRecord child in made)
                child.Seen = true;
            for (int i = 0; i < record.ChildCount; i++)
            {
                SemanticRecord child = record.Children[i];
                if (child.Node is not null || child.Kind == SemanticRecordKind.Item)
                    children.Add(child);
                else if (!child.Seen)
                    Drop(child);
            }

            foreach (SemanticRecord child in made)
                child.Seen = false;
            children.AddRange(made);
            if (record.SameChildren(children))
                return;
            record.SetChildren(children);
            MarkPending(record);
        }
        finally
        {
            ReturnRecords(children);
        }
    }

    /// <summary>Marks a made element as changed.</summary>
    internal void Changed(SemanticRecord record) => MarkPending(record);

    // ---- Dropping ----

    private void Drop(SemanticRecord record)
    {
        if (record.Dropped)
            return;
        for (int i = 0; i < record.ChildCount; i++)
        {
            SemanticRecord child = record.Children[i];
            if (child.Parent == record)
                Drop(child);
        }

        Release(record);
        _records.Remove(record.Id);
        if (record == _announcer)
            _announcer = null;
        if (record.ItemHost?.Items is { } items && items.TryGetValue(record.ItemKey, out SemanticRecord? known) && known == record)
            items.Remove(record.ItemKey);

        // An element that relates to the one that went is sent again, so that AccessKit never holds a dangling relation.
        for (int i = _related.Count - 1; i >= 0; i--)
        {
            SemanticRecord related = _related[i];
            if (related.Dropped)
                _related.RemoveAt(i);
            else
                MarkPending(related);
        }
    }

    private static void Release(SemanticRecord record)
    {
        record.Dropped = true;
        record.Computation?.Dispose();
        record.Computation = null;
        if (record.Node is { } node && node.SemanticRecord == record)
            node.SemanticRecord = null;
    }

    // ---- Lookup and actions ----

    /// <summary>The element with an identifier, if it exists.</summary>
    internal SemanticRecord? Find(ulong id) => _records.GetValueOrDefault(id);

    /// <summary>The element of a node, if it has one.</summary>
    internal static SemanticRecord? Find(Node node) => node.SemanticRecord is { Dropped: false } record ? record : null;

    /// <summary>
    /// The element a relation to a node points at: the node's own, or, for a node that is no element (a layout container
    /// around a label's text), the first element inside it; <see langword="null"/> if there is none.
    /// </summary>
    internal static SemanticRecord? RelationElement(Node node)
    {
        if (Find(node) is { } own)
            return own;
        foreach (Node child in node.Children)
        {
            if (RelationElement(child) is { } inner)
                return inner;
        }

        return null;
    }

    /// <summary>
    /// The text the targets of a relation give the element that names or describes itself by them (<c>.LabelledBy</c>,
    /// <c>.DescribedBy</c>), joined with spaces, as AccessKit's adapters resolve a label: a label's value (its text), else
    /// the target's own name; <see langword="null"/> when no target is an element with text.
    /// </summary>
    /// <remarks>
    /// AccessKit (accesskit_consumer 0.39, <c>NodeRef::label</c>) resolves <c>labelled_by</c> into the name itself, so
    /// the name is sent as the relation and only <see cref="AccessibleElement.Name"/> resolves it; no adapter reads
    /// <c>described_by</c>, so the description is sent resolved, beside the relation.
    /// </remarks>
    internal static string? RelationText(SemanticProperties properties, SemanticRelation relation)
    {
        string? result = null;
        foreach (SemanticRelationTarget entry in properties.Relations)
        {
            if (entry.Relation != relation || RelationElement(entry.Target) is not { } element)
                continue;
            SemanticProperties p = element.Properties;
            string? text = p.Role == SemanticRole.Label ? p.Value : p.Name;
            if (string.IsNullOrEmpty(text))
                continue;
            result = result is null ? text : string.Concat(result, " ", text);
        }

        return result;
    }

    /// <summary>
    /// The description an element exposes, given its resolved description and name: none when the two are the same
    /// text, as a tooltip that repeats an icon button's name is. A screen reader reads the description after the name
    /// and role, so it would say the name twice ("Back, button, Back"); the accessible description computation skips
    /// a description that was already used as the name.
    /// </summary>
    internal static string? ExposedDescription(string? description, string? name) =>
        description is null || (name is not null && description.AsSpan().Trim().Equals(name.AsSpan().Trim(), StringComparison.Ordinal)) ? null : description;

    /// <inheritdoc/>
    public override bool Perform(ulong id, in SemanticActionRequest request)
    {
        if (!_active || Find(id) is not { } record)
            return false;
        // The action runs the element's handlers as the pointer or the keyboard would: in its window (a popup's, for an
        // element in one), so that what they show without naming a node finds it.
        using WindowHost.HandlingScope handling = ((record.Node ?? record.ItemOwner ?? record.Parent?.Node)?.Host ?? _host).Handle();
        if (request.Action == SemanticAction.SetTextSelection && (request.AnchorRun != 0 || request.FocusRun != 0))
        {
            // An adapter's positions in text runs, as offsets of the element's text.
            int anchor = request.AnchorRun != 0 ? SemanticTextRuns.Resolve(this, request.AnchorRun, request.SelectionAnchor) : request.SelectionAnchor;
            int focus = request.FocusRun != 0 ? SemanticTextRuns.Resolve(this, request.FocusRun, request.SelectionFocus) : request.SelectionFocus;
            if (anchor < 0 || focus < 0)
                return false;
            if (record.Kind == SemanticRecordKind.TextRun && record.Parent is { } owner)
                record = owner;
            return SemanticActionRouter.Perform(record, request with { AnchorRun = 0, FocusRun = 0, SelectionAnchor = anchor, SelectionFocus = focus });
        }

        return SemanticActionRouter.Perform(record, request);
    }

    // ---- AccessKit ----

    internal override void PostAccessKitAction(nint request)
    {
        // Copied now, on the calling thread: the request is freed before this returns.
        if (!AccessKitWriter.TryReadRequest(request, out ulong id, out SemanticActionRequest action))
            return;
        _host.Platform.Post(() =>
        {
            if (!_disposed)
                Perform(id, action);
        });
    }

    internal override void ReportFailure(Exception exception)
    {
        if (!_disposed)
            _host.Platform.Post(() => System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(exception));
    }

    // ---- Pools ----

    private List<Node> RentNodes() => _nodeLists.TryPop(out List<Node>? list) ? list : [];

    private void ReturnNodes(List<Node> list)
    {
        list.Clear();
        _nodeLists.Push(list);
    }

    internal List<SemanticRecord> RentRecords() => _recordLists.TryPop(out List<SemanticRecord>? list) ? list : [];

    internal void ReturnRecords(List<SemanticRecord> list)
    {
        list.Clear();
        _recordLists.Push(list);
    }
}

/// <summary>The tracked computation that describes one element: state its describers read marks it.</summary>
internal sealed class SemanticComputation(SemanticTree tree, SemanticRecord record) : Computation
{
    internal override Node? TargetNode => record.Node ?? record.ItemOwner;

    private protected override void Execute() => tree.Compute(record);
}
