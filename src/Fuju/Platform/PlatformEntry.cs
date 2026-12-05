namespace Fuju.Platform;

/// <summary>How a platform's host starts an application: the shape of the entry point <c>[Main]</c> generates for it.</summary>
public enum PlatformEntryKind : byte
{
    /// <summary>
    /// A process <c>Main</c> that creates the platform with its public parameterless constructor and calls
    /// <see cref="App.Run(App, IPlatform)"/>, which returns when the event loop ends.
    /// </summary>
    Main = 0,

    /// <summary>
    /// A <c>Main</c> that returns to its host's event loop: it calls the platform type's
    /// <c>public static Task&lt;int&gt; RunAsync(App app)</c> and returns its task.
    /// </summary>
    Async = 1,
}

/// <summary>
/// Declares, on a platform's assembly, the platform an application's <c>[Main]</c> entry point starts when the
/// application is built for <see cref="Platform"/> and references the assembly.
/// </summary>
/// <remarks>
/// The attribute is read only by the entry-point generator, at build time; it reports a registration it cannot use
/// (no platform name, no type, a type it cannot start) as FUJU0018, and leaves out one with an argument that does not
/// compile, which the compiler reports in the platform's project.
/// </remarks>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class PlatformEntryAttribute : Attribute
{
    /// <summary>Declares the entry-point platform type for <paramref name="platform"/>.</summary>
    /// <param name="platform">The <c>FujuPlatform</c> value it serves: <c>macos</c>, <c>windows</c>, <c>linux</c>, <c>android</c>, <c>ios</c> or <c>browser</c>.</param>
    /// <param name="platformType">The platform type started by the generated entry point.</param>
    /// <param name="kind">How the generated entry point starts the platform.</param>
    public PlatformEntryAttribute(string platform, Type platformType, PlatformEntryKind kind)
    {
        Platform = platform;
        PlatformType = platformType;
        Kind = kind;
    }

    /// <summary>
    /// The <c>FujuPlatform</c> value it serves: macos, windows, linux, android, ios or browser; <see langword="null"/> if
    /// the registration passed none, which FUJU0018 reports.
    /// </summary>
    public string? Platform { get; }

    /// <summary>
    /// The platform type started by the generated entry point; <see langword="null"/> if the registration passed none,
    /// which FUJU0018 reports.
    /// </summary>
    public Type? PlatformType { get; }

    /// <summary>How the generated entry point starts the platform.</summary>
    public PlatformEntryKind Kind { get; }
}
