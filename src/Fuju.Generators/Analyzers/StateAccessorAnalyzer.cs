using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>
/// Checks hand-written state properties (FUJU0101, FUJU0102): a property of an <c>Observable</c> whose
/// accessors call <c>Get</c> or <c>Set</c> must call both, and pass its own backing field to each.
/// </summary>
/// <remarks>
/// A getter without <c>Get</c> is read untracked, and a setter without <c>Set</c> never notifies readers;
/// either way bindings silently stop updating. A property's identity is the offset of the field passed, so
/// passing another object's field, a static field or a local gives a meaningless identity, and a getter and
/// setter that pass different fields notify a different property than the one read.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StateAccessorAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Descriptors.StateAccessorsNotCanonical, Descriptors.StateForeignField];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            INamedTypeSymbol? observable = start.Compilation.GetTypeByMetadataName(KnownNames.Observable);
            if (observable is null)
                return;
            start.RegisterSyntaxNodeAction(c => Analyze(c, observable), SyntaxKind.PropertyDeclaration);
        });
    }

    private readonly struct Call(string method, ExpressionSyntax field, InvocationExpressionSyntax invocation)
    {
        public string Method { get; } = method;

        public ExpressionSyntax Field { get; } = field;

        public InvocationExpressionSyntax Invocation { get; } = invocation;
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, INamedTypeSymbol observable)
    {
        var syntax = (PropertyDeclarationSyntax)context.Node;
        if (syntax.Modifiers.Any(SyntaxKind.StaticKeyword))
            return;

        SyntaxNode? getter = null;
        SyntaxNode? setter = null;
        if (syntax.ExpressionBody is { } arrow)
        {
            getter = arrow.Expression;
        }
        else if (syntax.AccessorList is { } list)
        {
            foreach (AccessorDeclarationSyntax accessor in list.Accessors)
            {
                SyntaxNode? body = (SyntaxNode?)accessor.ExpressionBody?.Expression ?? accessor.Body;
                if (accessor.IsKind(SyntaxKind.GetAccessorDeclaration))
                    getter = body;
                else if (accessor.IsKind(SyntaxKind.SetAccessorDeclaration) || accessor.IsKind(SyntaxKind.InitAccessorDeclaration))
                    setter = body;
            }
        }

        List<Call> getterCalls = Calls(context, getter, observable);
        List<Call> setterCalls = Calls(context, setter, observable);
        if (getterCalls.Count == 0 && setterCalls.Count == 0)
            return;

        string name = syntax.Identifier.ValueText;
        bool getterReads = getterCalls.Any(static c => c.Method is "Get" or "Track");
        bool setterWrites = setterCalls.Any(static c => c.Method is "Set" or "Changed");
        Location location = syntax.Identifier.GetLocation();

        if (getter is not null && !getterReads && setterWrites)
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.StateAccessorsNotCanonical, location, name, "writes through Set but its getter does not read through Get, so reads are not tracked"));
        else if (setter is not null && getterReads && !setterWrites)
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.StateAccessorsNotCanonical, location, name, "reads through Get but its setter does not write through Set, so writes never update what read it"));

        string? firstField = null;
        foreach (Call call in getterCalls.Concat(setterCalls))
        {
            if (!IsOwnField(context, call.Field))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.StateForeignField, call.Field.GetLocation(), name, call.Field.ToString(), call.Method));
                return;
            }

            string text = FieldKey(context, call.Field);
            if (firstField is null)
            {
                firstField = text;
            }
            else if (text != firstField)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.StateForeignField, call.Field.GetLocation(), name, call.Field.ToString(),
                    call.Method + " while another accessor passes a different field"));
                return;
            }
        }
    }

    private static List<Call> Calls(SyntaxNodeAnalysisContext context, SyntaxNode? body, INamedTypeSymbol observable)
    {
        var calls = new List<Call>();
        if (body is null)
            return calls;
        foreach (InvocationExpressionSyntax invocation in body.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
        {
            string? name = StateKnowledge.InvokedName(invocation);
            if (name is not ("Get" or "Set" or "Track" or "Changed") || invocation.ArgumentList.Arguments.Count == 0)
                continue;
            ArgumentSyntax first = invocation.ArgumentList.Arguments[0];
            if (!first.RefKindKeyword.IsKind(SyntaxKind.RefKeyword))
                continue;
            if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
                || !SymbolEqualityComparer.Default.Equals(method.ContainingType, observable))
            {
                continue;
            }

            calls.Add(new Call(name, first.Expression, invocation));
        }

        return calls;
    }

    /// <summary>Whether the expression is <c>field</c> or an instance field of this object.</summary>
    private static bool IsOwnField(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
    {
        if (expression.IsKind(SyntaxKind.FieldExpression))
            return true;
        if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }))
            return false;
        return context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol is IFieldSymbol { IsStatic: false } field
            && context.ContainingSymbol?.ContainingType is { } type
            && IsDeclaredInHierarchy(field, type);
    }

    private static bool IsDeclaredInHierarchy(IFieldSymbol field, INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(field.ContainingType.OriginalDefinition, t.OriginalDefinition))
                return true;
        }

        return false;
    }

    private static string FieldKey(SyntaxNodeAnalysisContext context, ExpressionSyntax expression) =>
        expression.IsKind(SyntaxKind.FieldExpression)
            ? "field"
            : context.SemanticModel.GetSymbolInfo(expression, context.CancellationToken).Symbol?.Name ?? expression.ToString();
}
