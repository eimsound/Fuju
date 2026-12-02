using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Fuju.Generators;

/// <summary>
/// Implements each <c>[State]</c> partial property with the hand-written body,
/// <c>get =&gt; Get(ref field); set =&gt; Set(ref field, value);</c>, one file per property. A property of an enum type
/// (or a nullable one) compares with <c>!=</c> and reports with <c>Changed</c> instead of calling <c>Set</c>: the generic
/// <c>Set</c> compares through <c>EqualityComparer&lt;T&gt;.Default</c>, which for an enum keeps the boxed enum and with it
/// <c>Enum</c>'s formatting and reflection, about 80 KB in a Native AOT application that has no other boxed enum.
/// </summary>
/// <remarks>
/// The model of a property holds only its declaration (modifiers, type, name, accessor modifiers), so an edit
/// anywhere else, including the component's <c>Build()</c>, leaves the output cached and the generated file
/// untouched: Hot Reload sees no change in generated code. Invalid declarations produce no output; the
/// <see cref="StateAttributeAnalyzer"/> reports them.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class StateGenerator : IIncrementalGenerator
{
    /// <summary>The tracking name of the step that turns a declaration into its model.</summary>
    public const string ModelStep = "Fuju.State.Model";

    /// <summary>Whether a syntax tree is one this generator produced.</summary>
    internal static bool IsGeneratedPath(string path) =>
        path.IndexOf(nameof(StateGenerator), StringComparison.Ordinal) >= 0 && path.EndsWith(".State.g.cs", StringComparison.Ordinal);

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<StateProperty> properties = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                KnownNames.StateAttribute,
                static (node, _) => node is PropertyDeclarationSyntax,
                static (context, _) => StateProperty.From(context))
            .Where(static p => p is not null)
            .Select(static (p, _) => p!)
            .WithTrackingName(ModelStep);

        context.RegisterSourceOutput(properties, static (output, property) =>
            output.AddSource(property.HintName, property.Render()));
    }
}

/// <summary>What the generator needs to implement one state property.</summary>
internal sealed record StateProperty(
    Placement Placement,
    string Modifiers,
    string Type,
    string Name,
    string GetterModifiers,
    string SetterModifiers,
    bool IsEnum)
{
    public string HintName => SourceModel.HintSafe(
        (Placement.Namespace.Length > 0 ? Placement.Namespace + "." : "") + Placement.TypePath + "." + Name) + ".State.g.cs";

    public static StateProperty? From(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not IPropertySymbol property || context.TargetNode is not PropertyDeclarationSyntax syntax)
            return null;
        if (StateShape.Check(property, syntax) is not null)
            return null;

        string getter = "";
        string setter = "";
        foreach (AccessorDeclarationSyntax accessor in syntax.AccessorList!.Accessors)
        {
            string modifiers = accessor.Modifiers.ToString();
            if (accessor.Keyword.ValueText == "get")
                getter = modifiers;
            else if (accessor.Keyword.ValueText == "set")
                setter = modifiers;
        }

        return new StateProperty(
            SourceModel.PlacementOf(property.ContainingType, context.SemanticModel, syntax.SpanStart),
            syntax.Modifiers.ToString(),
            property.Type.ToDisplayString(SourceModel.TypeFormat),
            property.Name,
            getter,
            setter,
            IsEnumOrNullableEnum(property.Type));
    }

    private static bool IsEnumOrNullableEnum(ITypeSymbol type) =>
        type.TypeKind == TypeKind.Enum
        || type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            && nullable.TypeArguments[0].TypeKind == TypeKind.Enum;

    public string Render()
    {
        var sb = new StringBuilder();
        string indent = SourceModel.OpenPlacement(sb, Placement);
        sb.Append(indent).Append(Modifiers).Append(' ').Append(Type).Append(' ').Append(Name).Append('\n');
        sb.Append(indent).Append("{\n");
        sb.Append(indent).Append("    ").Append(Prefix(GetterModifiers)).Append("get => Get(ref field);\n");
        if (IsEnum)
            sb.Append(indent).Append("    ").Append(Prefix(SetterModifiers))
                .Append("set { VerifyAccess(); if (field != value) { field = value; Changed(ref field); } }\n");
        else
            sb.Append(indent).Append("    ").Append(Prefix(SetterModifiers)).Append("set => Set(ref field, value);\n");
        sb.Append(indent).Append("}\n");
        SourceModel.ClosePlacement(sb, Placement);
        return sb.ToString();
    }

    private static string Prefix(string modifiers) => modifiers.Length == 0 ? "" : modifiers + " ";
}
