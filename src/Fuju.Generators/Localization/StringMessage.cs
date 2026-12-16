using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static Fuju.Generators.StringFile;

namespace Fuju.Generators;

internal sealed class StringMessage
{
    internal Dictionary<string, string> Parameters { get; } = new(StringComparer.Ordinal);
    private string? Plural { get; set; }
    internal string Signature => string.Join(", ", Parameters.Select(p => p.Value + " " + p.Key));
    internal string Arguments => string.Join(", ", Parameters.Keys);

    internal static bool Identifier(string word) =>
        SyntaxFacts.IsValidIdentifier(word) && SyntaxFacts.GetKeywordKind(word) == SyntaxKind.None;

    internal static StringMessage Define(string key, Value value)
    {
        if (!Identifier(key) || key.StartsWith("Include_", StringComparison.Ordinal) || key.StartsWith("Custom_", StringComparison.Ordinal) ||
            key is "For" or "Provider" or "Snapshot" or "Languages" or "Install" or "GetType" or "ToString" or
            "Equals" or "GetHashCode" or "ReferenceEquals" or "MemberwiseClone" or "Finalize" or "_locale" or "_language")
            throw new Invalid(value.Location, $"'{key}' cannot be a generated message member");
        var message = new StringMessage();
        if (value.Items.TryGetValue("parameters", out Value? parameters))
        {
            if (parameters.Text is not null)
                throw new Invalid(parameters.Location, "Expected a parameter object");
            foreach (var item in parameters.Items)
            {
                if (!Identifier(item.Key) || item.Key is "_locale" or "_language" or "__choice" or "__custom")
                    throw new Invalid(item.Value.Location, $"Invalid parameter name '{item.Key}'");
                if (item.Value.Text is not ("string" or "int" or "long" or "double" or "decimal"))
                    throw new Invalid(item.Value.Location, $"Unknown type for '{item.Key}'. Use string, int, long, double or decimal");
                message.Parameters.Add(item.Key, item.Value.Text);
            }
        }
        if (value.Items.TryGetValue("plural", out Value? plural))
        {
            if (plural.Text is null || !message.Parameters.TryGetValue(plural.Text, out string? type) || type != "int")
                throw new Invalid(plural.Location, "A plural needs the name of an int parameter");
            message.Plural = plural.Text;
        }
        return message;
    }

    internal static StringMessage Override(Compilation compilation, string key, Value value)
    {
        int dot = key.LastIndexOf('.');
        if (!key.Split('.').All(Identifier))
            throw new Invalid(value.Location, $"Invalid component key '{key}'");
        string type = OverrideClass(key.Substring(0, dot));
        var invoke = compilation.GetTypeByMetadataName(type)?.GetMembers(key.Substring(dot + 1)).OfType<IMethodSymbol>().FirstOrDefault();
        if (invoke is not { IsVirtual: true, Parameters.Length: > 0, ReturnType.SpecialType: SpecialType.System_String } ||
            invoke.Parameters[0].Type.ToDisplayString() != "Fuju.UiLocale")
            throw new Invalid(value.Location, $"Unknown control string '{key}'");
        var message = new StringMessage();
        foreach (IParameterSymbol p in invoke.Parameters.Skip(1))
            message.Parameters.Add(p.Name, p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
        return message;
    }

    internal static string OverrideClass(string component) => "Fuju.Generated." + component.Replace('.', '_') + "Overrides";

    internal string Expression(Value value, string language, bool definition)
    {
        var forms = new Dictionary<string, string>();
        if (value.Text is not null)
            forms.Add("text", Format(value.Text, value.Location));
        foreach (var entry in value.Items)
        {
            if (entry.Key is "parameters" or "plural")
            {
                if (!definition)
                    throw new Invalid(entry.Value.Location, "Declare parameters and the plural selector only in the default language");
                continue;
            }
            if (entry.Value.Text is null || (Plural is null ? entry.Key != "text" :
                entry.Key is not ("zero" or "one" or "two" or "few" or "many" or "other")))
                throw new Invalid(entry.Value.Location, $"Unexpected message field '{entry.Key}'");
            forms.Add(entry.Key, Format(entry.Value.Text, entry.Value.Location));
        }
        if (Plural is null)
        {
            if (!forms.TryGetValue("text", out string? text))
                throw new Invalid(value.Location, "Expected message text");
            return text;
        }
        if (!forms.TryGetValue("other", out string? other))
            throw new Invalid(value.Location, "A plural needs an 'other' form");
        if (forms.Count == 1)
            return other;

        var result = new StringBuilder("global::Fuju.UiLocale.PluralCategory(")
            .Append(Quote(language)).Append(", ").Append(Plural).Append(") switch { ");
        foreach (var form in forms)
        {
            if (form.Key != "other")
                result.Append(Quote(form.Key)).Append(" => ").Append(form.Value).Append(", ");
        }
        return result.Append("_ => ").Append(other).Append(" }").ToString();
    }

    private string Format(string text, Location location)
    {
        var parts = new List<string>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var literal = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is not ('{' or '}'))
                literal.Append(text[i]);
            else if (i + 1 < text.Length && text[i + 1] == text[i])
                literal.Append(text[i++]);
            else
            {
                int end = text.IndexOf('}', i + 1);
                if (text[i] == '}' || end < 0)
                    throw new Invalid(location, "Unmatched brace. Write {{ or }} for a literal brace");
                string name = text.Substring(i + 1, end - i - 1);
                if (!Parameters.TryGetValue(name, out string? type))
                    throw new Invalid(location, $"Unknown parameter '{name}'");
                if (literal.Length > 0)
                {
                    parts.Add(Quote(literal.ToString()));
                    literal.Clear();
                }
                parts.Add(type == "string" ? name : name + ".ToString(global::System.Globalization.CultureInfo.InvariantCulture)");
                used.Add(name);
                i = end;
            }
        }
        foreach (string name in Parameters.Keys)
        {
            if (name != Plural && !used.Contains(name))
                throw new Invalid(location, $"Missing parameter '{{{name}}}'");
        }
        if (literal.Length > 0 || parts.Count == 0)
            parts.Add(Quote(literal.ToString()));
        return string.Join(" + ", parts);
    }

    internal static string Quote(string text) => SymbolDisplay.FormatLiteral(text, quote: true);
}
