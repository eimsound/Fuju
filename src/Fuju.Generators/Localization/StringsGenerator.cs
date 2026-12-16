using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using static Fuju.Generators.StringFile;
using static Fuju.Generators.StringMessage;

namespace Fuju.Generators;

/// <summary>Compiles the application's FujuStrings files and each component's own typed string table.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class StringsGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var inputs = context.AdditionalTextsProvider.Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (pair, token) => Read(pair.Left, pair.Right.GetOptions(pair.Left), token))
            .Where(static file => file is not null).Select(static (file, _) => file!).Collect();
        var selection = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) =>
            provider.GlobalOptions.TryGetValue("build_property._FujuControlLanguages", out string? list) ? list : "");
        context.RegisterSourceOutput(inputs.Combine(selection).Combine(context.CompilationProvider), static (output, input) =>
        {
            if (input.Left.Left.IsEmpty)
                return;
            try
            {
                Generate(input.Left.Left, input.Left.Right, input.Right, output);
            }
            catch (Invalid error)
            {
                output.ReportDiagnostic(Diagnostic.Create(Descriptors.InvalidStrings, error.Location, error.Message));
            }
        });
    }

    private static void Generate(ImmutableArray<StringFile> files, string selection, Compilation compilation, SourceProductionContext output)
    {
        bool hasApp = false;
        foreach (var group in files.GroupBy(f => f.Name, StringComparer.Ordinal))
        {
            StringFile first = group.First();
            if (!first.Name.Split('.').All(Identifier) || (first.Component.Length != 0 && !first.Component.Split('.').All(Identifier)))
                throw new Invalid(first.At(), "ClassName and Component must be valid, optionally qualified C# names");
            if (first.Component.Length == 0 && hasApp)
                throw new Invalid(first.At(), "Only one application string table can select the interface language");
            hasApp |= first.Component.Length == 0;
            var sources = new SortedDictionary<string, StringFile>(StringComparer.OrdinalIgnoreCase);
            var tables = new Dictionary<string, Dictionary<string, Value>>(StringComparer.OrdinalIgnoreCase);
            foreach (StringFile file in group)
            {
                output.CancellationToken.ThrowIfCancellationRequested();
                if (!Regex.IsMatch(file.Language, @"^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8})*$") || file.Language.Length > 35)
                    throw new Invalid(file.At(), $"Use a language tag as the file name instead of '{file.Language}'");
                if (file.DefaultLanguage != first.DefaultLanguage || file.Component != first.Component)
                    throw new Invalid(file.At(), "All files of a table need the same DefaultLanguage and Component");
                if (sources.ContainsKey(file.Language))
                    throw new Invalid(file.At(), $"Duplicate language '{file.Language}' in {first.Name}");
                sources.Add(file.Language, file);
                tables.Add(file.Language, file.Parse());
            }
            if (!sources.TryGetValue(first.DefaultLanguage, out StringFile? basis))
                throw new Invalid(first.At(), $"No '{first.DefaultLanguage}.json' for DefaultLanguage in {first.Name}");

            var members = new SortedDictionary<string, StringMessage>(StringComparer.Ordinal);
            string simpleName = first.Name.Split('.').Last();
            foreach (var pair in tables[basis.Language])
            {
                if (pair.Key.Contains("."))
                    continue;
                if (pair.Key == simpleName)
                    throw new Invalid(pair.Value.Location, "A string cannot have the same name as its table");
                members.Add(pair.Key, Define(pair.Key, pair.Value));
            }

            var overrides = new SortedDictionary<string, StringMessage>(StringComparer.Ordinal);
            var expressions = new Dictionary<string, Dictionary<string, string>>();
            foreach (StringFile file in sources.Values)
            {
                var strings = tables[file.Language];
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var pair in strings)
                {
                    if (!members.TryGetValue(pair.Key, out StringMessage? message))
                    {
                        if (first.Component.Length != 0 || !pair.Key.Contains("."))
                            throw new Invalid(pair.Value.Location, $"'{pair.Key}' is not in {basis.Language}.json");
                        overrides[pair.Key] = message = Override(compilation, pair.Key, pair.Value);
                    }
                    values.Add(pair.Key, message.Expression(pair.Value, file.Language, file == basis && members.ContainsKey(pair.Key)));
                }
                expressions[file.Language] = values;
            }

            var tags = new[] { basis.Language }.Concat(sources.Keys.Where(s => s != basis.Language)).ToArray();
            foreach (string lang in tags)
            {
                if (first.Component.Length == 0 && selection.Length > 0 && lang != "en" && !selection.Split(',').Any(s => Matches(s.Trim(), lang)))
                    output.ReportDiagnostic(Diagnostic.Create(Descriptors.TrimmedLanguage, sources[lang].At(), lang));
                foreach (string key in members.Keys)
                {
                    if (expressions[lang].ContainsKey(key))
                        continue;
                    string fallback = Parent(lang, key, expressions) ?? basis.Language;
                    output.ReportDiagnostic(Diagnostic.Create(Descriptors.MissingString, sources[lang].At(), key, lang, fallback));
                    expressions[lang][key] = expressions[fallback][key];
                }
            }

            output.AddSource(first.Name + ".g.cs", Render(first, tags, members, overrides, expressions));
        }
    }

    private static string Script(string tag) => tag.ToLowerInvariant() switch
    {
        "zh" or "zh-cn" or "zh-sg" => "zh-Hans",
        "zh-hk" or "zh-tw" or "zh-mo" => "zh-Hant",
        _ => tag,
    };

    private static bool Matches(string requested, string language)
    {
        string left = Script(requested), right = Script(language);
        return left.Equals(right, StringComparison.OrdinalIgnoreCase) ||
            left.StartsWith(right + "-", StringComparison.OrdinalIgnoreCase) ||
            right.StartsWith(left + "-", StringComparison.OrdinalIgnoreCase);
    }

    private static string? Parent(string lang, string key, Dictionary<string, Dictionary<string, string>> expressions)
    {
        while (lang.LastIndexOf('-') is int dash && dash >= 0)
        {
            string script = Script(lang);
            if (script != lang && expressions.TryGetValue(script, out var parent) && parent.ContainsKey(key))
                return script;
            lang = lang.Substring(0, dash);
            if (expressions.TryGetValue(lang, out var table) && table.ContainsKey(key))
                return lang;
        }
        return null;
    }

    private static string Render(StringFile table, string[] tags, SortedDictionary<string, StringMessage> members,
        SortedDictionary<string, StringMessage> overrides, Dictionary<string, Dictionary<string, string>> expressions)
    {
        var source = new StringBuilder("// <auto-generated/>\n#nullable enable\n");
        int dot = table.Name.LastIndexOf('.');
        bool component = table.Component.Length > 0;
        if (component)
        {
            // Each referenced package declares the signatures its consumers can override. The generator
            // reads them from the reference assembly, so it need not copy component JSON into the app.
            string type = OverrideClass(table.Component).Split('.').Last();
            source.AppendLine("namespace Fuju.Generated {")
                .AppendLine("/// <summary>Optional application translations supplied by the FujuStrings generator.</summary>")
                .AppendLine("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]")
                .Append("public abstract class ").Append(type).AppendLine(" {")
                .AppendLine("/// <summary>The overrides installed by the generated application table.</summary>")
                .Append("public static ").Append(type).AppendLine("? Provider { get; set; }");
            foreach (var entry in members)
            {
                string extra = entry.Value.Parameters.Count == 0 ? "" : ", " + entry.Value.Signature;
                source.Append("/// <summary>Overrides ").Append(entry.Key).AppendLine(", or returns null to use the component translation.</summary>")
                    .Append("public virtual string? ").Append(entry.Key).Append("(global::Fuju.UiLocale __choice")
                    .Append(extra).AppendLine(") => null;");
            }
            source.AppendLine("} }");
        }
        if (dot >= 0)
            source.Append("namespace ").Append(table.Name.Substring(0, dot)).AppendLine(" {");
        source.Append("internal static class ").Append(table.Name.Substring(dot + 1)).AppendLine(" {");
        if (component)
        {
            foreach (string tag in tags.Skip(1))
            {
                string feature = Quote("Fuju.Language." + tag);
                source.Append("[global::System.Diagnostics.CodeAnalysis.FeatureSwitchDefinition(").Append(feature).AppendLine(")]")
                    .Append("private static bool ").Append(Switch(tag)).Append(" { get; } = !global::System.AppContext.TryGetSwitch(")
                    .Append(feature).AppendLine(", out bool on) || on;");
            }
        }

        source.Append("private static readonly string[] Languages = [").Append(Quote(tags[0]));
        foreach (string lang in tags.Skip(1))
        {
            source.Append(", ");
            if (component)
                source.Append(Switch(lang)).Append(" ? ").Append(Quote(lang)).Append(" : \"\"");
            else
                source.Append(Quote(lang));
        }
        source.AppendLine("];");
        if (!component)
            Install(source, overrides, tags, expressions);

        source.AppendLine("public static Snapshot For(global::Fuju.UiLocale locale) => new Snapshot(locale);");
        foreach (var entry in members)
        {
            bool method = entry.Value.Parameters.Count != 0;
            source.Append("public static string ").Append(entry.Key).Append(method ? "(" + entry.Value.Signature + ")" : "")
                .Append(" => For(global::Fuju.UiLocale.Current).").Append(entry.Key)
                .AppendLine(method ? "(" + entry.Value.Arguments + ");" : ";");
        }

        source.AppendLine("public readonly struct Snapshot {")
            .AppendLine("private readonly string? _language;");
        if (component)
            source.AppendLine("private readonly global::Fuju.UiLocale? _locale;");
        source.AppendLine("internal Snapshot(global::Fuju.UiLocale locale) {")
            .AppendLine("_language = locale.MatchLanguage(Languages, Languages[0]);");
        if (component)
            source.AppendLine("_locale = locale;");
        source.AppendLine("}");
        foreach (var entry in members)
        {
            bool method = entry.Value.Parameters.Count != 0;
            string key = entry.Key;
            source.Append("public string ").Append(key).AppendLine(method ? "(" + entry.Value.Signature + ") {" : " { get {");
            if (component)
                source.Append("if (_locale is { } __choice && global::").Append(OverrideClass(table.Component)).Append(".Provider?.")
                    .Append(key).Append("(__choice").Append(method ? ", " + entry.Value.Arguments : "")
                    .AppendLine(") is { } __custom) return __custom;");
            source.AppendLine("return _language switch {");
            foreach (string lang in tags.Skip(1))
            {
                string expression = expressions[lang][key];
                if (expression == expressions[tags[0]][key])
                    continue;
                source.Append(Quote(lang)).Append(component ? " when " + Switch(lang) : "")
                    .Append(" => ").Append(expression).AppendLine(",");
            }
            source.Append("_ => ").Append(expressions[tags[0]][key]).AppendLine(" };").AppendLine(method ? "}" : "} }");
        }
        source.AppendLine("} }");
        if (dot >= 0)
            source.AppendLine("}");
        return source.ToString();
    }

    private static void Install(StringBuilder source, SortedDictionary<string, StringMessage> overrides, string[] tags,
        Dictionary<string, Dictionary<string, string>> expressions)
    {
        source.AppendLine("[global::System.Runtime.CompilerServices.ModuleInitializer]")
            .AppendLine("internal static void Install() {")
            .AppendLine("global::Fuju.Generation.ApplicationLanguages.Install(Languages);");
        var groups = overrides.GroupBy(entry => OverrideClass(entry.Key.Substring(0, entry.Key.LastIndexOf('.')))).ToArray();
        foreach (var group in groups)
        {
            source.Append("global::").Append(group.Key).Append(".Provider = new Custom_")
                .Append(group.Key.Split('.').Last()).AppendLine("();");
        }
        source.AppendLine("}");
        foreach (var group in groups)
        {
            source.Append("private sealed class Custom_").Append(group.Key.Split('.').Last()).Append(" : global::")
                .Append(group.Key).AppendLine(" {");
            foreach (var entry in group)
            {
                int dot = entry.Key.LastIndexOf('.');
                source.Append("public override string? ").Append(entry.Key.Substring(dot + 1))
                    .Append("(global::Fuju.UiLocale __choice").Append(entry.Value.Parameters.Count == 0 ? "" : ", " + entry.Value.Signature)
                    .AppendLine(") => __choice.MatchLanguage(Languages, string.Empty) switch {");
                foreach (string tag in tags)
                {
                    string? present = expressions[tag].ContainsKey(entry.Key) ? tag : Parent(tag, entry.Key, expressions);
                    if (present is not null)
                        source.Append(Quote(tag)).Append(" => ").Append(expressions[present][entry.Key]).AppendLine(",");
                }
                source.AppendLine("_ => null };");
            }
            source.AppendLine("}");
        }
    }

    private static string Switch(string tag) => "Include_" + tag.Replace('-', '_');
}
