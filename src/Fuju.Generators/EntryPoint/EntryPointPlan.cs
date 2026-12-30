using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>The build properties that decide the entry point.</summary>
internal sealed record BuildSettings(
    string AppPlatform,
    string AppPlatformSource,
    string Platform,
    string RuntimeIdentifier,
    string TargetPlatformIdentifier,
    string SdkRuntimeIdentifier,
    string OutputType,
    bool Generate,
    string DocumentMediaTypes)
{
    public static BuildSettings From(AnalyzerConfigOptions options) => new(
        Read(options, KnownNames.Properties.AppPlatform),
        Read(options, KnownNames.Properties.AppPlatformSource),
        Read(options, KnownNames.Properties.Platform),
        Read(options, KnownNames.Properties.RuntimeIdentifier),
        Read(options, KnownNames.Properties.TargetPlatformIdentifier),
        Read(options, KnownNames.Properties.SdkRuntimeIdentifier),
        Read(options, KnownNames.Properties.OutputType),
        !string.Equals(Read(options, KnownNames.Properties.GenerateEntryPoint), "false", StringComparison.OrdinalIgnoreCase),
        Read(options, KnownNames.Properties.DocumentMediaTypes));

    /// <summary>Whether the project builds an executable.</summary>
    public bool IsExecutable =>
        string.Equals(OutputType, "Exe", StringComparison.OrdinalIgnoreCase)
        || string.Equals(OutputType, "WinExe", StringComparison.OrdinalIgnoreCase)
        || OutputType.Length == 0; // Not passed (a compilation outside MSBuild): decided by the compilation's kind instead.

    private static string Read(AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out string? value) && value is not null ? value.Trim() : "";
}

/// <summary>What the build is for and whether its platform is available; the same for the generator and the analyzer.</summary>
/// <param name="Target">The selected platform, or <see langword="null"/> when none matches <see cref="Source"/>.</param>
/// <param name="Source">What selected it, for messages: a runtime identifier, a target platform or a <c>FujuPlatform</c> value.</param>
/// <param name="Status">Whether the platform type is there and can be created.</param>
/// <param name="PlatformIsDisposable">Whether the platform type implements <see cref="IDisposable"/>.</param>
/// <param name="Generate">Whether generation is on and the project's output can carry this kind of entry point.</param>
/// <param name="OutputMismatch">Whether the target needs an executable and the project builds something else.</param>
/// <param name="OutputType">The project's <c>OutputType</c>, for messages.</param>
/// <param name="DocumentMediaTypes">
/// The media types of the application's <c>FujuDocumentType</c> items, separated by commas (empty when it declares none),
/// which the Android activity's intent filters name.
/// </param>
/// <param name="QualifiedPlatformType">The platform type a referenced assembly registered for the target, fully qualified; <see langword="null"/> for the built-in one.</param>
/// <param name="DisplayPlatformType">The registered platform type, for messages; <see langword="null"/> for the built-in one.</param>
/// <param name="OverrideKind">The kind of entry point the registration asks for; <see langword="null"/> for the target's own.</param>
/// <param name="HasRegistration">Whether a referenced assembly registered a platform (<c>[assembly: PlatformEntry]</c>) that this plan uses or reports.</param>
/// <param name="DuplicateFirst">With <see cref="PlatformStatus.DuplicateRegistration"/>, the first of two platform types registered for the target.</param>
/// <param name="DuplicateSecond">With <see cref="PlatformStatus.DuplicateRegistration"/>, the second.</param>
/// <param name="InvalidReason">With <see cref="PlatformStatus.InvalidRegistration"/>, what is wrong with the registration, for the message.</param>
/// <param name="InvalidPlatformName">
/// With <see cref="PlatformStatus.InvalidRegistration"/>, the platform the registration names, for the message, when it is not the target's.
/// </param>
internal sealed record EntryPointPlan(
    PlatformTarget? Target,
    string Source,
    PlatformStatus Status,
    bool PlatformIsDisposable,
    bool Generate,
    bool OutputMismatch,
    string OutputType,
    string DocumentMediaTypes = "",
    string? QualifiedPlatformType = null,
    string? DisplayPlatformType = null,
    EntryKind? OverrideKind = null,
    bool HasRegistration = false,
    string? DuplicateFirst = null,
    string? DuplicateSecond = null,
    string? InvalidReason = null,
    string? InvalidPlatformName = null)
{
    public EntryKind ResolvedKind => OverrideKind ?? Target?.Kind ?? EntryKind.Main;

    public string ResolvedQualifiedPlatformType => QualifiedPlatformType ?? (Target is null ? "" : "global::" + Target.PlatformType);

    public string ResolvedDisplayPlatformType => DisplayPlatformType ?? (Target is null ? "" : Target.PlatformType);

    public static EntryPointPlan Resolve(Compilation compilation, BuildSettings settings)
    {
        (PlatformTarget? target, string source) = Select(settings);
        if (target is null)
            return new EntryPointPlan(null, source, PlatformStatus.Missing, false, false, false, settings.OutputType, settings.DocumentMediaTypes);

        List<RegisteredPlatform> registrations = FindRegistrations(compilation, target.Id, out RegisteredPlatform? unnamed);
        EntryKind kind = target.Kind;
        if (registrations.Count == 1)
        {
            kind = registrations[0].KindValue switch
            {
                0 => EntryKind.Main,
                1 => EntryKind.Browser,
                _ => target.Kind,
            };
        }

        bool executable = compilation.Options.OutputKind is OutputKind.ConsoleApplication or OutputKind.WindowsApplication
            && settings.IsExecutable;
        bool outputMismatch = kind != EntryKind.AndroidActivity && !executable;

        if (registrations.Count > 1)
        {
            return new EntryPointPlan(
                target, source, PlatformStatus.DuplicateRegistration, false, false, outputMismatch,
                settings.OutputType, settings.DocumentMediaTypes,
                HasRegistration: true,
                DuplicateFirst: registrations[0].DisplayName,
                DuplicateSecond: registrations[1].DisplayName);
        }

        if (registrations.Count == 1)
        {
            RegisteredPlatform reg = registrations[0];
            string? invalid = null;
            bool disposable = false;
            if (reg.Type is null)
                invalid = "the registration names no platform type";
            else if (reg.ConflictingKinds)
                invalid = "it is registered with more than one entry kind";
            else if (reg.KindValue is not (0 or 1))
                invalid = "its entry kind is neither PlatformEntryKind.Main nor PlatformEntryKind.Async";
            else if (reg.Type.TypeKind == TypeKind.Error)
                invalid = "the type cannot be found: reference the assembly that defines it";
            else if (reg.Type is not INamedTypeSymbol named || (named.TypeKind != TypeKind.Class && named.TypeKind != TypeKind.Struct)
                || named.IsGenericType || !IsPubliclyAccessible(named))
                invalid = "it is not a public non-generic class or struct";
            else if (reg.KindValue == 0 && named.IsAbstract)
                invalid = "it is abstract";
            else if (reg.KindValue == 0 && !HasParameterlessConstructor(named))
                invalid = "it has no public constructor that takes no arguments";
            else if (reg.KindValue == 1 && !HasAsyncRunMethod(named))
                invalid = "it has no public static Task<int> RunAsync(Fuju.App) method";
            else
                disposable = reg.KindValue == 0 && ImplementsDisposable(named);

            return new EntryPointPlan(
                target, source, invalid is null ? PlatformStatus.Ready : PlatformStatus.InvalidRegistration, disposable,
                settings.Generate && !outputMismatch, outputMismatch,
                settings.OutputType, settings.DocumentMediaTypes,
                QualifiedPlatformType: reg.QualifiedName,
                DisplayPlatformType: reg.DisplayName,
                OverrideKind: kind,
                HasRegistration: true,
                InvalidReason: invalid);
        }

        if (unnamed is not null)
        {
            // A registration that names no platform serves none.
            return new EntryPointPlan(
                target, source, PlatformStatus.InvalidRegistration, false, false, outputMismatch,
                settings.OutputType, settings.DocumentMediaTypes,
                DisplayPlatformType: unnamed.DisplayName,
                HasRegistration: true,
                InvalidReason: "a registration names its platform: macos, windows, linux, android, ios or browser",
                InvalidPlatformName: "''");
        }

        INamedTypeSymbol? platform = compilation.GetTypeByMetadataName(target.PlatformType);
        PlatformStatus builtInStatus;
        bool builtInDisposable = false;
        if (platform is null)
        {
            builtInStatus = PlatformStatus.Missing;
        }
        else if (target.Kind == EntryKind.Main && !HasParameterlessConstructor(platform))
        {
            builtInStatus = PlatformStatus.NoConstructor;
        }
        else
        {
            builtInStatus = PlatformStatus.Ready;
            builtInDisposable = ImplementsDisposable(platform);
        }

        return new EntryPointPlan(
            target, source, builtInStatus, builtInDisposable,
            settings.Generate && !outputMismatch, outputMismatch,
            settings.OutputType, settings.DocumentMediaTypes);
    }

    /// <summary>
    /// The platforms referenced assemblies register for <paramref name="targetId"/>, one per type, sorted by name, and the
    /// first registration that names no platform.
    /// </summary>
    private static List<RegisteredPlatform> FindRegistrations(Compilation compilation, string targetId, out RegisteredPlatform? unnamed)
    {
        var results = new List<RegisteredPlatform>();
        unnamed = null;
        INamedTypeSymbol? attrSymbol = compilation.GetTypeByMetadataName(KnownNames.PlatformEntryAttribute);
        if (attrSymbol is null)
            return results;

        AssemblyIdentity fuju = attrSymbol.ContainingAssembly.Identity;
        foreach (IAssemblySymbol assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            // Only an assembly built against Fuju can carry the attribute: the others' attributes are not decoded.
            if (!ReferencesAssembly(assembly, fuju))
                continue;
            foreach (AttributeData attr in assembly.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attr.AttributeClass, attrSymbol) || attr.ConstructorArguments.Length != 3)
                    continue;

                // An argument that does not compile (a platform project being edited) is the compiler's to report.
                if (HasErrorArgument(attr))
                    continue;
                ITypeSymbol? typeSymbol = attr.ConstructorArguments[1].Value as ITypeSymbol;
                byte kindValue = attr.ConstructorArguments[2].Value switch
                {
                    byte b => b,
                    sbyte sb => (byte)sb,
                    int i => (byte)i,
                    _ => byte.MaxValue,
                };

                string platformName = attr.ConstructorArguments[0].Value as string ?? "";
                if (string.IsNullOrWhiteSpace(platformName))
                {
                    unnamed ??= new RegisteredPlatform(typeSymbol, kindValue);
                    continue;
                }

                if (!string.Equals(platformName, targetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                var registration = new RegisteredPlatform(typeSymbol, kindValue);
                RegisteredPlatform? same = results.Find(r => r.QualifiedName == registration.QualifiedName);
                if (same is null)
                    results.Add(registration);
                else if (same.KindValue != kindValue)
                    same.ConflictingKinds = true;
            }
        }

        results.Sort(static (a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));
        return results;
    }

    private static bool HasErrorArgument(AttributeData attribute)
    {
        foreach (TypedConstant argument in attribute.ConstructorArguments)
        {
            if (argument.Kind == TypedConstantKind.Error)
                return true;
        }

        return false;
    }

    private static bool ReferencesAssembly(IAssemblySymbol assembly, AssemblyIdentity target)
    {
        foreach (IModuleSymbol module in assembly.Modules)
        {
            foreach (AssemblyIdentity identity in module.ReferencedAssemblies)
            {
                if (string.Equals(identity.Name, target.Name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    private static bool ImplementsDisposable(INamedTypeSymbol platform)
    {
        foreach (INamedTypeSymbol type in platform.AllInterfaces)
        {
            if (type.SpecialType == SpecialType.System_IDisposable)
                return true;
        }

        return false;
    }

    private static bool IsPubliclyAccessible(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
        {
            if (t.DeclaredAccessibility != Accessibility.Public)
                return false;
        }

        return true;
    }

    private static bool HasAsyncRunMethod(INamedTypeSymbol type)
    {
        foreach (ISymbol member in type.GetMembers("RunAsync"))
        {
            if (member is not IMethodSymbol method || !method.IsStatic || method.DeclaredAccessibility != Accessibility.Public || method.IsGenericMethod)
                continue;
            if (method.Parameters.Length != 1 || !SourceModel.IsNamed(method.Parameters[0].Type, KnownNames.App))
                continue;
            if (method.ReturnType is INamedTypeSymbol ret
                && SourceModel.IsNamed(ret, "System.Threading.Tasks.Task`1")
                && ret.TypeArguments.Length == 1
                && ret.TypeArguments[0].SpecialType == SpecialType.System_Int32)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Use the platform selected for the package or project reference, even if the SDK has since inferred
    /// a different runtime identifier. Projects without Fuju's selection targets fall back to FujuPlatform,
    /// the runtime identifier, the target framework platform and finally the SDK's runtime identifier.
    /// </summary>
    private static (PlatformTarget? Target, string Source) Select(BuildSettings settings)
    {
        if (settings.AppPlatform.Length > 0)
            return (PlatformTarget.FromId(settings.AppPlatform), settings.AppPlatformSource.Length > 0
                ? settings.AppPlatformSource : "target platform " + settings.AppPlatform);

        if (settings.Platform.Length > 0)
            return (PlatformTarget.FromId(settings.Platform), "FujuPlatform=" + settings.Platform);
        if (settings.RuntimeIdentifier.Length > 0)
            return (PlatformTarget.FromRuntimeIdentifier(settings.RuntimeIdentifier), settings.RuntimeIdentifier);
        if (settings.TargetPlatformIdentifier.Length > 0)
            return (PlatformTarget.FromTargetPlatform(settings.TargetPlatformIdentifier), "target platform " + settings.TargetPlatformIdentifier);
        if (settings.SdkRuntimeIdentifier.Length > 0)
            return (PlatformTarget.FromRuntimeIdentifier(settings.SdkRuntimeIdentifier), settings.SdkRuntimeIdentifier);
        return (null, "an unknown target (no runtime identifier)");
    }

    private static bool HasParameterlessConstructor(INamedTypeSymbol type)
    {
        foreach (IMethodSymbol constructor in type.InstanceConstructors)
        {
            if (constructor.DeclaredAccessibility != Accessibility.Public)
                continue;
            bool callable = true;
            foreach (IParameterSymbol parameter in constructor.Parameters)
            {
                if (!parameter.IsOptional && !parameter.IsParams)
                    callable = false;
            }

            if (callable)
                return true;
        }

        return false;
    }

    /// <summary>One platform type registered with <c>[assembly: PlatformEntry]</c>; <see cref="Type"/> is <see langword="null"/> for <c>typeof</c> of nothing.</summary>
    private sealed class RegisteredPlatform(ITypeSymbol? type, byte kindValue)
    {
        public ITypeSymbol? Type { get; } = type;

        public string DisplayName { get; } = type?.ToDisplayString() ?? "null";

        public string QualifiedName { get; } = type?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ?? "";

        public byte KindValue { get; } = kindValue;

        /// <summary>Whether the same type is registered for the target with another entry kind as well.</summary>
        public bool ConflictingKinds { get; set; }
    }
}

/// <summary>Whether the selected platform can be used.</summary>
internal enum PlatformStatus
{
    /// <summary>The platform type is available and can be created.</summary>
    Ready,

    /// <summary>No platform was selected, or its assembly is not referenced.</summary>
    Missing,

    /// <summary>The platform type has no public constructor callable without arguments.</summary>
    NoConstructor,

    /// <summary>More than one referenced assembly registered a platform for the target.</summary>
    DuplicateRegistration,

    /// <summary>A referenced assembly's platform registration cannot be used: see <see cref="EntryPointPlan.InvalidReason"/>.</summary>
    InvalidRegistration,
}
