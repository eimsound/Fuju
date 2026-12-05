using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fuju.Generators;

/// <summary>The build properties that decide the entry point.</summary>
internal sealed record BuildSettings(
    string Platform,
    string RuntimeIdentifier,
    string TargetPlatformIdentifier,
    string SdkRuntimeIdentifier,
    string OutputType,
    bool Generate,
    string DocumentMediaTypes)
{
    public static BuildSettings From(AnalyzerConfigOptions options) => new(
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
    string? MissingMember = null)
{
    public EntryKind ResolvedKind => OverrideKind ?? Target?.Kind ?? EntryKind.Main;

    public string ResolvedQualifiedPlatformType => QualifiedPlatformType ?? (Target is null ? "" : "global::" + Target.PlatformType);

    public string ResolvedDisplayPlatformType => DisplayPlatformType ?? (Target is null ? "" : Target.PlatformType);

    public static EntryPointPlan Resolve(Compilation compilation, BuildSettings settings)
    {
        (PlatformTarget? target, string source) = Select(settings);
        if (target is null)
            return new EntryPointPlan(null, source, PlatformStatus.Missing, false, false, false, settings.OutputType, settings.DocumentMediaTypes);

        List<RegisteredPlatform> registrations = FindRegistrations(compilation, target.Id);
        bool hasRegistration = registrations.Count > 0;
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
            PlatformStatus status;
            bool disposable = false;
            string? missingMember = null;

            if (reg.KindValue is not (0 or 1))
            {
                status = PlatformStatus.InvalidRegistration;
                missingMember = "supported entry kind";
            }
            else if (reg.Type is not INamedTypeSymbol named || named.IsGenericType || !IsPubliclyAccessible(named))
            {
                status = PlatformStatus.InvalidRegistration;
                missingMember = reg.KindValue == 0 ? "public parameterless constructor" : "public static Task<int> RunAsync(Fuju.App) method";
            }
            else if (reg.KindValue == 0)
            {
                if (named.IsAbstract || !HasParameterlessConstructor(named))
                {
                    status = PlatformStatus.InvalidRegistration;
                    missingMember = "public parameterless constructor";
                }
                else
                {
                    status = PlatformStatus.Ready;
                    disposable = ImplementsDisposable(named);
                }
            }
            else
            {
                if (!HasAsyncRunMethod(named))
                {
                    status = PlatformStatus.InvalidRegistration;
                    missingMember = "public static Task<int> RunAsync(Fuju.App) method";
                }
                else
                {
                    status = PlatformStatus.Ready;
                }
            }

            return new EntryPointPlan(
                target, source, status, disposable,
                settings.Generate && !outputMismatch, outputMismatch,
                settings.OutputType, settings.DocumentMediaTypes,
                QualifiedPlatformType: reg.QualifiedName,
                DisplayPlatformType: reg.DisplayName,
                OverrideKind: kind,
                HasRegistration: true,
                MissingMember: missingMember);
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

    private static List<RegisteredPlatform> FindRegistrations(Compilation compilation, string targetId)
    {
        var results = new List<RegisteredPlatform>();
        INamedTypeSymbol? attrSymbol = compilation.GetTypeByMetadataName(KnownNames.PlatformEntryAttribute);
        if (attrSymbol is null)
            return results;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (IAssemblySymbol assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            foreach (AttributeData attr in assembly.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attr.AttributeClass, attrSymbol))
                    continue;
                if (attr.ConstructorArguments.Length != 3)
                    continue;
                if (attr.ConstructorArguments[0].Value is not string platformName
                    || !string.Equals(platformName, targetId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (attr.ConstructorArguments[1].Value is not ITypeSymbol typeSymbol)
                    continue;

                byte kindValue = attr.ConstructorArguments[2].Value switch
                {
                    byte b => b,
                    sbyte sb => (byte)sb,
                    int i => (byte)i,
                    _ => byte.MaxValue,
                };

                string displayName = typeSymbol.ToDisplayString();
                string qualifiedName = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                string key = qualifiedName + "|" + kindValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (seen.Add(key))
                    results.Add(new RegisteredPlatform(typeSymbol, displayName, qualifiedName, kindValue));
            }
        }

        results.Sort(static (a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));
        return results;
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
    /// The target: <c>FujuPlatform</c> if set, else the runtime identifier being built for, else the target
    /// framework's platform, else the SDK's own runtime identifier (a plain <c>dotnet run</c> or
    /// <c>dotnet watch</c> runs on the machine that builds).
    /// </summary>
    private static (PlatformTarget? Target, string Source) Select(BuildSettings settings)
    {
        if (settings.Platform.Length > 0)
            return (PlatformTarget.FromId(settings.Platform), "FujuPlatform=" + settings.Platform);
        if (settings.RuntimeIdentifier.Length > 0)
            return (PlatformTarget.FromRuntimeIdentifier(settings.RuntimeIdentifier), settings.RuntimeIdentifier);
        if (settings.TargetPlatformIdentifier.Length > 0 && PlatformTarget.FromTargetPlatform(settings.TargetPlatformIdentifier) is { } byFramework)
            return (byFramework, "target platform " + settings.TargetPlatformIdentifier);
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

    private readonly struct RegisteredPlatform(ITypeSymbol type, string displayName, string qualifiedName, byte kindValue)
    {
        public ITypeSymbol Type { get; } = type;
        public string DisplayName { get; } = displayName;
        public string QualifiedName { get; } = qualifiedName;
        public byte KindValue { get; } = kindValue;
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

    /// <summary>The registered platform type does not match its declared entry kind.</summary>
    InvalidRegistration,
}
