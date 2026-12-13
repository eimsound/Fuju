using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Fuju.Generators;

/// <summary>
/// Reports <c>GC.GetAllocatedBytesForCurrentThread</c> called or named in a project that references Fuju.Testing
/// (FUJU0500): read around code under test, it counts the unused rest of the thread's allocation buffer when a garbage
/// collection retires it meanwhile, so the test fails now and then. <c>Fuju.Testing.Allocations</c> measures in a
/// region no collection runs in. Fuju.Testing itself, which declares <c>Allocations</c>, is not checked.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AllocationCounterAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.AllocationCounterInTest];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            Compilation compilation = start.Compilation;
            INamedTypeSymbol? allocations = compilation.GetTypeByMetadataName("Fuju.Testing.Allocations");
            if (allocations is null || SymbolEqualityComparer.Default.Equals(allocations.ContainingAssembly, compilation.Assembly))
                return;
            if (compilation.GetTypeByMetadataName("System.GC")?.GetMembers("GetAllocatedBytesForCurrentThread")
                    .OfType<IMethodSymbol>().FirstOrDefault() is not { } counter)
            {
                return;
            }

            start.RegisterOperationAction(c =>
            {
                IMethodSymbol? target = c.Operation switch
                {
                    IInvocationOperation invocation => invocation.TargetMethod,
                    IMethodReferenceOperation reference => reference.Method,
                    _ => null,
                };
                if (SymbolEqualityComparer.Default.Equals(target, counter))
                    c.ReportDiagnostic(Diagnostic.Create(Descriptors.AllocationCounterInTest, c.Operation.Syntax.GetLocation()));
            }, OperationKind.Invocation, OperationKind.MethodReference);
        });
    }
}
