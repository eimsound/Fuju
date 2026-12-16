using System.ComponentModel;

namespace Fuju.Generation;

/// <summary>The application language list installed by the generated primary string table, before any windows open.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ApplicationLanguages
{
    internal static string[]? Supported { get; private set; }

    /// <summary>Installs the application languages with its fallback first. Called once by generated code.</summary>
    public static void Install(string[] languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentOutOfRangeException.ThrowIfZero(languages.Length);
        Supported = (string[])languages.Clone();
    }
}
