using System.Collections.Immutable;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Fuju.Generators;

/// <summary>
/// For each <c>[Modifier]</c> method (the fixed-value form of a modifier) emits the two other forms beside
/// it: one whose last parameter is a tracked <see cref="Func{TResult}"/> and one whose last parameter is a
/// <c>Signal&lt;T&gt;</c>. Both start a <c>PropertyBinding</c> that calls the fixed-value form with each new
/// value, and carry its documentation. A modifier whose value is an enum also gets a condition form, which takes a
/// tracked <c>Func&lt;bool&gt;</c> and the two values to choose between: a delegate over an enum keeps <c>Enum</c>'s
/// formatting and reflection in a Native AOT binary (about 83 KB the first time), a delegate over <c>bool</c> does not.
/// </summary>
/// <remarks>
/// One file is generated per class and source file, so that editing one file of modifiers leaves the
/// output of the others alone. The model holds the method's signature and documentation only; its body
/// can change without regenerating anything. Invalid methods produce no output; the
/// <see cref="ModifierAttributeAnalyzer"/> reports them.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class ModifierGenerator : IIncrementalGenerator
{
    /// <summary>The tracking name of the step that turns a method into its model.</summary>
    public const string ModelStep = "Fuju.Modifier.Model";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<ImmutableArray<ModifierMethod>> methods = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                KnownNames.ModifierAttribute,
                static (node, _) => node is MethodDeclarationSyntax,
                static (context, token) => ModifierMethod.From(context, token))
            .Where(static m => m is not null)
            .Select(static (m, _) => m!)
            .WithTrackingName(ModelStep)
            .Collect();

        context.RegisterSourceOutput(methods, static (output, all) =>
        {
            foreach ((string hint, string source) in ModifierMethod.RenderFiles(all))
                output.AddSource(hint, source);
        });
    }
}

/// <summary>A parameter of a modifier.</summary>
internal sealed record ModifierParameter(string Type, string Name);

/// <summary>What the generator needs to write the other forms of one modifier.</summary>
internal sealed record ModifierMethod(
    Placement Placement,
    string FilePath,
    EquatableArray<string> Usings,
    string Accessibility,
    string Name,
    EquatableArray<string> TypeParameters,
    string Constraints,
    string ReturnType,
    EquatableArray<ModifierParameter> Parameters,
    string Documentation,
    bool GenerateFunction,
    bool GenerateSignal,
    string EnumUnderlying,
    bool GenerateCondition)
{
    public static ModifierMethod? From(GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        if (context.TargetSymbol is not IMethodSymbol method || context.TargetNode is not MethodDeclarationSyntax syntax)
            return null;
        if (ModifierShape.Problem(method) is not null || SourceModel.FirstNonPartialType(method.ContainingType) is not null)
            return null;

        var parameters = new ModifierParameter[method.Parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
            parameters[i] = new ModifierParameter(method.Parameters[i].Type.ToDisplayString(SourceModel.TypeFormat), Escape(method.Parameters[i].Name));

        var typeParameters = new string[method.TypeParameters.Length];
        for (int i = 0; i < typeParameters.Length; i++)
            typeParameters[i] = Escape(method.TypeParameters[i].Name);

        return new ModifierMethod(
            SourceModel.PlacementOf(method.ContainingType, context.SemanticModel, syntax.SpanStart),
            syntax.SyntaxTree.FilePath,
            UsingsOf(syntax, token),
            method.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public ? "public" : "internal",
            Escape(method.Name),
            EquatableArray<string>.From(typeParameters),
            ConstraintsOf(method),
            method.ReturnType.ToDisplayString(SourceModel.TypeFormat),
            EquatableArray<ModifierParameter>.From(parameters),
            DocumentationOf(syntax),
            !ModifierShape.HasHandWritten(method, ModifierShape.Form.Function),
            !ModifierShape.HasHandWritten(method, ModifierShape.Form.Signal),
            ModifierShape.EnumUnderlying(method) ?? "",
            ModifierShape.EnumUnderlying(method) is not null && !ModifierShape.HasHandWrittenCondition(method));
    }

    /// <summary>One file per containing class and source file, in a stable order.</summary>
    public static IEnumerable<(string Hint, string Source)> RenderFiles(ImmutableArray<ModifierMethod> all)
    {
        var groups = all
            .GroupBy(static m => (m.Placement, m.FilePath))
            .OrderBy(static g => g.Key.Placement.Namespace, StringComparer.Ordinal)
            .ThenBy(static g => g.Key.Placement.TypePath, StringComparer.Ordinal)
            .ThenBy(static g => g.Key.FilePath, StringComparer.Ordinal);

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            Placement placement = group.Key.Placement;
            string stem = SourceModel.HintSafe(
                (placement.Namespace.Length > 0 ? placement.Namespace + "." : "") + placement.TypePath + "."
                + Path.GetFileNameWithoutExtension(group.Key.FilePath));
            string hint = stem + ".Modifiers.g.cs";
            for (int n = 2; !used.Add(hint); n++)
                hint = stem + "." + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".Modifiers.g.cs";

            yield return (hint, Render(placement, group.ToArray()));
        }
    }

    private static string Render(Placement placement, ModifierMethod[] methods)
    {
        var sb = new StringBuilder();
        sb.Append("// <auto-generated/>\n");
        sb.Append(placement.NullableEnabled ? "#nullable enable\n" : "#nullable disable\n");
        sb.Append('\n');

        // The source file's usings, so that the documentation's cref attributes bind as they do there.
        foreach (string directive in methods[0].Usings)
            sb.Append(directive).Append('\n');
        if (methods[0].Usings.Length > 0)
            sb.Append('\n');

        // OpenPlacement writes the header again; write the rest by hand.
        if (placement.Namespace.Length > 0)
            sb.Append("namespace ").Append(placement.Namespace).Append(";\n\n");
        string indent = "";
        foreach (ContainingType type in placement.Types)
        {
            sb.Append(indent).Append("partial ").Append(type.Keyword).Append(' ').Append(type.Name).Append('\n');
            sb.Append(indent).Append("{\n");
            indent += "    ";
        }

        bool first = true;
        foreach (ModifierMethod method in methods)
        {
            if (method.GenerateFunction)
            {
                if (!first)
                    sb.Append('\n');
                method.RenderForm(sb, indent, ModifierShape.Form.Function);
                first = false;
            }

            if (method.GenerateSignal)
            {
                if (!first)
                    sb.Append('\n');
                method.RenderForm(sb, indent, ModifierShape.Form.Signal);
                first = false;
            }

            if (method.GenerateCondition)
            {
                if (!first)
                    sb.Append('\n');
                method.RenderCondition(sb, indent);
                first = false;
            }
        }

        SourceModel.ClosePlacement(sb, placement);
        return sb.ToString();
    }

    private void RenderForm(StringBuilder sb, string indent, ModifierShape.Form form)
    {
        int last = Parameters.Length - 1;
        ModifierParameter node = Parameters[0];
        ModifierParameter value = Parameters[last];
        string valueType = form == ModifierShape.Form.Function
            ? "global::System.Func<" + value.Type + ">"
            : "global::Fuju.Signal<" + value.Type + ">";

        foreach (string line in DocumentationFor(form, value.Name))
            sb.Append(indent).Append("/// ").Append(line).Append('\n');

        string typeArguments = TypeParameters.Length == 0 ? "" : "<" + string.Join(", ", TypeParameters) + ">";
        sb.Append(indent).Append(Accessibility).Append(" static ").Append(ReturnType).Append(' ').Append(Name).Append(typeArguments).Append('(');
        sb.Append("this ").Append(node.Type).Append(' ').Append(node.Name);
        for (int i = 1; i < last; i++)
            sb.Append(", ").Append(Parameters[i].Type).Append(' ').Append(Parameters[i].Name);
        sb.Append(", ").Append(valueType).Append(' ').Append(value.Name).Append(')');
        sb.Append(Constraints).Append('\n');

        // The lambda passes the node back in, so it captures nothing unless fixed values come before the
        // changing one; a static lambda's delegate is cached.
        sb.Append(indent).Append("{\n");
        sb.Append(indent).Append("    global::Fuju.PropertyBinding.Start<").Append(value.Type).Append(">(")
          .Append(node.Name).Append(", ").Append(value.Name).Append(", ")
          .Append(last > 1 ? "" : "static ").Append("(__node, __value) => ")
          .Append(Name).Append(typeArguments).Append("((").Append(node.Type).Append(")__node");
        for (int i = 1; i < last; i++)
            sb.Append(", ").Append(Parameters[i].Name);
        sb.Append(", __value));\n");
        sb.Append(indent).Append("    return ").Append(node.Name).Append(";\n");
        sb.Append(indent).Append("}\n");
    }

    /// <summary>
    /// The condition form of an enum-valued modifier: <c>X(node, fixed..., Func&lt;bool&gt; when, TEnum value, TEnum otherwise)</c>.
    /// The two values are captured as their underlying integers and the binding is over <c>bool</c>, so no delegate
    /// over the enum is created.
    /// </summary>
    private void RenderCondition(StringBuilder sb, string indent)
    {
        int last = Parameters.Length - 1;
        ModifierParameter node = Parameters[0];
        ModifierParameter value = Parameters[last];
        string when = Unique("when");
        string otherwise = Unique("otherwise");

        foreach (string line in DocumentationFor(null, value.Name, when, otherwise))
            sb.Append(indent).Append("/// ").Append(line).Append('\n');

        string typeArguments = TypeParameters.Length == 0 ? "" : "<" + string.Join(", ", TypeParameters) + ">";
        sb.Append(indent).Append(Accessibility).Append(" static ").Append(ReturnType).Append(' ').Append(Name).Append(typeArguments).Append('(');
        sb.Append("this ").Append(node.Type).Append(' ').Append(node.Name);
        for (int i = 1; i < last; i++)
            sb.Append(", ").Append(Parameters[i].Type).Append(' ').Append(Parameters[i].Name);
        sb.Append(", global::System.Func<bool> ").Append(when);
        sb.Append(", ").Append(value.Type).Append(' ').Append(value.Name);
        sb.Append(", ").Append(value.Type).Append(' ').Append(otherwise).Append(')');
        sb.Append(Constraints).Append('\n');

        sb.Append(indent).Append("{\n");
        sb.Append(indent).Append("    ").Append(EnumUnderlying).Append(" __on = (").Append(EnumUnderlying).Append(')').Append(value.Name)
          .Append(", __off = (").Append(EnumUnderlying).Append(')').Append(otherwise).Append(";\n");
        sb.Append(indent).Append("    global::Fuju.PropertyBinding.Start<bool>(").Append(node.Name).Append(", ").Append(when)
          .Append(", (__node, __value) => ").Append(Name).Append(typeArguments).Append("((").Append(node.Type).Append(")__node");
        for (int i = 1; i < last; i++)
            sb.Append(", ").Append(Parameters[i].Name);
        sb.Append(", (").Append(value.Type).Append(")(__value ? __on : __off)));\n");
        sb.Append(indent).Append("    return ").Append(node.Name).Append(";\n");
        sb.Append(indent).Append("}\n");
    }

    /// <summary>A parameter name that no parameter of the fixed form has.</summary>
    private string Unique(string name)
    {
        foreach (ModifierParameter parameter in Parameters)
        {
            if (parameter.Name == name)
                return Unique(name + "_");
        }

        return name;
    }

    private IEnumerable<string> DocumentationFor(ModifierShape.Form form, string valueName) => DocumentationFor((ModifierShape.Form?)form, valueName, "", "");

    private IEnumerable<string> DocumentationFor(ModifierShape.Form? form, string valueName, string when, string otherwise)
    {
        if (Documentation.Length == 0)
            return [];

        string note = form == ModifierShape.Form.Function
            ? "This form takes a tracked function: <paramref name=\"" + valueName + "\"/> is called now and again whenever state it read changes, until the scope it is called in (the component, <c>Show</c> branch or <c>For</c> item being built) ends."
              + (EnumUnderlying.Length > 0 ? " A function that returns an enum keeps <c>Enum</c>'s formatting and reflection in a Native AOT application (about 83 KB the first time); to choose between two values, the form that takes a condition costs nothing of the kind." : "")
            : form == ModifierShape.Form.Signal
            ? "This form follows a <see cref=\"global::Fuju.Signal{T}\"/>: the value of <paramref name=\"" + valueName + "\"/> is applied now and again whenever it changes, until the scope it is called in (the component, <c>Show</c> branch or <c>For</c> item being built) ends."
              + (EnumUnderlying.Length > 0 ? " A signal of an enum compares its values through <c>EqualityComparer</c>, which keeps <c>Enum</c>'s formatting and reflection in a Native AOT application (about 83 KB the first time); to choose between two values, the form that takes a condition costs nothing of the kind." : "")
            : "This form chooses by a tracked condition: <paramref name=\"" + valueName + "\"/> while <paramref name=\"" + when + "\"/> returns true and <paramref name=\"" + otherwise + "\"/> while it returns false, called now and again whenever state it read changes, until the scope it is called in (the component, <c>Show</c> branch or <c>For</c> item being built) ends. Unlike the form that takes a function returning the value, it creates no delegate over the enum, so it adds nothing to a Native AOT binary beyond the binding.";

        string text;
        try
        {
            XElement doc = XElement.Parse("<doc>" + Documentation + "</doc>", LoadOptions.PreserveWhitespace);
            XElement para = XElement.Parse("<para>" + note + "</para>", LoadOptions.PreserveWhitespace);
            if (form is null)
            {
                // The condition and the second value: documented around the value's own parameter, if it has one.
                XElement? valueParam = null;
                foreach (XElement param in doc.Elements("param"))
                {
                    if ((string?)param.Attribute("name") == valueName)
                        valueParam = param;
                }

                if (valueParam is not null)
                {
                    valueParam.AddBeforeSelf(new XElement("param", new XAttribute("name", when), "The tracked condition."), "\n");
                    valueParam.AddAfterSelf("\n", new XElement("param", new XAttribute("name", otherwise), "The value while the condition does not hold."));
                }
            }

            if (doc.Element("remarks") is { } remarks)
            {
                remarks.Add(para);
            }
            else
            {
                var added = new XElement("remarks", para);
                if (doc.Element("summary") is { } summary)
                    summary.AddAfterSelf("\n", added);
                else
                    doc.AddFirst(added, "\n");
            }

            var sb = new StringBuilder();
            foreach (XNode content in doc.Nodes())
                sb.Append(content.ToString(SaveOptions.DisableFormatting));
            text = sb.ToString();
        }
        catch (System.Xml.XmlException)
        {
            // Malformed documentation is carried over as written; the compiler reports it on the original.
            text = Documentation;
        }

        return text.Replace("\r\n", "\n").Trim('\n').Split('\n');
    }

    /// <summary>The documentation comment's text with the <c>///</c> markers removed.</summary>
    private static string DocumentationOf(MethodDeclarationSyntax syntax)
    {
        var sb = new StringBuilder();
        foreach (SyntaxTrivia trivia in syntax.GetLeadingTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia))
                continue;
            foreach (string raw in trivia.ToFullString().Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimStart();
                if (!line.StartsWith("///", StringComparison.Ordinal))
                    continue;
                line = line.Substring(3);
                if (line.StartsWith(" ", StringComparison.Ordinal))
                    line = line.Substring(1);
                sb.Append(line).Append('\n');
            }
        }

        return sb.ToString().TrimEnd('\n');
    }

    private static EquatableArray<string> UsingsOf(SyntaxNode syntax, CancellationToken token)
    {
        var usings = new List<string>();
        if (syntax.SyntaxTree.GetRoot(token) is CompilationUnitSyntax unit)
        {
            foreach (UsingDirectiveSyntax directive in unit.Usings)
            {
                if (directive.GlobalKeyword.IsKind(SyntaxKind.None))
                    usings.Add(directive.ToString());
            }
        }

        for (SyntaxNode? node = syntax.Parent; node is not null; node = node.Parent)
        {
            if (node is BaseNamespaceDeclarationSyntax ns)
            {
                foreach (UsingDirectiveSyntax directive in ns.Usings)
                    usings.Add(directive.ToString());
            }
        }

        return EquatableArray<string>.From(usings);
    }

    private static string ConstraintsOf(IMethodSymbol method)
    {
        var sb = new StringBuilder();
        foreach (ITypeParameterSymbol parameter in method.TypeParameters)
        {
            var parts = new List<string>();
            if (parameter.HasReferenceTypeConstraint)
                parts.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
            else if (parameter.HasUnmanagedTypeConstraint)
                parts.Add("unmanaged");
            else if (parameter.HasValueTypeConstraint)
                parts.Add("struct");
            else if (parameter.HasNotNullConstraint)
                parts.Add("notnull");
            foreach (ITypeSymbol type in parameter.ConstraintTypes)
                parts.Add(type.ToDisplayString(SourceModel.TypeFormat));
            if (parameter.HasConstructorConstraint)
                parts.Add("new()");
            if (parts.Count > 0)
                sb.Append(" where ").Append(Escape(parameter.Name)).Append(" : ").Append(string.Join(", ", parts));
        }

        return sb.ToString();
    }

    private static string Escape(string name) =>
        SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;
}
