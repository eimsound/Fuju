using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>
/// Reports a node property or field of a delegate type named like a modifier (FUJU0100). When a call is
/// looked up, C# keeps only members that can be invoked: a property of an ordinary type (<c>double Width</c>) is
/// dropped and the extension method is found, but a delegate-typed member (<c>Action Sort</c>) is invoked
/// instead, so <c>.Sort(...)</c> stops compiling on that type.
/// </summary>
/// <remarks>
/// A component's state may therefore take the natural name of a modifier (<c>Width</c>, <c>Opacity</c>,
/// <c>Expanded</c>): <c>new Panel().Width(240)</c> still calls the modifier.
/// Modifiers are the extension methods whose receiver is a node, declared in the Fuju assembly or in the
/// project being compiled. The diagnostic goes on the property when it is in source; when only the modifier
/// is in source (a project's own modifier hidden by a framework property), it goes on the modifier.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NodePropertyNameAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.NodePropertyNamedLikeModifier];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            INamedTypeSymbol? node = start.Compilation.GetTypeByMetadataName(KnownNames.Node);
            if (node is null)
                return;

            var modifiers = new HashSet<string>(StringComparer.Ordinal);
            CollectModifiers(node.ContainingAssembly.GlobalNamespace, node, modifiers);
            if (!SymbolEqualityComparer.Default.Equals(node.ContainingAssembly, start.Compilation.Assembly))
                CollectModifiers(start.Compilation.Assembly.GlobalNamespace, node, modifiers);

            start.RegisterSymbolAction(c => AnalyzeProperty(c, node, modifiers), SymbolKind.Property);
            start.RegisterSymbolAction(c => AnalyzeField(c, modifiers), SymbolKind.Field);
            start.RegisterSymbolAction(c => AnalyzeModifier(c, node), SymbolKind.Method);
        });
    }

    private static void AnalyzeProperty(SymbolAnalysisContext context, INamedTypeSymbol node, HashSet<string> modifiers)
    {
        var property = (IPropertySymbol)context.Symbol;
        if (property.IsStatic || property.IsIndexer || property.IsOverride || !IsInvocable(property.Type) || !modifiers.Contains(property.Name))
            return;
        if (!SourceModel.DerivesFrom(property.ContainingType, KnownNames.Node))
            return;
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.NodePropertyNamedLikeModifier, property.Locations[0], property.Name, property.ContainingType.ToDisplayString()));
    }

    private static void AnalyzeField(SymbolAnalysisContext context, HashSet<string> modifiers)
    {
        var field = (IFieldSymbol)context.Symbol;
        if (field.IsStatic || field.IsImplicitlyDeclared || !IsInvocable(field.Type) || !modifiers.Contains(field.Name))
            return;
        if (!SourceModel.DerivesFrom(field.ContainingType, KnownNames.Node))
            return;
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.NodePropertyNamedLikeModifier, field.Locations[0], field.Name, field.ContainingType.ToDisplayString()));
    }

    /// <summary>Whether a member of this type is invoked by <c>x.Name(...)</c> instead of the extension method.</summary>
    private static bool IsInvocable(ITypeSymbol type) => type.TypeKind is TypeKind.Delegate or TypeKind.Dynamic;

    private static void AnalyzeModifier(SymbolAnalysisContext context, INamedTypeSymbol node)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!method.IsExtensionMethod || ReceiverNode(method, node) is not { } receiver)
            return;

        // Properties declared in source are reported where they are declared.
        for (INamedTypeSymbol? t = receiver; t is not null; t = t.BaseType)
        {
            foreach (ISymbol member in t.GetMembers(method.Name))
            {
                if (member is IPropertySymbol { IsStatic: false } property && IsInvocable(property.Type) && !property.Locations.Any(static l => l.IsInSource)
                    || member is IFieldSymbol { IsStatic: false } field && IsInvocable(field.Type) && !field.Locations.Any(static l => l.IsInSource))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.NodePropertyNamedLikeModifier, method.Locations[0], method.Name, t.ToDisplayString()));
                    return;
                }
            }
        }
    }

    private static void CollectModifiers(INamespaceSymbol ns, INamedTypeSymbol node, HashSet<string> names)
    {
        foreach (INamespaceOrTypeSymbol member in ns.GetMembers())
        {
            if (member is INamespaceSymbol child)
            {
                CollectModifiers(child, node, names);
            }
            else if (member is INamedTypeSymbol { IsStatic: true, MightContainExtensionMethods: true } type)
            {
                foreach (ISymbol candidate in type.GetMembers())
                {
                    if (candidate is IMethodSymbol { IsExtensionMethod: true } method && ReceiverNode(method, node) is not null)
                        names.Add(method.Name);
                }
            }
        }
    }

    /// <summary>The node type an extension method extends, or <see langword="null"/> when it does not extend a node.</summary>
    private static INamedTypeSymbol? ReceiverNode(IMethodSymbol method, INamedTypeSymbol node)
    {
        ITypeSymbol receiver = method.Parameters[0].Type;
        if (receiver is ITypeParameterSymbol parameter)
        {
            foreach (ITypeSymbol constraint in parameter.ConstraintTypes)
            {
                if (constraint is INamedTypeSymbol named && SourceModel.DerivesFrom(named, KnownNames.Node))
                    return named;
            }

            return null;
        }

        return receiver is INamedTypeSymbol type && SourceModel.DerivesFrom(type, KnownNames.Node) ? type : null;
    }
}
