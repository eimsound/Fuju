using System.Text;
using Fuju.Typography;

namespace Fuju;

/// <summary>
/// An application value with alternative text for copying and screen readers.
/// The same token can occur any number of times in an <see cref="InlineDocument"/>.
/// </summary>
public sealed class InlineToken
{
    /// <summary>Creates a token.</summary>
    /// <param name="value">The value to keep by reference. An immutable record is a good choice.</param>
    /// <param name="alternativeText">A nonempty, single-line description.</param>
    public InlineToken(object value, string alternativeText)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrEmpty(alternativeText);
        foreach (char c in alternativeText)
        {
            if (TextSource.IsSeparator(c))
                throw new ArgumentException("The alternative text must be on one line.", nameof(alternativeText));
        }

        Value = value;
        AlternativeText = alternativeText;
    }

    /// <summary>The application's value.</summary>
    public object Value { get; }

    /// <summary>The text that stands for the object in plain text and to assistive technology.</summary>
    public string AlternativeText { get; }
}

/// <summary>A run of text or one token in an <see cref="InlineFragment"/>.</summary>
public sealed class InlineSegment
{
    private InlineSegment(string text, InlineToken? token)
    {
        Text = text;
        Token = token;
    }

    /// <summary>The text, or the object's alternative text.</summary>
    public string Text { get; }

    /// <summary>The token, or null for a run of text.</summary>
    public InlineToken? Token { get; }

    /// <summary>A run of text.</summary>
    public static InlineSegment FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new InlineSegment(text, null);
    }

    /// <summary>An object.</summary>
    public static InlineSegment FromToken(InlineToken token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return new InlineSegment(token.AlternativeText, token);
    }
}

/// <summary>
/// An immutable sequence of text and tokens. A fragment keeps the values and alternative text independently of
/// the document and its views. Each insertion creates new occurrences.
/// </summary>
/// <remarks>
/// Adjacent runs of text become one segment and empty ones are left out. Line breaks are stored as <c>\n</c>, as in a
/// document.
/// </remarks>
public sealed class InlineFragment
{
    /// <summary>The character that holds an object's place in a document's text.</summary>
    internal const char Placeholder = '\uFFFC';

    private readonly InlineSegment[] _segments;

    /// <summary>Creates a fragment from its parts.</summary>
    public InlineFragment(params InlineSegment[] segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        var kept = new List<InlineSegment>(segments.Length);
        for (int i = 0; i < segments.Length; i++)
        {
            InlineSegment segment = segments[i];
            ArgumentNullException.ThrowIfNull(segment, nameof(segments));
            if (segment.Token is not null)
            {
                kept.Add(segment);
                continue;
            }

            string text = segment.Text;
            if (i + 1 < segments.Length && segments[i + 1] is { Token: null })
            {
                var run = new StringBuilder(text);
                while (i + 1 < segments.Length && segments[i + 1] is { Token: null } next)
                {
                    run.Append(next.Text);
                    i++;
                }

                text = run.ToString();
            }

            if (text.Length > 0)
                kept.Add(InlineSegment.FromText(NormalizeLineBreaks(text)));
        }

        _segments = kept.ToArray();
        Segments = Array.AsReadOnly(_segments);
        foreach (InlineSegment segment in _segments)
            Length += segment.Token is null ? segment.Text.Length : 1;
    }

    /// <summary>A fragment with nothing in it.</summary>
    public static InlineFragment Empty { get; } = new();

    /// <summary>The parts, in order.</summary>
    public IReadOnlyList<InlineSegment> Segments { get; }

    /// <summary>The length in UTF-16 code units, counting each token as one.</summary>
    public int Length { get; }

    /// <summary>The text, with each object's alternative text in its place.</summary>
    public string ToPlainText()
    {
        if (_segments.Length == 1)
            return _segments[0].Text;
        var text = new StringBuilder();
        foreach (InlineSegment segment in _segments)
            text.Append(segment.Text);
        return text.ToString();
    }

    /// <summary>
    /// The text a document stores for the fragment, with a new occurrence of each token at its placeholder. On a single
    /// line, code drops line breaks and paste turns interior line breaks into spaces.
    /// </summary>
    internal string Flatten(bool singleLine, bool paste, out InlineMark[]? inlines)
    {
        inlines = null;
        int tokens = 0;
        foreach (InlineSegment segment in _segments)
        {
            if (segment.Token is not null)
                tokens++;
        }

        if (tokens == 0 && !singleLine)
            return ToPlainText();

        if (tokens > 0)
            inlines = new InlineMark[tokens];
        var text = new StringBuilder(Length);
        int mark = 0;
        for (int i = 0; i < _segments.Length; i++)
        {
            InlineSegment segment = _segments[i];
            if (segment.Token is { } token)
            {
                inlines![mark++] = new InlineMark(text.Length, new InlineOccurrence(token));
                text.Append(Placeholder);
            }
            else if (!singleLine)
            {
                text.Append(segment.Text);
            }
            else
            {
                ReadOnlySpan<char> run = segment.Text;
                if (i == _segments.Length - 1)
                    run = run.TrimEnd('\n');
                foreach (char c in run)
                {
                    if (c != '\n')
                        text.Append(c);
                    else if (paste)
                        text.Append(' ');
                }
            }
        }

        return text.ToString();
    }

    private static string NormalizeLineBreaks(string text)
    {
        int at = 0;
        while (at < text.Length && (text[at] == '\n' || !TextSource.IsSeparator(text[at])))
            at++;
        if (at == text.Length)
            return text;
        var normalized = new StringBuilder(text.Length).Append(text, 0, at);
        for (; at < text.Length; at++)
        {
            char c = text[at];
            if (c == '\r' && at + 1 < text.Length && text[at + 1] == '\n')
                at++;
            normalized.Append(TextSource.IsSeparator(c) ? '\n' : c);
        }

        return normalized.ToString();
    }
}
