namespace Fuju.Platform;

// The system's "always show scroll bars" setting: the member and its equality hook. It takes no part in the hash code
// (equal values still hash equally; boxing the enum would keep all of Enum's formatting).
#pragma warning disable CS0282 // See SystemAppearance.cs: the struct is never marshalled.
public readonly partial struct SystemAppearance
#pragma warning restore CS0282
{
    /// <summary>
    /// How the system shows scroll bars: whether they hide, and whether a bar that stays takes space from the content
    /// (see <see cref="ScrollBarMode"/> for what each platform reports). <see cref="ScrollBarMode.AutoHide"/> by default.
    /// </summary>
    public ScrollBarMode ScrollBars { get; init; }

    private bool ScrollBarsEqual(in SystemAppearance other) => ScrollBars == other.ScrollBars;
}
