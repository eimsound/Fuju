namespace Fuju.Platform;

// The system's "reduce transparency" setting: the member and its equality hook.
#pragma warning disable CS0282 // See SystemAppearance.cs: the struct is never marshalled.
public readonly partial struct SystemAppearance
#pragma warning restore CS0282
{
    /// <summary>
    /// Whether the user asked for less transparency: Windows' transparency effects off (<c>EnableTransparency</c>) or the
    /// battery saver on, macOS's "Reduce transparency" (<c>accessibilityDisplayShouldReduceTransparency</c>). System
    /// materials then show their solid colour; a platform says so through <see cref="IPlatformWindow.GetMaterialSupport"/>
    /// as well, so the core needs nothing more, but an application's own translucent surfaces may follow it.
    /// <see langword="false"/> where the system reports nothing (Linux).
    /// </summary>
    public bool ReducesTransparency { get; init; }

    private bool TransparencyEqual(in SystemAppearance other) => ReducesTransparency == other.ReducesTransparency;
}
