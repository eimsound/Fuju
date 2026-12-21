using Fuju.Graphics;

namespace Fuju.Accessibility;

/// <summary>
/// One element of a window's semantic tree: the node it stands for (none for the elements the tree makes itself,
/// such as a text field's lines and announcements), its children, what it exposes and where it is.
/// </summary>
/// <remarks>
/// <para>
/// Geometry is relative to the parent element: the element's own rectangle is (0, 0, <see cref="Width"/>,
/// <see cref="Height"/>) placed by the affine map <see cref="Transform"/> in the parent's coordinates (a node's
/// position, its own transform and those of the nodes between it and its parent's node, turns and skews included). A scroll therefore changes only the transforms of the scroll container's own
/// children, and a move of a subtree only the transform of its top element.
/// </para>
/// <para>
/// Records exist only while the tree is active and are dropped as soon as their element leaves the tree (removed,
/// hidden, exiting), with everything below them; an element that comes back gets a new identifier.
/// </para>
/// </remarks>
internal sealed class SemanticRecord
{
    public SemanticRecord(ulong id, Node? node, SemanticRecordKind kind)
    {
        Id = id;
        Node = node;
        Kind = kind;
    }

    /// <summary>The identifier assistive technologies know the element by; never reused within a window.</summary>
    public readonly ulong Id;

    /// <summary>The node the element stands for; <see langword="null"/> for elements the tree makes.</summary>
    public readonly Node? Node;

    public readonly SemanticRecordKind Kind;

    public SemanticRecord? Parent;
    public SemanticRecord[] Children = [];
    public int ChildCount;

    /// <summary>What the element exposes now, and the instance the next computation writes into.</summary>
    public SemanticProperties Properties = new();
    public SemanticProperties Scratch = new();

    /// <summary>The tracked computation that describes the element; see <see cref="SemanticTree"/>.</summary>
    public SemanticComputation? Computation;

    public AffineTransform Transform = AffineTransform.Identity;
    public float Width;
    public float Height;

    /// <summary>For an item (<see cref="SemanticRecordKind.Item"/>): its key, the node whose items it is, and that node's element.</summary>
    public ulong ItemKey;
    public Node? ItemOwner;
    public SemanticRecord? ItemHost;

    /// <summary>For an item: where it is in its owner node's coordinates, as last described.</summary>
    public Rect ItemBounds;

    /// <summary>For a node with items: its items' elements by key, at any depth.</summary>
    public Dictionary<ulong, SemanticRecord>? Items;

    /// <summary>For a text run: the text, and its characters' lengths (UTF-16), positions and widths, in its own coordinates.</summary>
    public TextRunData? Run;

    /// <summary>For a text run that is part of a long line: the runs before and after it on the line.</summary>
    public SemanticRecord? PreviousOnLine, NextOnLine;

    public SemanticDirt Dirt;
    public bool Queued;
    public bool Pending;
    public bool Dropped;

    /// <summary>Scratch mark for comparing child lists.</summary>
    public bool Seen;

    /// <summary>Whether the element is in the tree's list of elements with relations.</summary>
    public bool Related;

    /// <summary>Whether the element folds the text inside it into its own name (a button, a check box, a tab).</summary>
    public bool Folds;

    /// <summary>Whether the element has been sent to the platform, so that a change is an update rather than a new element.</summary>
    public bool Sent;

    public ReadOnlySpan<SemanticRecord> ChildSpan => new(Children, 0, ChildCount);

    public void SetChildren(List<SemanticRecord> children)
    {
        if (Children.Length < children.Count)
            Children = new SemanticRecord[Math.Max(children.Count, Children.Length * 2)];
        for (int i = 0; i < children.Count; i++)
            Children[i] = children[i];
        for (int i = children.Count; i < ChildCount; i++)
            Children[i] = null!;
        ChildCount = children.Count;
    }

    public bool SameChildren(List<SemanticRecord> children)
    {
        if (children.Count != ChildCount)
            return false;
        for (int i = 0; i < ChildCount; i++)
        {
            if (Children[i] != children[i])
                return false;
        }

        return true;
    }
}

internal enum SemanticRecordKind : byte
{
    /// <summary>A node of the tree.</summary>
    Node,

    /// <summary>The window: the root, standing for the host's root node.</summary>
    Window,

    /// <summary>A line of a text field's or selectable text's text, made by the tree.</summary>
    TextRun,

    /// <summary>An announcement made with <see cref="WindowHost.Announce"/>.</summary>
    Announcement,

    /// <summary>An element a node lists as one of its <see cref="SemanticItems"/>.</summary>
    Item,
}

/// <summary>What must be looked at again in a record at the next flush.</summary>
[Flags]
internal enum SemanticDirt : byte
{
    None = 0,

    /// <summary>The exposed children may differ: a node was added, removed, shown or hidden below.</summary>
    Children = 1 << 0,

    /// <summary>What the element exposes may differ (text, enabled state, data the tree cannot track).</summary>
    Properties = 1 << 1,

    /// <summary>The element's own place or size may differ.</summary>
    Geometry = 1 << 2,

    /// <summary>The places of the element's children may differ (it was laid out, or it scrolled).</summary>
    ChildGeometry = 1 << 3,

    /// <summary>A text field's or selectable text's lines may differ.</summary>
    TextRuns = 1 << 4,
}

/// <summary>A line of text exposed as a text run (AccessKit's model of editable and selectable text).</summary>
internal sealed class TextRunData
{
    /// <summary>
    /// The line's paragraph, its index among the paragraph's lines, and the run's among the line's: its identity, kept
    /// while it is exposed. A line is one run unless it is longer than a run can be (<c>SemanticTextRuns.MaxCharacters</c>).
    /// </summary>
    public int Paragraph;
    public int Line;
    public int Segment;

    /// <summary>The offset of the line's first character in the owner's text (UTF-16).</summary>
    public int Start;
    public string Text = "";

    /// <summary>
    /// Lengths in document coordinates. Only the first part of a long alternative text occupies a position.
    /// </summary>
    public byte[] Lengths = [];

    /// <summary>Character lengths in the expanded text. Null when identical to <see cref="Lengths"/>.</summary>
    public byte[]? TextLengths;

    /// <summary>Where each character starts along the line, and how wide it is, in the run's coordinates.</summary>
    public float[] Positions = [];
    public float[] Widths = [];

    /// <summary>The indices of the characters that start a word.</summary>
    public byte[] WordStarts = [];
    public int CharacterCount;
    public int WordCount;
    public bool RightToLeft;

    /// <summary>The annotations over the run's text, every one over the whole of it: a line is cut where one starts or ends.</summary>
    public TextAnnotation[] Annotations = [];

    public bool SameAs(TextRunData other)
    {
        if (Start != other.Start || CharacterCount != other.CharacterCount || WordCount != other.WordCount || RightToLeft != other.RightToLeft ||
            !string.Equals(Text, other.Text, StringComparison.Ordinal))
            return false;
        return Lengths.AsSpan(0, CharacterCount).SequenceEqual(other.Lengths.AsSpan(0, CharacterCount)) &&
               TextLengths.AsSpan().SequenceEqual(other.TextLengths) &&
               Positions.AsSpan(0, CharacterCount).SequenceEqual(other.Positions.AsSpan(0, CharacterCount)) &&
               Widths.AsSpan(0, CharacterCount).SequenceEqual(other.Widths.AsSpan(0, CharacterCount)) &&
               WordStarts.AsSpan(0, WordCount).SequenceEqual(other.WordStarts.AsSpan(0, WordCount)) &&
               Annotations.AsSpan().SequenceEqual(other.Annotations);
    }
}
