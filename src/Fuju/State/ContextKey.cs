namespace Fuju;

/// <summary>
/// A value handed down a subtree: a node provides it with <c>.Provide(key, value)</c>, and any code below reads it
/// with <see cref="Get()"/>, which follows the provided value as it changes.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// <para>
/// The key is an ordinary object, typically a <see langword="static readonly"/> field beside the type it carries; its
/// identity is what nodes provide and readers look up. There is no registry: a key nothing reads is trimmed with the
/// code that would read it, and an application that provides nothing carries only this class's code where it is used.
/// </para>
/// <code>
/// public static class Session
/// {
///     public static readonly ContextKey&lt;Account?&gt; Account = new(null);
/// }
///
/// // In the shell:
/// Column(new Header(), new Pages()).Provide(Session.Account, () => Signed.In);
///
/// // Anywhere below, in Build or in a binding:
/// Text(() => Session.Account.Get()?.Name ?? "Signed out")
/// </code>
/// <para>
/// <b>Where the walk starts.</b> <see cref="Get()"/> starts at the node the current code runs at: the component
/// being built (or whose binding, handler continuation or effect is running), or the <c>Show</c>, <c>For</c>,
/// <c>Dynamic</c> or <c>List</c> whose branch or item it is; when that node is not in the tree yet (a <c>For</c> whose
/// first items run while the <c>Build</c> that creates it runs), the component being built. It therefore sees values
/// provided on that node and its
/// ancestors, not values a <c>.Provide</c> in the same <c>Build</c> puts on the nodes that <c>Build</c> creates: those
/// are for the components below, and the code that provides them has the value in hand. <see cref="Get(Node)"/>
/// starts at a node of the caller's choice, which must be in a window's tree.
/// </para>
/// <para>
/// <b>Across windows.</b> When the walk reaches the root of a popup or of a second window, it continues at the node
/// that declared it (<c>ShowPopup</c>, a flyout, a menu, <c>ShowWindow</c>), so the content of a popup sees what its
/// declaring subtree provides. Lazily created <c>List</c> items are in the tree when they build and see the list's
/// ancestors.
/// </para>
/// <para>
/// <b>Tracking.</b> A read inside a computation (a binding, a <c>Show</c> condition, a <c>Dynamic</c> block, an effect)
/// re-runs it when the provided value changes. A read in <c>Build</c> takes the value once, like any read there. The
/// provider found for a node does not change while the node is mounted: values are provided before a node is
/// mounted, and <c>.Provide</c> on a mounted node that does not yet provide the key throws.
/// </para>
/// <para>
/// <b>Cost.</b> Nothing per node: the provided values live in the node's out-of-line data, which only providers
/// have. A read walks the ancestors once per run of the computation that reads it, comparing one reference per
/// provided value on the way; nothing is cached or allocated.
/// </para>
/// </remarks>
public sealed class ContextKey<T>
{
    /// <summary>Creates a key whose value is <paramref name="defaultValue"/> where no ancestor provides one.</summary>
    /// <param name="defaultValue">The value read where nothing is provided.</param>
    public ContextKey(T defaultValue)
    {
        DefaultValue = defaultValue;
    }

    /// <summary>The value read where no ancestor provides one.</summary>
    public T DefaultValue { get; }

    internal Action<Node>? OnProvide { get; init; }

    /// <summary>
    /// The value provided nearest above the code that runs now: the component being built, or the component,
    /// <c>Show</c>, <c>For</c>, <c>Dynamic</c> or <c>List</c> whose binding, branch, item or continuation runs.
    /// </summary>
    /// <returns>The provided value, or <see cref="DefaultValue"/> where nothing above provides one.</returns>
    /// <exception cref="InvalidOperationException">
    /// No scope is current (code that the framework did not start, such as a static initializer or a synchronous
    /// handler that runs outside any scope): pass a node with <see cref="Get(Node)"/>.
    /// </exception>
    public T Get()
    {
        Scope scope = Scope.Current ?? throw new InvalidOperationException(
            "ContextKey.Get() was called where no scope is current, so there is no place in the tree to read from. " +
            "Call it in Build, in a binding or in an asynchronous handler, or pass a node: key.Get(node).");
        // The nearest scope whose node is in the tree: a For, Show or List created in the Build that runs now is not
        // mounted yet, and runs its first items in their own scopes before it is; the component being built is.
        for (Scope? s = scope; s is not null; s = s.Parent)
        {
            if (s.Anchor is { IsMounted: true } anchor)
                return Find(anchor, out T value) ? value : DefaultValue;
        }

        // Code of a window's root scope runs above every node of that window: only what the window's opener
        // provides is above it.
        return scope.Host?.Opener is { } opener && Find(opener, out T provided) ? provided : DefaultValue;
    }

    /// <summary>The value provided on <paramref name="node"/> or nearest above it.</summary>
    /// <param name="node">A node in a window's tree.</param>
    /// <returns>The provided value, or <see cref="DefaultValue"/> where nothing provides one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="node"/> is not in a window's tree yet (a node just created in <c>Build</c> has no parent until
    /// <c>Build</c> returns): call <see cref="Get()"/>, which reads from the component being built.
    /// </exception>
    public T Get(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Find(node, out T value) ? value : DefaultValue;
    }

    private bool Find(Node start, out T value)
    {
        for (Node? node = start; node is not null;)
        {
            for (Provision? p = node.Provisions; p is not null; p = p.Next)
            {
                if (ReferenceEquals(p.Key, this))
                {
                    value = ((Provision<T>)p).Value;
                    return true;
                }
            }

            Node? parent = node.Parent;
            if (parent is null)
            {
                if (!node.IsMounted)
                    throw new InvalidOperationException(
                        "ContextKey.Get(node) was given a node that is not in a window's tree yet, so nothing above it can be found. " +
                        "In Build, call key.Get() without a node: it reads from the component being built.");
                parent = node.LiveOrigin ?? node.Host?.Opener;
            }

            node = parent;
        }

        value = default!;
        return false;
    }

    /// <summary>The value this key holds on <paramref name="node"/>, creating the holder on first use.</summary>
    internal Provision<T> ProvisionOn(Node node)
    {
        for (Provision? p = node.Provisions; p is not null; p = p.Next)
        {
            if (ReferenceEquals(p.Key, this))
                return (Provision<T>)p;
        }

        if (node.IsMounted)
            throw new InvalidOperationException(
                "A value was provided on a node that is already in a window's tree; the nodes below it have already looked " +
                "for it. Provide values where the node is created, before it is shown.");
        var provision = new Provision<T>(this);
        node.AddProvision(provision);
        OnProvide?.Invoke(node);
        return provision;
    }
}

/// <summary>One value a node provides to its subtree; see <see cref="ContextKey{T}"/>.</summary>
internal abstract class Provision(object key) : Observable
{
    /// <summary>The key, compared by reference.</summary>
    public readonly object Key = key;

    /// <summary>The next value the same node provides.</summary>
    public Provision? Next;
}

/// <summary>A provided value of one type: tracked state, so readers follow it.</summary>
internal sealed class Provision<T>(ContextKey<T> key) : Provision(key)
{
    private T _value = key.DefaultValue;

    /// <summary>The value; reading it in a computation makes the computation follow it.</summary>
    /// <remarks>
    /// A write always notifies: comparing a <typeparamref name="T"/> would go through
    /// <see cref="EqualityComparer{T}.Default"/>, which for an enum keeps <see cref="Enum"/>'s formatting and reflection
    /// in the binary. A tracked <c>.Provide</c> writes only when its own inputs change, so the extra runs are rare.
    /// </remarks>
    public T Value
    {
        get => Get(ref _value);
        set
        {
            VerifyAccess();
            _value = value;
            Changed(ref _value);
        }
    }
}
