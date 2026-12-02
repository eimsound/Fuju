using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>
/// Reports a duration, an easing curve or a colour written as a literal without a comment that says where it comes from
/// (FUJU0400), anywhere in the framework's own assemblies (<c>FujuFrameworkAssembly=true</c>) and nowhere else.
/// </summary>
/// <remarks>
/// <para>
/// The project's rule is that every appearance and behaviour value has a public source, or is marked plainly as our own.
/// The Fluent tokens (<c>src/Fuju.Fluent/Theming</c>) are sourced as a whole in <c>FluentTokens.md</c> and the core's
/// (<c>ThemeTokens.cs</c>) one by one; a control that uses a token needs nothing more. A control that writes a value itself must say, in a comment on the declaration or
/// statement that holds it (its XML documentation, a comment before it, or one at the end of its line), either
/// <c>Source:</c> followed by where it was read, or <c>Ours:</c> followed by why no source applies.
/// </para>
/// <para>
/// What counts as a written value: a numeric literal passed to <c>Motion.Milliseconds</c>, <c>new Motion</c>,
/// <c>TimeSpan.FromMilliseconds</c>, <c>FromSeconds</c> or <c>FromTicks</c>, <c>Easing.CubicBezier</c>, <c>Color.Rgb</c>,
/// <c>Color.Rgba</c>, <c>Color.Hex</c> or <c>new Color</c> (for a colour, every argument a literal: a colour computed
/// from others is not a written one); a numeric literal multiplied by <c>TimeSpan.TicksPerMillisecond</c> or
/// <c>TicksPerSecond</c>; and a constant or static read-only number whose name says it is a time (it contains
/// <c>Millisecond</c>, <c>Ticks</c>, <c>Delay</c>, <c>Duration</c>, <c>Interval</c> or <c>Timeout</c>) initialised with a
/// literal. Sizes and offsets are not checked: they are too many, and too often arithmetic, to tell a design value from a
/// computation precisely.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DesignValueAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] TimeWords = ["Millisecond", "Ticks", "Delay", "Duration", "Interval", "Timeout"];

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.UnsourcedDesignValue];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            AnalyzerConfigOptions options = start.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
            if (!options.TryGetValue(KnownNames.Properties.FrameworkAssembly, out string? flag)
                || !string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
            start.RegisterSyntaxNodeAction(AnalyzeCreation, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression);
            start.RegisterSyntaxNodeAction(AnalyzeMultiply, SyntaxKind.MultiplyExpression);
            start.RegisterSyntaxNodeAction(AnalyzeField, SyntaxKind.FieldDeclaration);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (!HasLiteral(invocation.ArgumentList))
            return;
        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method || !method.IsStatic)
            return;
        string type = method.ContainingType.ToDisplayString();
        bool design = (type, method.Name) switch
        {
            ("Fuju.Animation.Motion", "Milliseconds") => true,
            ("Fuju.Animation.Easing", "CubicBezier") => true,
            ("System.TimeSpan", "FromMilliseconds" or "FromSeconds" or "FromTicks") => true,
            ("Fuju.Color", "Rgb" or "Rgba" or "Hex") => AllLiteral(invocation.ArgumentList), // A computed colour is not a written one.
            _ => false,
        };
        if (design)
            Check(context, invocation, method.ContainingType.Name + "." + method.Name);
    }

    private static void AnalyzeCreation(SyntaxNodeAnalysisContext context)
    {
        var creation = (BaseObjectCreationExpressionSyntax)context.Node;
        if (creation.ArgumentList is not { } arguments || !HasLiteral(arguments))
            return;
        if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is not INamedTypeSymbol type)
            return;
        string name = type.ToDisplayString();
        if (name is "Fuju.Animation.Motion" || (name is "Fuju.Color" && AllLiteral(arguments)))
            Check(context, creation, "new " + type.Name);
    }

    private static void AnalyzeMultiply(SyntaxNodeAnalysisContext context)
    {
        var multiply = (BinaryExpressionSyntax)context.Node;
        ExpressionSyntax? other = IsTicksPer(multiply.Right) ? multiply.Left : IsTicksPer(multiply.Left) ? multiply.Right : null;
        if (other is not null && IsLiteral(other))
            Check(context, multiply, "a literal number of " + (IsTicksPer(multiply.Right) ? multiply.Right : multiply.Left));
    }

    private static void AnalyzeField(SyntaxNodeAnalysisContext context)
    {
        var field = (FieldDeclarationSyntax)context.Node;
        bool constant = field.Modifiers.Any(SyntaxKind.ConstKeyword);
        bool staticReadOnly = field.Modifiers.Any(SyntaxKind.StaticKeyword) && field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword);
        if (!constant && !staticReadOnly)
            return;
        foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
        {
            if (variable.Initializer?.Value is not { } value || !IsLiteral(value) || !NamesATime(variable.Identifier.ValueText))
                continue;
            Check(context, variable, variable.Identifier.ValueText);
        }
    }

    private static bool NamesATime(string name)
    {
        foreach (string word in TimeWords)
        {
            if (name.IndexOf(word, StringComparison.Ordinal) >= 0)
                return true;
        }

        return false;
    }

    private static bool IsTicksPer(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "TicksPerMillisecond" or "TicksPerSecond" };

    private static bool HasLiteral(BaseArgumentListSyntax arguments)
    {
        foreach (ArgumentSyntax argument in arguments.Arguments)
        {
            if (IsLiteral(argument.Expression))
                return true;
        }

        return false;
    }

    private static bool AllLiteral(BaseArgumentListSyntax arguments)
    {
        foreach (ArgumentSyntax argument in arguments.Arguments)
        {
            if (!IsLiteral(argument.Expression))
                return false;
        }

        return arguments.Arguments.Count > 0;
    }

    private static bool IsLiteral(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.NumericLiteralExpression),
        PrefixUnaryExpressionSyntax unary => IsLiteral(unary.Operand),
        ParenthesizedExpressionSyntax parenthesized => IsLiteral(parenthesized.Expression),
        CastExpressionSyntax cast => IsLiteral(cast.Expression),
        BinaryExpressionSyntax binary => IsLiteral(binary.Left) && IsLiteral(binary.Right),
        ConditionalExpressionSyntax conditional => IsLiteral(conditional.WhenTrue) || IsLiteral(conditional.WhenFalse),
        _ => false,
    };

    private static void Check(SyntaxNodeAnalysisContext context, SyntaxNode value, string what)
    {
        // The declaration or statement that holds the value: its comments may say where it comes from.
        for (SyntaxNode? node = value; node is not null; node = node.Parent)
        {
            if (HasMarker(node))
                return;
            if (node is StatementSyntax or MemberDeclarationSyntax)
                break;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.UnsourcedDesignValue, value.GetLocation(), what));
    }

    private static bool HasMarker(SyntaxNode node)
    {
        foreach (SyntaxTrivia trivia in node.GetLeadingTrivia())
        {
            if (IsMarker(trivia))
                return true;
        }

        // A comment at the end of the node's last line.
        foreach (SyntaxTrivia trivia in node.GetLastToken().TrailingTrivia)
        {
            if (IsMarker(trivia))
                return true;
        }

        SyntaxToken next = node.GetLastToken().GetNextToken();
        if (next.IsKind(SyntaxKind.SemicolonToken) || next.IsKind(SyntaxKind.CommaToken))
        {
            foreach (SyntaxTrivia trivia in next.TrailingTrivia)
            {
                if (IsMarker(trivia))
                    return true;
            }
        }

        return false;
    }

    private static bool IsMarker(SyntaxTrivia trivia)
    {
        if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            && !trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
        {
            return false;
        }

        string text = trivia.ToFullString();
        return text.IndexOf("Source:", StringComparison.Ordinal) >= 0 || text.IndexOf("Ours:", StringComparison.Ordinal) >= 0;
    }
}
