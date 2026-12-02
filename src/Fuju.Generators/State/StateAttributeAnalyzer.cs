using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>Reports <c>[State]</c> properties the generator cannot implement (FUJU0001–FUJU0006).</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StateAttributeAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [
        Descriptors.StateNotPartial,
        Descriptors.StateNotObservable,
        Descriptors.StateStatic,
        Descriptors.StateAccessors,
        Descriptors.StateTypeNotPartial,
        Descriptors.StateAlreadyImplemented,
    ];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            INamedTypeSymbol? attribute = start.Compilation.GetTypeByMetadataName(KnownNames.StateAttribute);
            if (attribute is null)
                return;
            start.RegisterSyntaxNodeAction(c => Analyze(c, attribute), SyntaxKind.PropertyDeclaration);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, INamedTypeSymbol attribute)
    {
        var syntax = (PropertyDeclarationSyntax)context.Node;
        if (syntax.AttributeLists.Count == 0)
            return;
        if (context.SemanticModel.GetDeclaredSymbol(syntax, context.CancellationToken) is not IPropertySymbol property)
            return;
        if (!HasAttributeHere(property, syntax, attribute))
            return;

        // The definition is the declaration the generator implements; the attribute may sit on either part.
        IPropertySymbol definition = property.PartialDefinitionPart ?? property;
        if (StateShape.Check(definition, syntax) is { } problem)
            context.ReportDiagnostic(problem.ToDiagnostic());
    }

    private static bool HasAttributeHere(IPropertySymbol property, PropertyDeclarationSyntax syntax, INamedTypeSymbol attribute)
    {
        foreach (AttributeData data in property.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute)
                && data.ApplicationSyntaxReference is { } reference
                && reference.SyntaxTree == syntax.SyntaxTree
                && syntax.Span.Contains(reference.Span))
            {
                return true;
            }
        }

        return false;
    }
}
