namespace Fuju;

/// <summary>
/// Factory functions for nodes, meant to be imported with <c>using static Fuju.UI;</c>.
/// </summary>
public static partial class UI
{
    /// <summary>Text that does not change: one or more paragraphs, laid out as <see cref="TextNode"/> describes.</summary>
    public static TextNode Text(string content) => new() { Content = content };

    /// <summary>Text that follows a tracked function: it is set again whenever state the function read changes.</summary>
    public static TextNode Text(Func<string> content)
    {
        var node = new TextNode();
        Binding<string>.Start(node, content, static (n, v) => ((TextNode)n).Content = v);
        return node;
    }

    /// <summary>
    /// Shows a subtree while a condition holds. It is created when the condition becomes true and
    /// destroyed, with its state, when it becomes false.
    /// </summary>
    /// <param name="when">The tracked condition.</param>
    /// <param name="then">Creates the subtree shown while the condition holds.</param>
    /// <param name="otherwise">Creates the subtree shown while it does not, if any.</param>
    public static ShowNode Show(Func<bool> when, Func<Node> then, Func<Node>? otherwise = null) => new(when, then, otherwise);

    /// <summary>One node per item of a tracked sequence, matched by key across changes.</summary>
    /// <param name="source">The tracked sequence. It may be a LINQ query; what its filters read is tracked.</param>
    /// <param name="key">Identifies an item across changes. Keys must be unique.</param>
    /// <param name="template">
    /// Creates the node for an item. Called once for each key that enters the sequence, not again while the key stays
    /// in it (even if the sequence yields a different object with that key); a key that leaves and comes back gets a
    /// new node.
    /// </param>
    public static ForNode<T, TKey> For<T, TKey>(Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template)
        where TKey : notnull => new(source, key, template);
}
