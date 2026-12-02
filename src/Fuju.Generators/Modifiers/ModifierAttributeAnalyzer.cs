using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>Reports <c>[Modifier]</c> methods whose other forms cannot be generated (FUJU0020–FUJU0022).</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ModifierAttributeAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [
        Descriptors.ModifierShape,
        Descriptors.ModifierTypeNotPartial,
        Descriptors.ModifierFormExists,
    ];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            INamedTypeSymbol? attribute = start.Compilation.GetTypeByMetadataName(KnownNames.ModifierAttribute);
            if (attribute is null)
                return;
            start.RegisterSymbolAction(c => Analyze(c, attribute), SymbolKind.Method);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol attribute)
    {
        var method = (IMethodSymbol)context.Symbol;
        bool marked = false;
        foreach (AttributeData data in method.GetAttributes())
            marked |= SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute);
        if (!marked)
            return;

        Location location = method.Locations[0];
        if (ModifierShape.Problem(method) is { } problem)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.ModifierShape, location, method.Name, problem));
            return;
        }

        if (SourceModel.FirstNonPartialType(method.ContainingType) is { } nonPartial)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.ModifierTypeNotPartial, location, method.Name, nonPartial.ToDisplayString()));
            return;
        }

        string valueType = method.Parameters[method.Parameters.Length - 1].Type.ToDisplayString();
        if (ModifierShape.HasHandWritten(method, ModifierShape.Form.Function))
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.ModifierFormExists, location, method.Name, "Func<" + valueType + ">"));
        if (ModifierShape.HasHandWritten(method, ModifierShape.Form.Signal))
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.ModifierFormExists, location, method.Name, "Signal<" + valueType + ">"));
    }
}
