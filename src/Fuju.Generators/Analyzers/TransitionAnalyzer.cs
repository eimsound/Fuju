using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Fuju.Generators;

/// <summary>
/// Reports a transition that names a property no transition can animate (FUJU0107): <c>BackgroundSizing</c>, a switch
/// between two ways of drawing the background, <c>BorderStyle</c>, one between a whole, a dashed and a dotted border, and the text properties (<c>FontFamily</c>, <c>FontSize</c>,
/// <c>FontWeight</c>, <c>Italic</c>, <c>LineHeight</c>, <c>TextStyle</c>, <c>Text</c>), which change layout. Such a
/// property changes at once whatever the transition says, so naming it is a mistake that would otherwise pass silently.
/// </summary>
/// <remarks>
/// It checks the first argument of every <c>Transition</c> method of Fuju (the style's and the node modifiers) when it
/// is a constant. <c>StyleProperties.Paint</c>, "every paint property", is not reported for the switches it
/// includes: it asks for whatever of the paint properties animates. Reported in every project, applications included.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TransitionAnalyzer : DiagnosticAnalyzer
{
    // StyleProperties' values (src/Fuju/Styling/StyleValues.cs).
    private const long BackgroundSizing = 1 << 10;
    private const long BorderStyle = 1 << 14;
    private const long Paint = 0xFFFF;
    private const long Text = (1 << 16) | (1 << 17) | (1 << 18) | (1 << 19) | (1 << 20) | (1 << 21);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.TransitionCannotAnimate];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName("Fuju.Styling.StyleProperties") is not { } properties)
                return;
            start.RegisterOperationAction(c => Analyze(c, properties), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, INamedTypeSymbol properties)
    {
        var invocation = (IInvocationOperation)context.Operation;
        IMethodSymbol method = invocation.TargetMethod;
        if (method.Name != "Transition" || !SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, properties.ContainingAssembly))
            return;
        foreach (IArgumentOperation argument in invocation.Arguments)
        {
            if (!SymbolEqualityComparer.Default.Equals(argument.Parameter?.Type, properties))
                continue;
            if (argument.Value.ConstantValue is not { HasValue: true, Value: { } value })
                return;
            long bits = Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
            string? named = (bits & Text) != 0 ? "a text property, which changes layout"
                : (bits & BackgroundSizing) != 0 && (bits & Paint) != Paint ? "BackgroundSizing, a switch between two ways of drawing the background"
                : (bits & BorderStyle) != 0 && (bits & Paint) != Paint ? "BorderStyle, a switch between a whole, a dashed and a dotted border"
                : null;
            if (named is not null)
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.TransitionCannotAnimate, argument.Syntax.GetLocation(), named));
            return;
        }
    }
}
