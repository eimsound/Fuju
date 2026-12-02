using Microsoft.CodeAnalysis;

namespace Fuju.Generators;

/// <summary>Decides whether a <c>[Modifier]</c> method can have its other forms generated; shared with its analyzer.</summary>
internal static class ModifierShape
{
    /// <summary>The two generated forms.</summary>
    public enum Form
    {
        /// <summary>The last parameter becomes a <see cref="Func{TResult}"/>.</summary>
        Function,

        /// <summary>The last parameter becomes a <c>Signal&lt;T&gt;</c>.</summary>
        Signal,
    }

    /// <summary>What is wrong with the method, or <see langword="null"/>.</summary>
    public static string? Problem(IMethodSymbol method)
    {
        if (!method.IsStatic || !method.IsExtensionMethod)
            return "is not a static extension method";
        if (method.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
            return "is neither public nor internal";
        if (method.Parameters.Length < 2)
            return "takes no value besides the node";
        if (method.ReturnsByRef || method.ReturnsByRefReadonly)
            return "returns by reference";

        IParameterSymbol node = method.Parameters[0];
        if (node.RefKind != RefKind.None)
            return "takes the node by reference";
        if (!node.Type.IsReferenceType)
            return "takes a node that is not a reference type";
        if (!SymbolEqualityComparer.IncludeNullability.Equals(method.ReturnType, node.Type))
            return "does not return the node it takes";

        for (int i = 1; i < method.Parameters.Length; i++)
        {
            IParameterSymbol parameter = method.Parameters[i];
            if (parameter.RefKind != RefKind.None)
                return "takes '" + parameter.Name + "' by reference";
            if (parameter.IsParams)
                return "takes a params parameter";
            if (parameter.Type.IsRefLikeType)
                return "takes a ref struct";
        }

        ITypeSymbol value = method.Parameters[method.Parameters.Length - 1].Type;
        if (IsFunc(value) || SourceModel.IsNamed(value, KnownNames.Signal))
            return "already takes a function or a signal as its last parameter";
        return null;
    }

    /// <summary>
    /// Whether the class declaring <paramref name="method"/> already has, written by hand, the overload that
    /// <paramref name="form"/> would generate. The analyzer sees the generated forms as well, and skips them.
    /// </summary>
    public static bool HasHandWritten(IMethodSymbol method, Form form)
    {
        int last = method.Parameters.Length - 1;
        foreach (ISymbol member in method.ContainingType.GetMembers(method.Name))
        {
            if (member is not IMethodSymbol other
                || SymbolEqualityComparer.Default.Equals(other, method)
                || other.Parameters.Length != method.Parameters.Length
                || other.TypeParameters.Length != method.TypeParameters.Length
                || IsGenerated(other))
            {
                continue;
            }

            bool same = true;
            for (int i = 0; i < last && same; i++)
                same = Display(other.Parameters[i].Type) == Display(method.Parameters[i].Type);
            if (!same)
                continue;

            ITypeSymbol otherValue = other.Parameters[last].Type;
            bool kind = form == Form.Function ? IsFunc(otherValue) : SourceModel.IsNamed(otherValue, KnownNames.Signal);
            if (kind && otherValue is INamedTypeSymbol { TypeArguments.Length: 1 } wrapper
                && Display(wrapper.TypeArguments[0]) == Display(method.Parameters[last].Type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The underlying type of the value when it is an enum (for the condition form), or <see langword="null"/>.
    /// </summary>
    public static string? EnumUnderlying(IMethodSymbol method) =>
        method.Parameters[method.Parameters.Length - 1].Type is INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying }
            ? underlying.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            : null;

    /// <summary>
    /// Whether the class already has, written by hand, the condition form of an enum-valued modifier: the fixed
    /// parameters, then a <c>Func&lt;bool&gt;</c> and two values of the enum.
    /// </summary>
    public static bool HasHandWrittenCondition(IMethodSymbol method)
    {
        int last = method.Parameters.Length - 1;
        string value = Display(method.Parameters[last].Type);
        foreach (ISymbol member in method.ContainingType.GetMembers(method.Name))
        {
            if (member is not IMethodSymbol other
                || other.Parameters.Length != method.Parameters.Length + 2
                || other.TypeParameters.Length != method.TypeParameters.Length
                || IsGenerated(other))
            {
                continue;
            }

            bool same = true;
            for (int i = 0; i < last && same; i++)
                same = Display(other.Parameters[i].Type) == Display(method.Parameters[i].Type);
            if (same && other.Parameters[last].Type is INamedTypeSymbol { Arity: 1 } condition
                && condition.OriginalDefinition.ToDisplayString() == "System.Func<TResult>"
                && condition.TypeArguments[0].SpecialType == SpecialType.System_Boolean
                && Display(other.Parameters[last + 1].Type) == value && Display(other.Parameters[last + 2].Type) == value)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a syntax tree is one this generator produced.</summary>
    public static bool IsGeneratedPath(string path) =>
        path.IndexOf(nameof(ModifierGenerator), StringComparison.Ordinal) >= 0 && path.EndsWith(".Modifiers.g.cs", StringComparison.Ordinal);

    private static bool IsGenerated(IMethodSymbol method)
    {
        foreach (SyntaxReference reference in method.DeclaringSyntaxReferences)
        {
            if (!IsGeneratedPath(reference.SyntaxTree.FilePath))
                return false;
        }

        return method.DeclaringSyntaxReferences.Length > 0;
    }

    private static bool IsFunc(ITypeSymbol type) =>
        type is INamedTypeSymbol { Arity: 1 } named
        && named.OriginalDefinition.ToDisplayString() == "System.Func<TResult>";

    // Type parameters display by name, so overloads that name their type parameters alike compare equal.
    private static string Display(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
