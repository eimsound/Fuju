using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Fuju.Generators;

// The schema contains only named objects and string leaves. Keep offsets for editor diagnostics, including
// duplicate keys. The compiler extension targets netstandard2.0 and carries no JSON library into Roslyn.
internal sealed class StringFile(string path, SourceText source, string name, string defaultLanguage, string component)
{
    internal string Name { get; } = name;
    internal string DefaultLanguage { get; } = defaultLanguage;
    internal string Component { get; } = component;
    internal string Language { get; } = Path.GetFileNameWithoutExtension(path);

    internal sealed class Value(Location location, string? text)
    {
        public Location Location { get; } = location;
        public string? Text { get; } = text;
        public Dictionary<string, Value> Items { get; } = new(StringComparer.Ordinal);
    }

    internal sealed class Invalid(Location location, string message) : Exception(message)
    {
        public Location Location { get; } = location;
    }

    internal static StringFile? Read(AdditionalText input, AnalyzerConfigOptions options, CancellationToken token)
    {
        const string prefix = "build_metadata.AdditionalFiles.";
        if (!options.TryGetValue(prefix + "FujuTable", out string? isTable) || isTable != "true")
            return null;
        options.TryGetValue(prefix + "ClassName", out string? name);
        options.TryGetValue(prefix + "DefaultLanguage", out string? language);
        options.TryGetValue(prefix + "Component", out string? owner);
        return new(input.Path, input.GetText(token) ?? SourceText.From(""),
            string.IsNullOrWhiteSpace(name) ? "AppText" : name!, string.IsNullOrWhiteSpace(language) ? "en" : language!, owner ?? "");
    }

    internal Location At(int offset = 0)
    {
        var span = new TextSpan(offset, offset < source.Length ? 1 : 0);
        return Location.Create(path, span, source.Lines.GetLinePositionSpan(span));
    }

    internal Dictionary<string, Value> Parse()
    {
        int pos = 0;
        Value root = Object(ref pos, 0);
        Space(ref pos);
        if (pos != source.Length)
            throw new Invalid(At(pos), "Unexpected content after the string table");
        return root.Items;
    }

    private Value Object(ref int pos, int depth)
    {
        if (depth > 2)
            throw new Invalid(At(pos), "Expected a parameter type");
        var value = new Value(At(pos), null);
        Take(ref pos, '{');
        Space(ref pos);
        if (pos < source.Length && source[pos] == '}')
        {
            pos++;
            return value;
        }

        while (true)
        {
            Space(ref pos);
            Location keyAt = At(pos);
            string key = Quoted(ref pos);
            if (value.Items.ContainsKey(key))
                throw new Invalid(keyAt, $"Duplicate key '{key}'");
            Take(ref pos, ':');
            Space(ref pos);
            value.Items.Add(key, pos < source.Length && source[pos] == '{'
                ? Object(ref pos, depth + 1)
                : new Value(keyAt, Quoted(ref pos)));
            Space(ref pos);
            if (pos < source.Length && source[pos] == '}')
            {
                pos++;
                return value;
            }
            Take(ref pos, ',');
        }
    }

    private void Take(ref int pos, char expected)
    {
        Space(ref pos);
        if (pos >= source.Length || source[pos] != expected)
            throw new Invalid(At(pos), $"Expected '{expected}'");
        pos++;
    }

    private void Space(ref int pos)
    {
        while (pos < source.Length && source[pos] is ' ' or '\t' or '\n' or '\r')
            pos++;
    }

    private string Quoted(ref int pos)
    {
        Take(ref pos, '"');
        var result = new StringBuilder();
        while (pos < source.Length)
        {
            char ch = source[pos++];
            if (ch == '"')
                return result.ToString();
            if (ch < ' ')
                throw new Invalid(At(pos - 1), "Unescaped control character");
            if (ch == '\\')
            {
                if (pos == source.Length)
                    break;
                ch = source[pos++] switch
                {
                    '"' => '"', '\\' => '\\', '/' => '/', 'n' => '\n', 't' => '\t',
                    'r' => '\r', 'b' => '\b', 'f' => '\f', 'u' => Unicode(ref pos),
                    _ => throw new Invalid(At(pos - 1), "Invalid escape in string"),
                };
            }
            result.Append(ch);
        }
        throw new Invalid(At(pos), "Unterminated string");
    }

    private char Unicode(ref int pos)
    {
        int code = 0;
        for (int i = 0; i < 4; i++)
        {
            if (pos == source.Length)
                throw new Invalid(At(pos), "Incomplete Unicode escape");
            char ch = source[pos++];
            int digit = ch switch
            {
                >= '0' and <= '9' => ch - '0',
                >= 'a' and <= 'f' => ch - 'a' + 10,
                >= 'A' and <= 'F' => ch - 'A' + 10,
                _ => throw new Invalid(At(pos - 1), "Expected a hexadecimal digit"),
            };
            code = code * 16 + digit;
        }
        return (char)code;
    }
}
