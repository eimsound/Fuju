using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The content of a selection as it is copied: plain text, built by appending, and other formats by MIME type
/// (<c>text/html</c>, <c>text/markdown</c>). <see cref="SelectionArea.GetContent"/> fills one; a participant
/// (<see cref="ISelectionParticipant.GetContent"/>) and a container that supplies its own content
/// (<c>.SelectionContent(...)</c>) write into it. It can be cleared and filled again.
/// </summary>
public sealed class SelectionContent
{
    private char[] _text = new char[64];
    private int _length;
    private string[] _types = [];
    private string[] _data = [];
    private int _count;

    /// <summary>The length of the plain text so far, in UTF-16 code units.</summary>
    public int Length => _length;

    /// <summary>Appends plain text.</summary>
    public void Append(ReadOnlySpan<char> text)
    {
        if (_length + text.Length > _text.Length)
            Array.Resize(ref _text, Math.Max(_length + text.Length, _text.Length * 2));
        text.CopyTo(_text.AsSpan(_length));
        _length += text.Length;
    }

    /// <summary>Sets a format besides the plain text, replacing what it held.</summary>
    /// <param name="mimeType">Its MIME type, such as <c>text/html</c> or <c>text/markdown</c>.</param>
    /// <param name="data">Its data.</param>
    public void Set(string mimeType, string data)
    {
        ArgumentException.ThrowIfNullOrEmpty(mimeType);
        ArgumentNullException.ThrowIfNull(data);
        for (int i = 0; i < _count; i++)
        {
            if (string.Equals(_types[i], mimeType, StringComparison.OrdinalIgnoreCase))
            {
                _data[i] = data;
                return;
            }
        }

        if (_count == _types.Length)
        {
            Array.Resize(ref _types, Math.Max(2, _count * 2));
            Array.Resize(ref _data, _types.Length);
        }

        _types[_count] = mimeType;
        _data[_count++] = data;
    }

    /// <summary>The data of a format other than plain text, or <see langword="null"/> if none was set.</summary>
    /// <param name="mimeType">The MIME type, compared without regard to case.</param>
    public string? Get(string mimeType)
    {
        for (int i = 0; i < _count; i++)
        {
            if (string.Equals(_types[i], mimeType, StringComparison.OrdinalIgnoreCase))
                return _data[i];
        }

        return null;
    }

    /// <summary>The plain text so far.</summary>
    public string GetText() => new(_text, 0, _length);

    /// <summary>Empties it, plain text and formats.</summary>
    public void Clear()
    {
        _length = 0;
        Array.Clear(_types, 0, _count);
        Array.Clear(_data, 0, _count);
        _count = 0;
    }

    /// <summary>Whether it holds no plain text and no other format.</summary>
    internal bool IsEmpty => _length == 0 && _count == 0;

    /// <summary>Drops plain text after a length: a separator written before content that turned out empty.</summary>
    internal void Truncate(int length) => _length = Math.Min(_length, length);

    /// <summary>The plain text and the formats, for the clipboard.</summary>
    internal ClipboardContent ToClipboard()
    {
        var content = new ClipboardContent(GetText());
        for (int i = 0; i < _count; i++)
            content.Set(_types[i], _data[i]);
        return content;
    }
}

/// <summary>
/// The part of a selection that lies inside a container that supplies its own content (<c>.SelectionContent(...)</c>):
/// whether its whole subtree is selected, and otherwise the first and the last selected participants with their
/// positions.
/// </summary>
public readonly struct SelectionPart : IEquatable<SelectionPart>
{
    /// <summary>Describes a part of a selection.</summary>
    public SelectionPart(Node container, bool isWhole, Node startNode, int startOffset, Node endNode, int endOffset)
    {
        Container = container;
        IsWhole = isWhole;
        StartNode = startNode;
        StartOffset = startOffset;
        EndNode = endNode;
        EndOffset = endOffset;
    }

    /// <summary>The container asked for its content.</summary>
    public Node Container { get; }

    /// <summary>Whether everything in the container is selected.</summary>
    public bool IsWhole { get; }

    /// <summary>The first participant in the container that is selected: a text node, or a node with a participant attached.</summary>
    public Node StartNode { get; }

    /// <summary>Where the selection starts in <see cref="StartNode"/>: an index of a text's <see cref="TextNode.Content"/>, or a participant's position.</summary>
    public int StartOffset { get; }

    /// <summary>The last participant in the container that is selected.</summary>
    public Node EndNode { get; }

    /// <summary>Where the selection ends in <see cref="EndNode"/>.</summary>
    public int EndOffset { get; }

    /// <inheritdoc/>
    public bool Equals(SelectionPart other) =>
        ReferenceEquals(Container, other.Container) && IsWhole == other.IsWhole && ReferenceEquals(StartNode, other.StartNode) &&
        StartOffset == other.StartOffset && ReferenceEquals(EndNode, other.EndNode) && EndOffset == other.EndOffset;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SelectionPart other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Container, IsWhole, StartNode, StartOffset, EndNode, EndOffset);

    /// <summary>Whether two parts are the same.</summary>
    public static bool operator ==(SelectionPart left, SelectionPart right) => left.Equals(right);

    /// <summary>Whether two parts differ.</summary>
    public static bool operator !=(SelectionPart left, SelectionPart right) => !left.Equals(right);
}
