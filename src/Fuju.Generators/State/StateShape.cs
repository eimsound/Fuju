using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Fuju.Generators;

/// <summary>Decides whether a <c>[State]</c> property can be implemented; shared by the generator and its analyzer.</summary>
internal static class StateShape
{
    /// <summary>A reason the property cannot be implemented.</summary>
    internal readonly struct Problem(DiagnosticDescriptor descriptor, Location location, object[] arguments)
    {
        public DiagnosticDescriptor Descriptor { get; } = descriptor;

        public Location Location { get; } = location;

        public object[] Arguments { get; } = arguments;

        public Diagnostic ToDiagnostic() => Diagnostic.Create(Descriptor, Location, Arguments);
    }

    /// <summary>Checks a property marked <c>[State]</c>; returns <see langword="null"/> when it is valid.</summary>
    public static Problem? Check(IPropertySymbol property, PropertyDeclarationSyntax syntax)
    {
        Location location = syntax.Identifier.GetLocation();
        string name = property.Name;

        if (property.IsStatic)
            return new Problem(Descriptors.StateStatic, location, [name]);

        if (!syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            return new Problem(Descriptors.StateNotPartial, location, [name, property.Type.ToDisplayString()]);

        if (!SourceModel.DerivesFrom(property.ContainingType, KnownNames.Observable))
            return new Problem(Descriptors.StateNotObservable, location, [name, property.ContainingType.ToDisplayString()]);

        string? accessorProblem = AccessorProblem(property, syntax);
        if (accessorProblem is not null)
            return new Problem(Descriptors.StateAccessors, location, [name, accessorProblem]);

        if (SourceModel.FirstNonPartialType(property.ContainingType) is { } nonPartial)
            return new Problem(Descriptors.StateTypeNotPartial, location, [name, nonPartial.ToDisplayString()]);

        if (IsImplementation(syntax) || HandWrittenImplementation(property) is not null)
            return new Problem(Descriptors.StateAlreadyImplemented, location, [name]);

        return null;
    }

    /// <summary>Whether a declaration is a partial property's implementing part (it has accessor bodies).</summary>
    public static bool IsImplementation(PropertyDeclarationSyntax syntax)
    {
        if (syntax.ExpressionBody is not null)
            return true;
        if (syntax.AccessorList is null)
            return false;
        foreach (AccessorDeclarationSyntax accessor in syntax.AccessorList.Accessors)
        {
            if (accessor.Body is not null || accessor.ExpressionBody is not null)
                return true;
        }

        return false;
    }

    /// <summary>The implementing part of a partial property unless it is the one this generator emitted.</summary>
    private static IPropertySymbol? HandWrittenImplementation(IPropertySymbol property)
    {
        IPropertySymbol? implementation = property.PartialImplementationPart;
        if (implementation is null)
            return null;
        foreach (SyntaxReference reference in implementation.DeclaringSyntaxReferences)
        {
            if (!StateGenerator.IsGeneratedPath(reference.SyntaxTree.FilePath))
                return implementation;
        }

        return null;
    }

    private static string? AccessorProblem(IPropertySymbol property, PropertyDeclarationSyntax syntax)
    {
        if (property.IsIndexer)
            return "is an indexer";
        if (property.ReturnsByRef || property.ReturnsByRefReadonly)
            return "returns by reference";
        if (property.GetMethod is null)
            return "has no getter";
        if (property.SetMethod is null)
            return "has no setter";
        if (property.SetMethod.IsInitOnly)
            return "has an init accessor, so it can never change after construction";
        if (syntax.AccessorList is null)
            return "has no accessor list";
        return null;
    }
}
