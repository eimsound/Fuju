using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Fuju.Generators;

/// <summary>
/// Recognises tracked state: which properties record a read when a computation evaluates them.
/// One instance per compilation; results are cached.
/// </summary>
/// <remarks>
/// A property is state when it is a <c>[State]</c> property; a property declared in source whose getter is
/// <c>Get(ref …)</c> or calls <c>Track(ref …)</c>; <c>Signal&lt;T&gt;.Value</c>; or <c>StateList&lt;T&gt;.Count</c> or
/// its indexer. A property declared in source whose getter reads such a property of the same object is
/// derived state and counts too. Hand-written state properties in referenced assemblies cannot be seen
/// (their bodies are not available) unless they carry <c>[State]</c>; they are not recognised.
/// The analysis is syntactic for getters, so it needs no semantic model of other files.
/// </remarks>
internal sealed class StateKnowledge
{
    private const int MaxDerivationDepth = 4;

    private readonly INamedTypeSymbol? _stateAttribute;
    private readonly INamedTypeSymbol? _observable;
    private readonly INamedTypeSymbol? _signal;
    private readonly INamedTypeSymbol? _stateList;
    private readonly INamedTypeSymbol? _component;
    private readonly ConcurrentDictionary<IPropertySymbol, bool> _cache = new(SymbolEqualityComparer.Default);
    private readonly ConcurrentDictionary<IPropertySymbol, bool> _directCache = new(SymbolEqualityComparer.Default);

    public StateKnowledge(Compilation compilation)
    {
        _stateAttribute = compilation.GetTypeByMetadataName(KnownNames.StateAttribute);
        _observable = compilation.GetTypeByMetadataName(KnownNames.Observable);
        _signal = compilation.GetTypeByMetadataName(KnownNames.Signal);
        _stateList = compilation.GetTypeByMetadataName(KnownNames.StateList);
        _component = compilation.GetTypeByMetadataName(KnownNames.Component);
    }

    /// <summary>Whether Fuju is referenced at all.</summary>
    public bool IsAvailable => _observable is not null;

    /// <summary>Whether the method is an override of <c>Component.Build()</c>.</summary>
    public bool IsBuild(IMethodSymbol method)
    {
        if (_component is null || method.Name != "Build" || method.Parameters.Length != 0)
            return false;
        for (IMethodSymbol? m = method; m is not null; m = m.OverriddenMethod)
        {
            if (SymbolEqualityComparer.Default.Equals(m.ContainingType, _component))
                return true;
        }

        return false;
    }

    /// <summary>Whether reading the property is tracked, directly or through a derived getter.</summary>
    public bool IsState(IPropertySymbol property) => IsState(property, 0);

    /// <summary>Whether the property itself stores state (not derived): what a write changes.</summary>
    public bool IsStoredState(IPropertySymbol property)
    {
        property = property.OriginalDefinition;
        return _directCache.GetOrAdd(property, p => IsFrameworkState(p) || HasStateAttribute(p) || GetterCallsObservable(p));
    }

    /// <summary>
    /// The name of the first state the operation reads, outside any lambda or local function in it: a state
    /// property, or a <c>StateList&lt;T&gt;</c> it enumerates or queries.
    /// </summary>
    public string? FirstStateRead(IOperation operation)
    {
        if (operation is IPropertyReferenceOperation reference && IsState(reference.Property))
            return reference.Property.Name;
        if (operation is IAnonymousFunctionOperation or ILocalFunctionOperation)
            return null;
        if (operation is IInvocationOperation { Instance: { } list } invocation && IsStateList(list.Type))
            return Describe(list) + "." + invocation.TargetMethod.Name;
        if (operation is IForEachLoopOperation loop && IsStateList(UnwrapConversion(loop.Collection).Type))
            return Describe(UnwrapConversion(loop.Collection));
        if (operation.Parent is IForEachLoopOperation parent && parent.Collection == operation && IsStateList(UnwrapConversion(operation).Type))
            return Describe(UnwrapConversion(operation));
        foreach (IOperation child in operation.ChildOperations)
        {
            if (FirstStateRead(child) is { } found)
                return found;
        }

        return null;
    }

    private bool IsStateList(ITypeSymbol? type) =>
        _stateList is not null && type is INamedTypeSymbol named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, _stateList);

    private static IOperation UnwrapConversion(IOperation operation) =>
        operation is IConversionOperation { IsImplicit: true } conversion ? conversion.Operand : operation;

    private static string Describe(IOperation operation) => operation switch
    {
        IPropertyReferenceOperation property => property.Property.Name,
        IFieldReferenceOperation field => field.Field.Name,
        ILocalReferenceOperation local => local.Local.Name,
        IParameterReferenceOperation parameter => parameter.Parameter.Name,
        _ => operation.Syntax.ToString(),
    };

    private bool IsState(IPropertySymbol property, int depth)
    {
        property = property.OriginalDefinition;
        if (IsStoredState(property))
            return true;
        if (depth >= MaxDerivationDepth)
            return false;
        if (_cache.TryGetValue(property, out bool known))
            return known;

        // Guards against a getter that reads itself (or a cycle of getters) while it is being decided.
        _cache[property] = false;
        bool result = IsDerived(property, depth);
        _cache[property] = result;
        return result;
    }

    private bool IsFrameworkState(IPropertySymbol property)
    {
        INamedTypeSymbol type = property.ContainingType.OriginalDefinition;
        if (_signal is not null && SymbolEqualityComparer.Default.Equals(type, _signal))
            return property.Name == "Value";
        if (_stateList is not null && SymbolEqualityComparer.Default.Equals(type, _stateList))
            return property.Name == "Count" || property.IsIndexer;
        return false;
    }

    private bool HasStateAttribute(IPropertySymbol property)
    {
        if (_stateAttribute is null)
            return false;
        foreach (AttributeData data in property.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(data.AttributeClass, _stateAttribute))
                return true;
        }

        return false;
    }

    private bool GetterCallsObservable(IPropertySymbol property)
    {
        if (property.IsStatic || !DerivesFromObservable(property.ContainingType))
            return false;
        foreach (SyntaxNode body in GetterBodies(property))
        {
            foreach (InvocationExpressionSyntax invocation in body.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                string? name = InvokedName(invocation);
                if (name is "Get" or "Track"
                    && invocation.ArgumentList.Arguments.Count >= 1
                    && invocation.ArgumentList.Arguments[0].RefKindKeyword.IsKind(SyntaxKind.RefKeyword))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsDerived(IPropertySymbol property, int depth)
    {
        foreach (SyntaxNode body in GetterBodies(property))
        {
            foreach (SimpleNameSyntax name in body.DescendantNodesAndSelf().OfType<SimpleNameSyntax>())
            {
                // Only names of this object's members: a bare identifier, or this.X.
                if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name && access.Expression is not ThisExpressionSyntax)
                    continue;
                foreach (IPropertySymbol other in PropertiesNamed(property.ContainingType, name.Identifier.ValueText))
                {
                    if (!SymbolEqualityComparer.Default.Equals(other, property) && IsState(other, depth + 1))
                        return true;
                }
            }
        }

        return false;
    }

    private bool DerivesFromObservable(INamedTypeSymbol? type)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(t, _observable))
                return true;
        }

        return false;
    }

    private static IEnumerable<IPropertySymbol> PropertiesNamed(INamedTypeSymbol type, string name)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
        {
            foreach (ISymbol member in t.GetMembers(name))
            {
                if (member is IPropertySymbol property)
                    yield return property;
            }
        }
    }

    /// <summary>The getter's body or expression, for each declaration of the property in source.</summary>
    internal static IEnumerable<SyntaxNode> GetterBodies(IPropertySymbol property)
    {
        foreach (IPropertySymbol part in Parts(property))
        {
            foreach (SyntaxReference reference in part.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is not PropertyDeclarationSyntax declaration)
                    continue;
                if (declaration.ExpressionBody is { } arrow)
                {
                    yield return arrow.Expression;
                    continue;
                }

                foreach (AccessorDeclarationSyntax accessor in declaration.AccessorList?.Accessors ?? default)
                {
                    if (!accessor.IsKind(SyntaxKind.GetAccessorDeclaration))
                        continue;
                    if (accessor.ExpressionBody is { } expression)
                        yield return expression.Expression;
                    else if (accessor.Body is { } block)
                        yield return block;
                }
            }
        }
    }

    private static IEnumerable<IPropertySymbol> Parts(IPropertySymbol property)
    {
        yield return property;
        if (property.PartialImplementationPart is { } implementation)
            yield return implementation;
    }

    /// <summary>The name of the invoked method when it is called on this object: <c>Get(…)</c>, <c>this.Get(…)</c>, <c>base.Get(…)</c>.</summary>
    internal static string? InvokedName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax } access => access.Name.Identifier.ValueText,
        _ => null,
    };
}
