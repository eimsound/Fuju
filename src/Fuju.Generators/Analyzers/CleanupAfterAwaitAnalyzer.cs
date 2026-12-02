using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>
/// Reports a <c>finally</c> block or a <c>using</c> disposal that encloses an <c>await</c> in a component (FUJU0108).
/// </summary>
/// <remarks>
/// An <c>await</c> in a component resumes in the scope it started in, and not at all once that scope has been disposed
/// (the component unmounted, its <c>Show</c> branch went): the continuation is dropped, so nothing after the
/// cancellation point runs, including the <c>finally</c> blocks and disposals around it. Cleanup that must happen is
/// registered on the scope's token. Code inside a lambda passed to <c>Background.Run</c> runs on the thread pool, where
/// continuations are not dropped, and is not reported; nor is an <c>await</c> inside a lambda or local function nested
/// in the block, which belongs to another method.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CleanupAfterAwaitAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.CleanupAfterAwait];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName(KnownNames.Component) is null)
                return;
            start.RegisterSyntaxNodeAction(Analyze, SyntaxKind.TryStatement, SyntaxKind.UsingStatement, SyntaxKind.LocalDeclarationStatement);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        SyntaxToken keyword;
        string what;
        bool awaits;
        switch (context.Node)
        {
            case TryStatementSyntax { Finally: { } final } tryStatement:
                keyword = final.FinallyKeyword;
                what = "finally block";
                awaits = Awaits(tryStatement.Block) || AnyAwaits(tryStatement.Catches);
                break;
            case UsingStatementSyntax usingStatement:
                keyword = usingStatement.UsingKeyword;
                what = "using statement";
                awaits = Awaits(usingStatement.Statement);
                break;
            case LocalDeclarationStatementSyntax { UsingKeyword.RawKind: (int)SyntaxKind.UsingKeyword } declaration
                when declaration.Parent is BlockSyntax block:
                keyword = declaration.UsingKeyword;
                what = "using declaration";
                awaits = false;
                bool after = false;
                foreach (StatementSyntax statement in block.Statements)
                {
                    if (after && Awaits(statement))
                    {
                        awaits = true;
                        break;
                    }

                    after |= statement == declaration;
                }

                break;
            default:
                return;
        }

        if (!awaits || InBackgroundWork(context.Node, context.SemanticModel, context.CancellationToken))
            return;

        TypeDeclarationSyntax? typeSyntax = context.Node.FirstAncestorOrSelf<TypeDeclarationSyntax>();
        if (typeSyntax is null || context.SemanticModel.GetDeclaredSymbol(typeSyntax, context.CancellationToken) is not { } type
            || !SourceModel.DerivesFrom(type, KnownNames.Component))
            return;

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.CleanupAfterAwait, keyword.GetLocation(), what, type.Name));
    }

    private static bool AnyAwaits(SyntaxList<CatchClauseSyntax> catches)
    {
        foreach (CatchClauseSyntax clause in catches)
        {
            if (Awaits(clause.Block))
                return true;
        }

        return false;
    }

    /// <summary>Whether the code awaits, outside lambdas and local functions nested in it.</summary>
    private static bool Awaits(SyntaxNode node)
    {
        foreach (SyntaxNode n in node.DescendantNodesAndSelf(static n => n is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)))
        {
            switch (n)
            {
                case AwaitExpressionSyntax:
                case ForEachStatementSyntax { AwaitKeyword.RawKind: (int)SyntaxKind.AwaitKeyword }:
                case UsingStatementSyntax { AwaitKeyword.RawKind: (int)SyntaxKind.AwaitKeyword }:
                case LocalDeclarationStatementSyntax { AwaitKeyword.RawKind: (int)SyntaxKind.AwaitKeyword }:
                    return true;
            }
        }

        return false;
    }

    /// <summary>Whether the code is inside a lambda passed to <c>Fuju.Background.Run</c>, which runs on the thread pool.</summary>
    private static bool InBackgroundWork(SyntaxNode node, SemanticModel model, CancellationToken cancellationToken)
    {
        for (SyntaxNode? n = node.Parent; n is not null; n = n.Parent)
        {
            if (n is not AnonymousFunctionExpressionSyntax lambda)
                continue;
            if (lambda.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }
                && model.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol { Name: "Run" } method
                && method.ContainingType.ToDisplayString() == "Fuju.Background")
                return true;
            return false;
        }

        return false;
    }
}
