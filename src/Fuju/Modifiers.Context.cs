namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Provides a value to the node's subtree: <see cref="ContextKey{T}.Get()"/> below the node reads it instead of the
    /// key's default, and so does the content of popups and windows declared below it.
    /// </summary>
    /// <typeparam name="TNode">The type of the node.</typeparam>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="node">The node whose subtree gets the value.</param>
    /// <param name="key">What is provided.</param>
    /// <param name="value">The value.</param>
    /// <returns>The node.</returns>
    /// <exception cref="InvalidOperationException">
    /// The node is already in a window's tree and does not provide <paramref name="key"/> yet.
    /// </exception>
    /// <remarks>Providing the same key again on the same node replaces the value, and readers follow.</remarks>
    public static TNode Provide<TNode, T>(this TNode node, ContextKey<T> key, T value)
        where TNode : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(key);
        key.ProvisionOn(node).Value = value;
        return node;
    }

    /// <summary>
    /// Provides a value that follows state: <paramref name="value"/> is a binding, re-run when state it reads changes,
    /// and code below that read the key runs again with the new value.
    /// </summary>
    /// <typeparam name="TNode">The type of the node.</typeparam>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="node">The node whose subtree gets the value.</param>
    /// <param name="key">What is provided.</param>
    /// <param name="value">The tracked function giving the value.</param>
    /// <returns>The node.</returns>
    /// <exception cref="InvalidOperationException">
    /// The node is already in a window's tree and does not provide <paramref name="key"/> yet.
    /// </exception>
    public static TNode Provide<TNode, T>(this TNode node, ContextKey<T> key, Func<T> value)
        where TNode : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        PropertyBinding.Start(key.ProvisionOn(node), value, static (target, v) => ((Provision<T>)target).Value = v);
        return node;
    }

    /// <summary>Provides the value of a signal to the node's subtree, followed as it changes.</summary>
    /// <typeparam name="TNode">The type of the node.</typeparam>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="node">The node whose subtree gets the value.</param>
    /// <param name="key">What is provided.</param>
    /// <param name="value">The signal.</param>
    /// <returns>The node.</returns>
    /// <exception cref="InvalidOperationException">
    /// The node is already in a window's tree and does not provide <paramref name="key"/> yet.
    /// </exception>
    public static TNode Provide<TNode, T>(this TNode node, ContextKey<T> key, Signal<T> value)
        where TNode : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        PropertyBinding.Start(key.ProvisionOn(node), value, static (target, v) => ((Provision<T>)target).Value = v);
        return node;
    }
}
