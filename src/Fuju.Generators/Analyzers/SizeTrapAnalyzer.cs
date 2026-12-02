using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Fuju.Generators;

/// <summary>
/// Reports constructs that box a value or need a run-time type and so keep large parts of the base library in a
/// Native AOT binary (FUJU0203–FUJU0206), in the framework's own assemblies only (<c>FujuFrameworkAssembly=true</c>).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>FUJU0203: creating a delegate whose <c>Invoke</c> takes or returns a <c>ValueTuple</c> holding a reference type
/// (or a type parameter). ILC keeps every delegate's <c>Invoke</c> reflectable; over the shared form of the tuple that
/// needs a type loader template, whose <c>EqualityComparer&lt;T1&gt;</c> lookup keeps the run-time type builder.</item>
/// <item>FUJU0204: <c>Observable.Set</c>, <c>EqualityComparer&lt;T&gt;.Default</c>, a dictionary or set keyed by the enum,
/// <c>Signal&lt;T&gt;</c>, and <c>List&lt;T&gt;.Contains</c>, <c>IndexOf</c>, <c>LastIndexOf</c> and <c>Remove</c>, over an
/// enum: <c>EnumEqualityComparer</c> keeps the boxed enum, and a boxed enum keeps <c>Enum</c>'s formatting. Also
/// <c>HashCode.Combine</c>/<c>Add</c> over an enum, <c>GetHashCode</c>, <c>Equals</c> and <c>ToString</c> called on one,
/// and any boxing conversion of one (to <c>object</c>, an interface, or in string interpolation).</item>
/// <item>FUJU0205: creating a delegate, or declaring a public parameter of a delegate type, whose <c>Invoke</c> takes or
/// returns an enum, a <c>TimeSpan</c>, a <c>DateTime</c> or a <c>DateTimeOffset</c>: the reflectable <c>Invoke</c> boxes
/// it. Declarations are reported because the application creates the delegate.</item>
/// <item>FUJU0206: the generic <c>ArgumentOutOfRangeException.ThrowIf…</c> helpers over a type that is not a primitive
/// number, which box the value to format their message.</item>
/// </list>
/// Generated code is not analysed: the <c>[Modifier]</c> forms over enums are a question of the public API, recorded
/// in the measurements.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SizeTrapAnalyzer : DiagnosticAnalyzer
{
    private static readonly ImmutableHashSet<string> ComparingListMethods = ImmutableHashSet.Create("Contains", "IndexOf", "LastIndexOf", "Remove");

    private static readonly ImmutableHashSet<string> KeyedCollections = ImmutableHashSet.Create(
        "System.Collections.Generic.Dictionary`2", "System.Collections.Generic.HashSet`1",
        "System.Collections.Concurrent.ConcurrentDictionary`2", "Fuju.Signal`1", "Fuju.StateList`1");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Descriptors.TupleDelegate, Descriptors.EnumComparer, Descriptors.EnumOrTimeDelegate, Descriptors.GenericArgumentCheck];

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

            var known = new Known(start.Compilation);
            start.RegisterOperationAction(c => AnalyzeDelegateCreation(c, known), OperationKind.DelegateCreation);
            start.RegisterOperationAction(c => AnalyzeInvocation(c, known), OperationKind.Invocation);
            start.RegisterOperationAction(c => AnalyzePropertyReference(c, known), OperationKind.PropertyReference);
            start.RegisterOperationAction(c => AnalyzeObjectCreation(c), OperationKind.ObjectCreation);
            start.RegisterOperationAction(c => AnalyzeConversion(c), OperationKind.Conversion);
            start.RegisterSymbolAction(c => AnalyzeMethod(c, known), SymbolKind.Method);
        });
    }

    private sealed class Known(Compilation compilation)
    {
        public readonly INamedTypeSymbol? Observable = compilation.GetTypeByMetadataName("Fuju.Observable");
        public readonly INamedTypeSymbol? EqualityComparer = compilation.GetTypeByMetadataName("System.Collections.Generic.EqualityComparer`1");
        public readonly INamedTypeSymbol? List = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");
        public readonly INamedTypeSymbol? ArgumentOutOfRange = compilation.GetTypeByMetadataName("System.ArgumentOutOfRangeException");
        public readonly INamedTypeSymbol? TimeSpan = compilation.GetTypeByMetadataName("System.TimeSpan");
        public readonly INamedTypeSymbol? DateTime = compilation.GetTypeByMetadataName("System.DateTime");
        public readonly INamedTypeSymbol? DateTimeOffset = compilation.GetTypeByMetadataName("System.DateTimeOffset");
    }

    // ---- FUJU0203 and FUJU0205: delegates ----

    private static void AnalyzeDelegateCreation(OperationAnalysisContext context, Known known)
    {
        if (context.Operation.Type is not INamedTypeSymbol { DelegateInvokeMethod: { } invoke } type)
            return;
        ReportSignature(context.ReportDiagnostic, context.Operation.Syntax.GetLocation(), type, invoke, known);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context, Known known)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (method.IsImplicitlyDeclared || !IsVisibleOutside(method))
            return;
        foreach (IParameterSymbol parameter in method.Parameters)
        {
            if (parameter.Type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke } type)
            {
                Location location = parameter.Locations.Length > 0 ? parameter.Locations[0] : method.Locations[0];
                ReportSignature(context.ReportDiagnostic, location, type, invoke, known, tuples: false);
            }
        }
    }

    private static void ReportSignature(
        Action<Diagnostic> report, Location location, INamedTypeSymbol type, IMethodSymbol invoke, Known known, bool tuples = true)
    {
        foreach (ITypeSymbol signatureType in SignatureTypes(invoke))
        {
            if (tuples && SharedTuple(signatureType) is { } tuple)
            {
                report(Diagnostic.Create(Descriptors.TupleDelegate, location, Display(type), Display(tuple)));
                return;
            }

            if (BoxedCost(signatureType, known) is { } cost)
            {
                report(Diagnostic.Create(Descriptors.EnumOrTimeDelegate, location, Display(type), Display(signatureType), cost));
                return;
            }
        }
    }

    private static IEnumerable<ITypeSymbol> SignatureTypes(IMethodSymbol invoke)
    {
        if (!invoke.ReturnsVoid)
            yield return invoke.ReturnType;
        foreach (IParameterSymbol parameter in invoke.Parameters)
            yield return parameter.Type;
    }

    /// <summary>A ValueTuple (directly or nested in one) with an element that is, or may be, a reference type.</summary>
    private static ITypeSymbol? SharedTuple(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol { IsGenericType: true } named || !IsValueTuple(named))
            return null;
        foreach (ITypeSymbol element in named.TypeArguments)
        {
            if (element.IsReferenceType || element is ITypeParameterSymbol { HasValueTypeConstraint: false, HasUnmanagedTypeConstraint: false })
                return type;
            if (SharedTuple(element) is not null)
                return type;
        }

        return null;
    }

    private static bool IsValueTuple(INamedTypeSymbol type) =>
        type.IsTupleType
        || type.OriginalDefinition is { Name: "ValueTuple", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>What boxing a value of this type keeps, if it is one of the costly ones.</summary>
    private static string? BoxedCost(ITypeSymbol type, Known known)
    {
        ITypeSymbol underlying = UnwrapNullable(type);
        if (underlying.TypeKind == TypeKind.Enum)
            return "Enum's formatting and reflection (about 80 KB)";
        if (SymbolEqualityComparer.Default.Equals(underlying, known.TimeSpan))
            return "TimeSpan's formatting (about 100 KB)";
        if (SymbolEqualityComparer.Default.Equals(underlying, known.DateTime) || SymbolEqualityComparer.Default.Equals(underlying, known.DateTimeOffset))
            return "date formatting and the calendars (about 350 KB)";
        return null;
    }

    private static ITypeSymbol UnwrapNullable(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;

    private static bool IsVisibleOutside(ISymbol symbol)
    {
        for (ISymbol? s = symbol; s is not null and not INamespaceSymbol; s = s.ContainingSymbol)
        {
            if (s.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
                return false;
        }

        return true;
    }

    // ---- FUJU0204 and FUJU0206: comparisons and checks ----

    private static void AnalyzeInvocation(OperationAnalysisContext context, Known known)
    {
        var invocation = (IInvocationOperation)context.Operation;
        IMethodSymbol method = invocation.TargetMethod;

        // Observable.Set<TEnum> (and its overrides in derived classes, which are the same method).
        if (method is { Name: "Set", IsGenericMethod: true } && known.Observable is not null
            && SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, known.Observable)
            && IsEnum(method.TypeArguments[0]))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.EnumComparer, invocation.Syntax.GetLocation(),
                "Observable.Set", Display(method.TypeArguments[0])));
            return;
        }

        // HashCode.Combine and HashCode.Add over an enum, and GetHashCode, Equals or ToString called on one: each reaches
        // Enum's virtual methods on the boxed value (the theming work removed about 30 KB on Windows caused by a hashed enum).
        if (method.ContainingType is { Name: "HashCode", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
            && method.IsGenericMethod && method.TypeArguments.FirstOrDefault(IsEnum) is { } hashed)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.EnumComparer, invocation.Syntax.GetLocation(),
                "HashCode." + method.Name, Display(hashed)));
            return;
        }

        if (method.Name is "GetHashCode" or "Equals" or "ToString" && invocation.Instance?.Type is { } receiver && IsEnum(receiver))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.EnumComparer, invocation.Syntax.GetLocation(),
                receiver.Name + "." + method.Name, Display(receiver)));
            return;
        }

        // List<TEnum>.Contains, IndexOf, LastIndexOf and Remove.
        if (ComparingListMethods.Contains(method.Name) && known.List is not null
            && method.ContainingType is { IsGenericType: true } list
            && SymbolEqualityComparer.Default.Equals(list.OriginalDefinition, known.List)
            && IsEnum(list.TypeArguments[0]))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.EnumComparer, invocation.Syntax.GetLocation(),
                "List<T>." + method.Name, Display(list.TypeArguments[0])));
            return;
        }

        // ArgumentOutOfRangeException.ThrowIf…<T> over a type that is not a primitive number.
        if (method is { IsGenericMethod: true } && method.Name.StartsWith("ThrowIf", StringComparison.Ordinal)
            && SymbolEqualityComparer.Default.Equals(method.ContainingType, known.ArgumentOutOfRange)
            && !IsPrimitiveNumber(method.TypeArguments[0]))
        {
            ITypeSymbol argument = method.TypeArguments[0];
            string keeps = BoxedCost(argument, known) ?? "its formatting";
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.GenericArgumentCheck, invocation.Syntax.GetLocation(),
                "ArgumentOutOfRangeException." + method.Name, Display(argument), keeps));
        }
    }

    private static void AnalyzePropertyReference(OperationAnalysisContext context, Known known)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        if (reference.Property is { Name: "Default", ContainingType: { IsGenericType: true } type } && known.EqualityComparer is not null
            && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, known.EqualityComparer)
            && IsEnum(type.TypeArguments[0]))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.EnumComparer, reference.Syntax.GetLocation(),
                "EqualityComparer<T>.Default", Display(type.TypeArguments[0])));
        }
    }

    private static void AnalyzeObjectCreation(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Type is not INamedTypeSymbol { IsGenericType: true } type)
            return;
        string name = MetadataName(type.OriginalDefinition);
        if (KeyedCollections.Contains(name) && IsEnum(type.TypeArguments[0]))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.EnumComparer, creation.Syntax.GetLocation(),
                "A " + type.OriginalDefinition.Name + " of it", Display(type.TypeArguments[0])));
        }
    }

    /// <summary>A boxing conversion of an enum value: to object, ValueType, Enum or an interface (string interpolation too).</summary>
    private static void AnalyzeConversion(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        // A conversion of an enum value to a reference type (object, ValueType, Enum, an interface) is a boxing one.
        if (conversion.Type is not { IsReferenceType: true } || conversion.Operand.Type is not { } operand || !IsEnum(operand))
            return;
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.EnumComparer, conversion.Syntax.GetLocation(),
            "Boxing it", Display(operand)));
    }

    private static string MetadataName(INamedTypeSymbol type) =>
        type.ContainingNamespace is { IsGlobalNamespace: false } ns ? ns.ToDisplayString() + "." + type.MetadataName : type.MetadataName;

    private static bool IsEnum(ITypeSymbol type) => UnwrapNullable(type).TypeKind == TypeKind.Enum;

    private static bool IsPrimitiveNumber(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16
        or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64
        or SpecialType.System_IntPtr or SpecialType.System_UIntPtr or SpecialType.System_Single or SpecialType.System_Double
        or SpecialType.System_Char;

    private static string Display(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);
}
