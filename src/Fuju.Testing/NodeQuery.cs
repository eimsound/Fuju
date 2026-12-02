using System.Globalization;
using System.Text;

namespace Fuju.Testing;

/// <summary>
/// Finds nodes inside one part of a window: the subtree of a container, from <see cref="UITest.Within(Node)"/> or
/// <see cref="UITest.Within(string)"/>. It has the finding methods of <see cref="UITest"/>, which search the whole window,
/// limited to that subtree, so a test can name a node by what is unique in its part of the window:
/// <c>ui.Within("card").FindByText("Delete")</c>, <c>ui.Within("card").FindByTestId("title")</c>.
/// </summary>
/// <remarks>
/// A query is not a snapshot: each call searches the container's subtree as it is now. When no node or more than one
/// matches, the exception names every match by where it is (the test identifiers and types of its ancestors).
/// </remarks>
public sealed class NodeQuery
{
    private readonly Node? _container;
    private readonly UITest? _window;

    internal NodeQuery(UITest window)
    {
        _window = window;
    }

    internal NodeQuery(Node container)
    {
        _container = container;
    }

    /// <summary>The container searched, or <see langword="null"/> for the whole window (its tree, overlays and popups).</summary>
    public Node? Container => _container;

    /// <summary>Every node in the subtree that satisfies a predicate, in tree order (depth first, parents before children).</summary>
    public List<Node> FindAll(Func<Node, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var result = new List<Node>();
        if (_container is not null)
            Collect(_container, predicate, result);
        else
            _window!.CollectWindow(predicate, result);
        return result;
    }

    /// <summary>Every node of a type in the subtree, in tree order.</summary>
    public List<T> FindAll<T>()
        where T : Node
    {
        var result = new List<T>();
        foreach (Node node in FindAll(static n => n is T))
            result.Add((T)node);
        return result;
    }

    /// <summary>The one node in the subtree that satisfies a predicate.</summary>
    /// <exception cref="UITestException">No node, or more than one, satisfies it.</exception>
    public Node Find(Func<Node, bool> predicate, string? description = null) =>
        Single(FindAll(predicate), description ?? "matching the predicate");

    /// <summary>The one node of a type in the subtree.</summary>
    /// <exception cref="UITestException">There is no such node, or more than one.</exception>
    public T Find<T>()
        where T : Node =>
        (T)Single(FindAll(static n => n is T), "of type " + typeof(T).Name);

    /// <summary>The one node of a type in the subtree that satisfies a predicate.</summary>
    /// <exception cref="UITestException">There is no such node, or more than one.</exception>
    public T Find<T>(Func<T, bool> predicate)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return (T)Single(FindAll(n => n is T t && predicate(t)), "of type " + typeof(T).Name + " matching the predicate");
    }

    /// <summary>The node in the subtree that satisfies a predicate, or <see langword="null"/>.</summary>
    /// <exception cref="UITestException">More than one node satisfies it.</exception>
    public Node? TryFind(Func<Node, bool> predicate)
    {
        List<Node> all = FindAll(predicate);
        return all.Count switch
        {
            0 => null,
            1 => all[0],
            _ => throw new UITestException(Ambiguous(all, "matching the predicate")),
        };
    }

    /// <summary>The one text node in the subtree whose content is exactly <paramref name="text"/>.</summary>
    /// <exception cref="UITestException">There is no such node, or more than one.</exception>
    public TextNode FindByText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return (TextNode)Single(FindAll(n => n is TextNode t && t.Content == text), "with the text \"" + text + "\"");
    }

    /// <summary>Every text node in the subtree whose content contains <paramref name="text"/>, in tree order.</summary>
    public List<TextNode> FindAllContainingText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new List<TextNode>();
        foreach (Node node in FindAll(n => n is TextNode t && t.Content.Contains(text, StringComparison.Ordinal)))
            result.Add((TextNode)node);
        return result;
    }

    /// <summary>The one node in the subtree with a test identifier (the <c>TestId</c> modifier).</summary>
    /// <exception cref="UITestException">There is no such node, or more than one: the message names each, so that a clash
    /// (a card's identifier given again to something inside it) shows where it is.</exception>
    public Node FindByTestId(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Single(FindAll(n => n.TestIdentifier == id), "with the test identifier \"" + id + "\"");
    }

    /// <summary>
    /// The one node of a type in the subtree with a test identifier. Fails when other nodes carry the identifier too, even
    /// of other types: the identifier is meant to be unique, and picking the one of the right type would hide the clash.
    /// </summary>
    /// <exception cref="UITestException">There is no such node, the node is of another type, or the identifier is on more than one node.</exception>
    public T FindByTestId<T>(string id)
        where T : Node
    {
        Node node = FindByTestId(id);
        return node as T ?? throw new UITestException(
            "The node with the test identifier \"" + id + "\" is " + Describe(node) + ", not of type " + typeof(T).Name + ".");
    }

    /// <summary>A query limited to a node's subtree, inside this one.</summary>
    /// <exception cref="UITestException">The node is not inside this query's container.</exception>
    public NodeQuery Within(Node container)
    {
        ArgumentNullException.ThrowIfNull(container);
        if (_container is not null && !IsInside(container, _container))
            throw new UITestException(Describe(container) + " is not inside " + Describe(_container) + ".");
        return new NodeQuery(container);
    }

    /// <summary>A query limited to the subtree of the one node in this one with a test identifier.</summary>
    /// <exception cref="UITestException">There is no such node, or more than one.</exception>
    public NodeQuery Within(string testId) => new(FindByTestId(testId));

    // ---- Shared with UITest ----

    internal static void Collect(Node node, Func<Node, bool> predicate, List<Node> result)
    {
        if (predicate(node))
            result.Add(node);
        foreach (Node child in node.Children)
            Collect(child, predicate, result);
    }

    internal static bool IsInside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }

    private Node Single(List<Node> matches, string description) => matches.Count switch
    {
        1 => matches[0],
        0 => throw new UITestException("No node " + description + " was found" + Where() + "."),
        _ => throw new UITestException(Ambiguous(matches, description)),
    };

    private string Where() => _container is null ? "" : " inside " + Describe(_container);

    private string Ambiguous(List<Node> matches, string description)
    {
        var sb = new StringBuilder();
        sb.Append(matches.Count.ToString(CultureInfo.InvariantCulture)).Append(" nodes ").Append(description)
          .Append(" were found").Append(Where()).Append(", not one:");
        int shown = Math.Min(matches.Count, 10);
        for (int i = 0; i < shown; i++)
            sb.Append("\n  ").Append(DescribePath(matches[i]));
        if (matches.Count > shown)
            sb.Append("\n  and ").Append((matches.Count - shown).ToString(CultureInfo.InvariantCulture)).Append(" more");
        sb.Append("\nName one by what is unique around it: ui.Within(\"container-id\").Find...(...).");
        return sb.ToString();
    }

    /// <summary>A node as a message names it: its type, its test identifier and the start of its text.</summary>
    internal static string Describe(Node node)
    {
        string name = node.GetType().Name;
        int tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick > 0)
            name = name[..tick];
        if (node.TestIdentifier is { } id)
            name += " \"" + id + "\"";
        else if (node is TextNode text)
            name += " \"" + (text.Content.Length > 30 ? text.Content[..30] + "..." : text.Content) + "\"";
        return name;
    }

    /// <summary>A node and the ancestors with test identifiers above it, innermost first.</summary>
    internal static string DescribePath(Node node)
    {
        var sb = new StringBuilder(Describe(node));
        for (Node? n = node.Parent; n is not null; n = n.Parent)
        {
            if (n.TestIdentifier is not null)
                sb.Append(" in ").Append(Describe(n));
        }

        return sb.ToString();
    }
}
