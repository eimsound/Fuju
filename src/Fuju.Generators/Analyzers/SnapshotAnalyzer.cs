using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Fuju.Generators;

/// <summary>
/// Reports a value computed from tracked state passed where the same method takes a tracked function
/// (FUJU0103): <c>Text($"{Count}")</c> or <c>.Width(Size)</c> reads the state once, so the node never follows it,
/// while <c>Text(() =&gt; $"{Count}")</c> does.
/// </summary>
/// <remarks>
/// Fires only when both hold: the method has an overload whose parameter in that position is
/// <c>Func&lt;T&gt;</c> of the argument's parameter type, and the argument itself (not a lambda inside it) reads a
/// state property (see <see cref="StateKnowledge"/>). A deliberate snapshot can be written as a local first.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SnapshotAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.StateSnapshot];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var state = new StateKnowledge(start.Compilation);
            if (!state.IsAvailable)
                return;
            start.RegisterOperationAction(c => Analyze(c, state), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, StateKnowledge state)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (DynamicAnalyzer.IsInDynamicBlock(invocation))
            return; // The block is tracked: it runs again, and the argument is read again, when the state changes.
        IMethodSymbol method = invocation.TargetMethod;
        foreach (IArgumentOperation argument in invocation.Arguments)
        {
            if (argument.Parameter is not { } parameter || argument.ArgumentKind != ArgumentKind.Explicit)
                continue;
            if (parameter.Type.TypeKind == TypeKind.Delegate || !HasTrackedOverload(method, parameter))
                continue;

            // Look through the implicit conversion to the parameter type.
            IOperation value = argument.Value is IConversionOperation { IsImplicit: true } conversion ? conversion.Operand : argument.Value;
            if (state.FirstStateRead(value) is not { } read)
                continue;

            context.ReportDiagnostic(Diagnostic.Create(Descriptors.StateSnapshot, argument.Syntax.GetLocation(), read, parameter.Name, method.Name));
        }
    }

    /// <summary>Whether a sibling overload takes <c>Func&lt;T&gt;</c> at the parameter's position, T being its type.</summary>
    private static bool HasTrackedOverload(IMethodSymbol method, IParameterSymbol parameter)
    {
        IMethodSymbol original = method.ReducedFrom ?? method.OriginalDefinition;
        int ordinal = parameter.Ordinal;
        string expected = parameter.OriginalDefinition.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        foreach (ISymbol member in original.ContainingType.GetMembers(original.Name))
        {
            if (member is not IMethodSymbol other || other.Parameters.Length != original.Parameters.Length || SymbolEqualityComparer.Default.Equals(other, original))
                continue;
            if (other.Parameters[ordinal].Type is INamedTypeSymbol { Arity: 1 } func
                && func.OriginalDefinition.ToDisplayString() == "System.Func<TResult>"
                && func.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == expected)
            {
                return true;
            }
        }

        return false;
    }
}
