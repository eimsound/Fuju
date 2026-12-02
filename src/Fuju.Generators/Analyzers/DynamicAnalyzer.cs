using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Fuju.Generators;

/// <summary>
/// Reports a <c>Dynamic</c> block that only picks one of two fixed subtrees on a condition (FUJU0106), where
/// <c>Show</c> is the better tool: <c>Dynamic(() =&gt; IsBig ? Text("big") : null)</c> rebuilds its subtree whenever
/// anything the condition read changes, <c>Show(() =&gt; IsBig, () =&gt; Text("big"))</c> only when it flips.
/// </summary>
/// <remarks>
/// <para>
/// The block must be exactly one decision: a conditional expression, or <c>if (…) return a; else return b;</c>
/// (or <c>if (…) return a; return b;</c>). Its condition must read state and its two outcomes must not, because
/// what they read would be tracked by the block but not by a <c>Show</c> branch. An outcome counts as fixed only
/// when, outside the lambdas in it, it calls nothing but methods of the Fuju assembly (factories and modifiers)
/// and constructors, reads no property declared outside it, uses no object initializer, assigns nothing and refers to no existing
/// node: a node created outside the block and returned from it is kept when returned again, so such a block does
/// not rebuild, and <c>Show</c> would not handle the node being returned while it is still exiting: a call to a method of the application could read state the
/// analyzer cannot see, and is left alone.
/// </para>
/// <para>
/// <see cref="IsInDynamicBlock"/> is also used by FUJU0103, which does not apply in a block's own code: a value read
/// there is tracked by the block, which runs again when it changes.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DynamicAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.DynamicIsShow];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var state = new StateKnowledge(start.Compilation);
            if (!state.IsAvailable || start.Compilation.GetTypeByMetadataName(KnownNames.Observable)?.ContainingAssembly is not { } fuju)
                return;
            start.RegisterOperationAction(c => Analyze(c, state, fuju), OperationKind.Invocation);
        });
    }

    /// <summary>
    /// Whether the operation is in the block of a <c>UI.Dynamic</c> call itself, not in a lambda or local function
    /// nested in it.
    /// </summary>
    internal static bool IsInDynamicBlock(IOperation operation)
    {
        for (IOperation? o = operation.Parent; o is not null; o = o.Parent)
        {
            if (o is ILocalFunctionOperation)
                return false;
            if (o is IAnonymousFunctionOperation lambda)
                return BlockOf(lambda) is not null;
        }

        return false;
    }

    /// <summary>The <c>UI.Dynamic</c> invocation a lambda is the block of, if it is one.</summary>
    private static IInvocationOperation? BlockOf(IAnonymousFunctionOperation lambda)
    {
        IOperation? parent = lambda.Parent;
        if (parent is IDelegateCreationOperation)
            parent = parent.Parent;
        if (parent is IArgumentOperation { Parent: IInvocationOperation invocation } && IsDynamic(invocation.TargetMethod))
            return invocation;
        return null;
    }

    private static bool IsDynamic(IMethodSymbol method) =>
        method.Name == "Dynamic" && method.Parameters.Length == 1 && method.ContainingType is { Name: "UI" } type
        && type.ContainingNamespace is { Name: "Fuju", ContainingNamespace.IsGlobalNamespace: true };

    private static void Analyze(OperationAnalysisContext context, StateKnowledge state, IAssemblySymbol fuju)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!IsDynamic(invocation.TargetMethod) || invocation.Arguments.Length != 1)
            return;
        IOperation argument = invocation.Arguments[0].Value;
        if (argument is IDelegateCreationOperation creation)
            argument = creation.Target;
        if (argument is not IAnonymousFunctionOperation { Body: { } body })
            return;
        if (Decision(body) is not (var condition, var whenTrue, var whenFalse))
            return;
        if (state.FirstStateRead(condition) is not { } read || !IsFixed(whenTrue, state, fuju) || !IsFixed(whenFalse, state, fuju))
            return;

        string suggestion = IsNull(whenFalse) ? "Show(() => condition, () => node)"
            : IsNull(whenTrue) ? "Show(() => !condition, () => node)"
            : "Show(() => condition, () => node, () => otherwise)";
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.DynamicIsShow, invocation.Syntax.GetLocation(), read, suggestion));
    }

    /// <summary>The condition and the two outcomes of a block that is a single two-way decision.</summary>
    private static (IOperation Condition, IOperation WhenTrue, IOperation WhenFalse)? Decision(IBlockOperation body)
    {
        ImmutableArray<IOperation> statements = body.Operations;

        // An expression-bodied lambda is a block with one return.
        if (statements.Length == 1 && statements[0] is IReturnOperation { ReturnedValue: { } value }
            && Unwrap(value) is IConditionalOperation { WhenFalse: { } otherwise } conditional)
        {
            return (conditional.Condition, conditional.WhenTrue, otherwise);
        }

        if (statements.Length == 1 && statements[0] is IConditionalOperation { WhenFalse: { } elseBranch } ifElse
            && Returned(ifElse.WhenTrue) is { } a && Returned(elseBranch) is { } b)
        {
            return (ifElse.Condition, a, b);
        }

        if (statements.Length == 2 && statements[0] is IConditionalOperation { WhenFalse: null } ifOnly
            && Returned(ifOnly.WhenTrue) is { } first && Returned(statements[1]) is { } second)
        {
            return (ifOnly.Condition, first, second);
        }

        return null;
    }

    /// <summary>What a statement returns, when it is a return or a block holding only one.</summary>
    private static IOperation? Returned(IOperation statement)
    {
        if (statement is IBlockOperation { Operations.Length: 1 } block)
            statement = block.Operations[0];
        return statement is IReturnOperation { ReturnedValue: { } value } ? value : null;
    }

    private static IOperation Unwrap(IOperation operation) =>
        operation is IConversionOperation { IsImplicit: true } conversion ? Unwrap(conversion.Operand) : operation;

    private static bool IsNull(IOperation operation) => Unwrap(operation) is ILiteralOperation { ConstantValue: { HasValue: true, Value: null } };

    /// <summary>Whether an outcome is a fixed subtree: no state read, no call outside Fuju, outside its lambdas.</summary>
    private static bool IsFixed(IOperation operation, StateKnowledge state, IAssemblySymbol fuju) =>
        state.FirstStateRead(operation) is null && CallsOnlyFuju(operation, fuju);

    private static bool CallsOnlyFuju(IOperation operation, IAssemblySymbol fuju)
    {
        switch (operation)
        {
            case IAnonymousFunctionOperation or ILocalFunctionOperation:
                return true;
            case IInvocationOperation invocation when !SymbolEqualityComparer.Default.Equals(invocation.TargetMethod.ContainingAssembly, fuju):
                return false;
            case IPropertyReferenceOperation property when !SymbolEqualityComparer.Default.Equals(property.Property.ContainingAssembly, fuju):
                return false; // A getter of the application's could read state through another object.
            case IObjectCreationOperation { Initializer: not null }:
                return false; // Property assignments in an initializer may read state through setters' arguments.
            case IAssignmentOperation or IIncrementOrDecrementOperation:
                return false; // A side effect (caching a node, say) changes meaning when it moves into a branch.
            case ILocalReferenceOperation or IFieldReferenceOperation or IParameterReferenceOperation when IsNode(operation.Type, fuju):
                return false; // An existing node: the block keeps it when it is returned again, so nothing is rebuilt.
        }

        foreach (IOperation child in operation.ChildOperations)
        {
            if (!CallsOnlyFuju(child, fuju))
                return false;
        }

        return true;
    }

    private static bool IsNode(ITypeSymbol? type, IAssemblySymbol fuju)
    {
        for (ITypeSymbol? t = type; t is not null; t = t.BaseType)
        {
            if (t.Name == "Node" && SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, fuju))
                return true;
        }

        return false;
    }
}
