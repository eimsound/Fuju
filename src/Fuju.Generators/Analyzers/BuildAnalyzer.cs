using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Fuju.Generators;

/// <summary>
/// Two checks on a component's <c>Build()</c>, chosen because they have essentially no legitimate use:
/// a decision taken from tracked state in <c>Build()</c>'s own code (FUJU0104), and a write to tracked state
/// there (FUJU0105).
/// </summary>
/// <remarks>
/// <para>
/// <c>Build()</c> is not tracked and runs once per mount, so an <c>if</c>, <c>?:</c>, <c>switch</c> or loop whose
/// condition or collection reads state fixes the outcome at that moment: the interface silently stops
/// following the state. <c>Show</c> and <c>For</c> are the tracked forms. Reading state to pass a snapshot
/// as an argument is FUJU0103's concern, not this one's.
/// </para>
/// <para>
/// A write to state in <c>Build()</c> runs again on every Hot Reload rebuild, which resets the state that
/// Hot Reload is meant to keep; it also schedules the bindings that read it during the build that created
/// them. Initial values belong in initializers or the constructor.
/// </para>
/// <para>
/// Only <c>Build()</c>'s own statements are inspected; lambdas and local functions inside it run later
/// (tracked bindings, event handlers, <c>Show</c> branches) and are left alone.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BuildAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Descriptors.BuildDecidesFromState, Descriptors.BuildWritesState];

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
            start.RegisterOperationBlockAction(c =>
            {
                if (c.OwningSymbol is not IMethodSymbol method || !state.IsBuild(method))
                    return;
                foreach (IOperation block in c.OperationBlocks)
                    Visit(c, state, block);
            });
        });
    }

    private static void Visit(OperationBlockAnalysisContext context, StateKnowledge state, IOperation operation)
    {
        switch (operation)
        {
            case IAnonymousFunctionOperation or ILocalFunctionOperation:
                return;

            case IConditionalOperation conditional:
                Decision(context, state, conditional.Condition, conditional.Type is null ? "an if condition" : "a conditional expression");
                break;
            case ISwitchOperation @switch:
                Decision(context, state, @switch.Value, "a switch");
                break;
            case ISwitchExpressionOperation switchExpression:
                Decision(context, state, switchExpression.Value, "a switch expression");
                break;
            case IWhileLoopOperation loop when loop.Condition is not null:
                Decision(context, state, loop.Condition, "a loop condition");
                break;
            case IForLoopOperation loop when loop.Condition is not null:
                Decision(context, state, loop.Condition, "a loop condition");
                break;
            case IForEachLoopOperation loop:
                Decision(context, state, loop.Collection, "the collection of a foreach loop");
                break;

            case ISimpleAssignmentOperation { Target: IPropertyReferenceOperation target }:
                Write(context, state, target);
                break;
            case ICompoundAssignmentOperation { Target: IPropertyReferenceOperation target }:
                Write(context, state, target);
                break;
            case ICoalesceAssignmentOperation { Target: IPropertyReferenceOperation target }:
                Write(context, state, target);
                break;
            case IIncrementOrDecrementOperation { Target: IPropertyReferenceOperation target }:
                Write(context, state, target);
                break;
        }

        foreach (IOperation child in operation.ChildOperations)
            Visit(context, state, child);
    }

    private static void Decision(OperationBlockAnalysisContext context, StateKnowledge state, IOperation value, string where)
    {
        if (state.FirstStateRead(value) is { } read)
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.BuildDecidesFromState, value.Syntax.GetLocation(), read, where));
    }

    private static void Write(OperationBlockAnalysisContext context, StateKnowledge state, IPropertyReferenceOperation target)
    {
        if (state.IsStoredState(target.Property))
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.BuildWritesState, target.Syntax.GetLocation(), target.Property.Name));
    }
}
