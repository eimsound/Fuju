using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>
/// Reports public types of a framework assembly that an application file could not name without qualifying them
/// (CS0104), because another type of the same name and arity comes into the same file: one in a namespace that
/// implicit usings import into every application file (FUJU0300; how <c>Fuju.Path</c> once broke
/// <c>Path.Combine</c>), or one of Fuju's own in another namespace an application imports beside it (FUJU0301).
/// Checked only in assemblies built with <c>FujuFrameworkAssembly=true</c>.
/// </summary>
/// <remarks>
/// Only top-level types clash: a nested type is always reached through its containing type. The namespaces are
/// those of <c>ImplicitUsings</c> in <c>Microsoft.NET.Sdk</c>, the SDK applications are built with. Fuju's own
/// types are those under the <c>Fuju</c> namespace in this assembly and the assemblies it references; a clash
/// between two of them is reported where each is declared in this compilation.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ImplicitUsingClashAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The namespaces <c>ImplicitUsings</c> imports in <c>Microsoft.NET.Sdk</c>.</summary>
    internal static readonly string[] ImplicitNamespaces =
    [
        "System", "System.IO", "System.Linq", "System.Collections.Generic", "System.Net.Http",
        "System.Threading", "System.Threading.Tasks",
    ];

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Descriptors.ImplicitUsingClash, Descriptors.FujuTypeClash];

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

            Compilation compilation = start.Compilation;
            var fuju = new Lazy<Dictionary<string, List<INamedTypeSymbol>>>(() => FujuTypes(compilation));
            start.RegisterSymbolAction(c => AnalyzeType(c, compilation, fuju), SymbolKind.NamedType);
        });
    }

    /// <summary>Every public top-level type under the Fuju namespace, by metadata name (<c>Name`arity</c>).</summary>
    private static Dictionary<string, List<INamedTypeSymbol>> FujuTypes(Compilation compilation)
    {
        var types = new Dictionary<string, List<INamedTypeSymbol>>(StringComparer.Ordinal);
        foreach (INamespaceSymbol root in compilation.GlobalNamespace.GetNamespaceMembers())
        {
            if (root.Name == "Fuju")
                Collect(root, types);
        }

        return types;

        static void Collect(INamespaceSymbol ns, Dictionary<string, List<INamedTypeSymbol>> types)
        {
            foreach (INamedTypeSymbol type in ns.GetTypeMembers())
            {
                if (type.DeclaredAccessibility != Accessibility.Public)
                    continue;
                if (!types.TryGetValue(type.MetadataName, out List<INamedTypeSymbol>? list))
                    types[type.MetadataName] = list = [];
                list.Add(type);
            }

            foreach (INamespaceSymbol nested in ns.GetNamespaceMembers())
                Collect(nested, types);
        }
    }

    private static void AnalyzeType(SymbolAnalysisContext context, Compilation compilation, Lazy<Dictionary<string, List<INamedTypeSymbol>>> fuju)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null || type.DeclaredAccessibility != Accessibility.Public)
            return;
        string own = type.ContainingNamespace.ToDisplayString();
        string metadataName = type.MetadataName; // Name`arity for a generic type.
        foreach (string ns in ImplicitNamespaces)
        {
            if (ns == own)
                continue;
            foreach (INamedTypeSymbol other in compilation.GetTypesByMetadataName(ns + "." + metadataName))
            {
                if (other.DeclaredAccessibility != Accessibility.Public
                    || SymbolEqualityComparer.Default.Equals(other.ContainingAssembly, compilation.Assembly))
                {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(Descriptors.ImplicitUsingClash, type.Locations[0],
                    type.ToDisplayString(), other.ToDisplayString(), own));
                return;
            }
        }

        if (!fuju.Value.TryGetValue(metadataName, out List<INamedTypeSymbol>? namesakes))
            return;
        foreach (INamedTypeSymbol other in namesakes)
        {
            if (SymbolEqualityComparer.Default.Equals(other.ContainingNamespace, type.ContainingNamespace))
                continue;
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.FujuTypeClash, type.Locations[0],
                type.ToDisplayString(), other.ToDisplayString()));
            return;
        }
    }
}
