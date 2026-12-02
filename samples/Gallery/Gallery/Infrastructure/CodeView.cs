using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Gallery;

/// <summary>
/// C# source shown with Visual Studio's colours: rich text spans, selectable (so it can be copied), in a horizontal
/// scroller so that long lines keep their shape.
/// </summary>
public static class CodeView
{
    private static readonly HashSet<string> s_keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "async", "await", "base", "bool", "break", "case", "catch", "char", "class", "const", "continue",
        "default", "delegate", "do", "double", "else", "enum", "event", "false", "finally", "float", "for", "foreach", "get",
        "if", "in", "init", "int", "interface", "internal", "is", "long", "namespace", "new", "null", "object", "operator",
        "out", "override", "params", "partial", "private", "protected", "public", "readonly", "record", "ref", "return",
        "sealed", "set", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "using",
        "var", "virtual", "void", "when", "where", "while", "with", "yield", "nameof", "field", "value", "byte", "required",
    };

    /// <summary>The code view of a piece of source.</summary>
    public static Node Of(string source) =>
        ScrollView(
            Text(Highlight(source)).Font(GalleryTokens.Code).FontSize(12).LineHeight(18).Selectable()
                .AccessibleName("Source code"),
            ScrollAxes.Horizontal)
        .Padding(16, 4, 16, 16)
        .AlignSelf(Align.Stretch)
        .Direction(LayoutDirection.LeftToRight); // C# reads left to right in a right-to-left window too.

    /// <summary>Splits C# source into coloured spans.</summary>
    public static TextSpan[] Highlight(string source)
    {
        var spans = new List<TextSpan>();
        int i = 0;
        int plainStart = 0;

        void Flush(int end)
        {
            if (end > plainStart)
                spans.Add(Span(source[plainStart..end]).Color(GalleryTokens.CodeText));
        }

        void Add(int start, int end, ColorToken color)
        {
            Flush(start);
            spans.Add(Span(source[start..end]).Color(color));
            plainStart = end;
        }

        while (i < source.Length)
        {
            char c = source[i];
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                int end = source.IndexOf('\n', i);
                end = end < 0 ? source.Length : end;
                Add(i, end, GalleryTokens.CodeComment);
                i = end;
            }
            else if (c == '"' || (c == '$' && i + 1 < source.Length && source[i + 1] == '"') || (c == '@' && i + 1 < source.Length && source[i + 1] == '"'))
            {
                int start = i;
                i = source.IndexOf('"', i) + 1;
                while (i < source.Length && source[i] != '"' && source[i] != '\n')
                    i += source[i] == '\\' ? 2 : 1;
                i = Math.Min(source.Length, i + 1);
                Add(start, i, GalleryTokens.CodeString);
            }
            else if (c == '\'')
            {
                int start = i;
                i++;
                while (i < source.Length && source[i] != '\'' && source[i] != '\n')
                    i += source[i] == '\\' ? 2 : 1;
                i = Math.Min(source.Length, i + 1);
                Add(start, i, GalleryTokens.CodeString);
            }
            else if (char.IsDigit(c) && (i == 0 || !char.IsLetterOrDigit(source[i - 1])))
            {
                int start = i;
                while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '.' || source[i] == '_'))
                    i++;
                Add(start, i, GalleryTokens.CodeNumber);
            }
            else if (char.IsLetter(c) || c == '_')
            {
                int start = i;
                while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_'))
                    i++;
                string word = source[start..i];
                if (s_keywords.Contains(word))
                    Add(start, i, GalleryTokens.CodeKeyword);
                else if (char.IsUpper(word[0]) && IsTypeLike(source, start, i))
                    Add(start, i, GalleryTokens.CodeType);
            }
            else
            {
                i++;
            }
        }

        Flush(source.Length);
        return [.. spans];
    }

    /// <summary>
    /// Whether a capitalised word is likely a type: after <c>new</c>, <c>class</c> and the like, before a generic
    /// argument list or a declared name, or inside a generic argument list. A guess, as Visual Studio's colours without a
    /// compiler would be.
    /// </summary>
    private static bool IsTypeLike(string source, int start, int end)
    {
        if (start > 0 && source[start - 1] == '.')
            return false; // A member.
        int before = start - 1;
        while (before >= 0 && source[before] == ' ')
            before--;
        int wordEnd = before + 1;
        while (before >= 0 && char.IsLetter(source[before]))
            before--;
        string previous = source[(before + 1)..wordEnd];
        if (previous is "new" or "class" or "struct" or "record" or "interface" or "enum" or "is" or "as" or "typeof" or "nameof")
            return true;
        if (wordEnd > 0 && source[wordEnd - 1] is '<' or '[' || (wordEnd > 1 && source[wordEnd - 1] == ' ' && source[wordEnd - 2] == ','))
            return true;
        int after = end;
        if (after < source.Length && source[after] == '<')
            return true;
        if (after < source.Length && source[after] == '?')
            after++;
        if (after < source.Length && source[after] == ' ' && after + 1 < source.Length && (char.IsLetter(source[after + 1]) || source[after + 1] == '_'))
        {
            // A declaration's type is followed by a name; a value is followed by a keyword (x switch, x is, x as).
            int next = after + 1;
            while (next < source.Length && (char.IsLetterOrDigit(source[next]) || source[next] == '_'))
                next++;
            return !s_keywords.Contains(source[(after + 1)..next]);
        }

        return false;
    }
}
