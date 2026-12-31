using System.Collections.Immutable;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>
/// Reports constructs that the architecture document lists as pulling large runtime components into a
/// Native AOT binary (FUJU0200–FUJU0202), in the framework's own assemblies only: those built with the
/// property <c>FujuFrameworkAssembly=true</c>.
/// </summary>
/// <remarks>
/// A native import binds directly when its library is listed as a <c>DirectPInvoke</c> or <c>FujuNativeArchive</c> item in a
/// <c>build/*.targets</c> file of the assembly, which applications import; the build passes those files to
/// the analyzer as additional files. The module of a <c>FujuWebScriptLibrary</c> item binds directly too: the item
/// comes as an additional file with that metadata, and is named after the module. A library also binds directly when the assembly declares its Apple framework
/// (<c>[assembly: Fuju.Platform.AppleFramework("CoreMedia")]</c>, which Fuju's build file turns into the item), and
/// when it is one of the system libraries Fuju.Apple's and Fuju.iOS's build files bind for every application
/// (<see cref="AppleCoreLibraries"/>). Imports are read from <c>[LibraryImport]</c> and <c>[DllImport]</c>
/// written in source (the <c>[DllImport]</c> that <c>[LibraryImport]</c> generates is not inspected again).
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NativeAotConstructAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// The libraries every Fuju application on macOS and iOS binds directly: those both Fuju.Apple.targets and
    /// Fuju.iOS.targets list (a test keeps them in step).
    /// </summary>
    internal static readonly string[] AppleCoreLibraries =
    [
        "/usr/lib/libSystem.B.dylib",
        "/usr/lib/libobjc.A.dylib",
        "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation",
        "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics",
        "/System/Library/Frameworks/CoreText.framework/CoreText",
        "/System/Library/Frameworks/Foundation.framework/Foundation",
        "/System/Library/Frameworks/Metal.framework/Metal",
        "/System/Library/Frameworks/QuartzCore.framework/QuartzCore",
        "/System/Library/Frameworks/ImageIO.framework/ImageIO",
    ];

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Descriptors.RecordStruct, Descriptors.ArrayRangeSlice, Descriptors.LazyNativeImport];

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

            DirectBinding binding = DirectBinding.Read(start.Options, start.Compilation.Assembly, start.CancellationToken);
            INamedTypeSymbol? libraryImport = start.Compilation.GetTypeByMetadataName("System.Runtime.InteropServices.LibraryImportAttribute");
            INamedTypeSymbol? range = start.Compilation.GetTypeByMetadataName("System.Range");

            start.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
            start.RegisterSymbolAction(c => AnalyzeImport(c, binding, libraryImport), SymbolKind.Method);
            if (range is not null)
                start.RegisterSyntaxNodeAction(c => AnalyzeElementAccess(c, range), SyntaxKind.ElementAccessExpression);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type is { IsRecord: true, TypeKind: TypeKind.Struct })
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.RecordStruct, type.Locations[0], type.ToDisplayString()));
    }

    private static void AnalyzeElementAccess(SyntaxNodeAnalysisContext context, INamedTypeSymbol range)
    {
        var access = (ElementAccessExpressionSyntax)context.Node;
        if (context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type is not IArrayTypeSymbol)
            return;
        foreach (ArgumentSyntax argument in access.ArgumentList.Arguments)
        {
            ITypeSymbol? type = context.SemanticModel.GetTypeInfo(argument.Expression, context.CancellationToken).Type;
            if (argument.Expression is RangeExpressionSyntax || SymbolEqualityComparer.Default.Equals(type, range))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.ArrayRangeSlice, access.GetLocation()));
                return;
            }
        }
    }

    private static void AnalyzeImport(SymbolAnalysisContext context, DirectBinding binding, INamedTypeSymbol? libraryImport)
    {
        var method = (IMethodSymbol)context.Symbol;
        string? library = null;
        if (libraryImport is not null)
        {
            foreach (AttributeData data in method.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(data.AttributeClass, libraryImport)
                    && data.ConstructorArguments.Length == 1
                    && data.ConstructorArguments[0].Value is string name)
                {
                    library = name;
                }
            }
        }

        // A [DllImport] written in source; the ones [LibraryImport] generates are skipped as generated code.
        library ??= method.GetDllImportData()?.ModuleName;
        if (library is null || binding.Binds(library))
            return;

        string advice = binding.HasTargets
            ? "list it as <DirectPInvoke Include=\"" + library + "\" /> or declare its FujuNativeArchive in the assembly's build/*.targets, name the script that implements it on the web as a FujuWebScriptLibrary item, or resolve the function once and call it through a function pointer"
            : "the assembly has no build/*.targets file listing libraries for direct binding; add one that applications import, or resolve the function once and call it through a function pointer";
        context.ReportDiagnostic(Diagnostic.Create(Descriptors.LazyNativeImport, method.Locations[0], method.Name, library, advice));
    }

    /// <summary>The libraries the assembly's targets files, attributes and web scripts declare for direct binding.</summary>
    private sealed class DirectBinding(HashSet<string> libraries, bool hasTargets)
    {
        private const string WebScriptLibrary = "build_metadata.AdditionalFiles.FujuWebScriptLibrary";

        public bool HasTargets { get; } = hasTargets;

        public static DirectBinding Read(AnalyzerOptions options, IAssemblySymbol assembly, CancellationToken token)
        {
            var libraries = new HashSet<string>(AppleCoreLibraries, StringComparer.OrdinalIgnoreCase);
            bool any = false;
            foreach (AttributeData data in assembly.GetAttributes())
            {
                if (data.AttributeClass?.ToDisplayString() == "Fuju.Platform.AppleFrameworkAttribute"
                    && data.ConstructorArguments.Length == 1
                    && data.ConstructorArguments[0].Value is string framework)
                {
                    libraries.Add("/System/Library/Frameworks/" + framework + ".framework/" + framework);
                    any = true;
                }
            }

            foreach (AdditionalText file in options.AdditionalFiles)
            {
                if (options.AnalyzerConfigOptionsProvider.GetOptions(file).TryGetValue(WebScriptLibrary, out string? script)
                    && string.Equals(script, "true", StringComparison.OrdinalIgnoreCase))
                {
                    libraries.Add(ModuleOf(file.Path));
                    any = true;
                    continue;
                }

                if (!file.Path.EndsWith(".targets", StringComparison.OrdinalIgnoreCase))
                    continue;
                any = true;
                XDocument project;
                try
                {
                    project = XDocument.Parse(file.GetText(token)?.ToString() ?? "");
                }
                catch (XmlException)
                {
                    // The file can be incomplete while it is being edited.
                    continue;
                }

                foreach (XElement item in project.Descendants())
                {
                    if (item.Name.LocalName is not ("DirectPInvoke" or "FujuNativeArchive")
                        || item.Attribute("Include")?.Value is not string value)
                    {
                        continue;
                    }

                    // DirectPInvoke may name one entry point of a library: "library!Function".
                    int bang = value.IndexOf('!');
                    libraries.Add(bang >= 0 ? value.Substring(0, bang) : value);
                }
            }

            return new DirectBinding(libraries, any);
        }

        /// <summary>The module a script implements, as Fuju.Web.targets names it: the file's name without .js and .lib.</summary>
        private static string ModuleOf(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return name.EndsWith(".lib", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name;
        }

        public bool Binds(string library)
        {
            if (libraries.Contains(library))
                return true;
            // Windows names are matched with or without their extension.
            return library.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                && libraries.Contains(library.Substring(0, library.Length - 4));
        }
    }
}
