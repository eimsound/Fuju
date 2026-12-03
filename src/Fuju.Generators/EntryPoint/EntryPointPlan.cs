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
internal sealed record EntryPointPlan(
    PlatformTarget? Target,
    string Source,
    PlatformStatus Status,
    bool PlatformIsDisposable,
    bool Generate,
    bool OutputMismatch,
    string OutputType,
    string DocumentMediaTypes = "")
{
    public static EntryPointPlan Resolve(Compilation compilation, BuildSettings settings)
    {
        (PlatformTarget? target, string source) = Select(settings);
        if (target is null)
            return new EntryPointPlan(null, source, PlatformStatus.Missing, false, false, false, settings.OutputType, settings.DocumentMediaTypes);

        bool executable = compilation.Options.OutputKind is OutputKind.ConsoleApplication or OutputKind.WindowsApplication
            && settings.IsExecutable;
        bool outputMismatch = target.Kind != EntryKind.AndroidActivity && !executable;

        INamedTypeSymbol? platform = compilation.GetTypeByMetadataName(target.PlatformType);
        PlatformStatus status;
        bool disposable = false;
        if (platform is null)
        {
            status = PlatformStatus.Missing;
        }
        else if (target.Kind == EntryKind.Main && !HasParameterlessConstructor(platform))
        {
            status = PlatformStatus.NoConstructor;
        }
        else
        {
            status = PlatformStatus.Ready;
            foreach (INamedTypeSymbol type in platform.AllInterfaces)
            {
                if (type.SpecialType == SpecialType.System_IDisposable)
                    disposable = true;
            }
        }

        return new EntryPointPlan(target, source, status, disposable, settings.Generate && !outputMismatch, outputMismatch, settings.OutputType,
            settings.DocumentMediaTypes);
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
}
