namespace Fuju;

/// <summary>How a password box masks what is typed into it; see <see cref="TextEditorNode.PasswordMasking"/>.</summary>
public enum PasswordMasking : byte
{
    /// <summary>Every character is masked at once: the default, as Windows and macOS password fields do.</summary>
    All,

    /// <summary>
    /// A character typed is shown as it is for a moment (1.5 s, Android's) or until the next edit, then masked, as on a
    /// phone. Pasted text, text typed over a selection and an input method's text are masked at once.
    /// </summary>
    RevealLastTyped,

    /// <summary>
    /// As the system's own password fields do (<see cref="Platform.SystemAppearance.ShowsTypedPasswordCharacters"/>):
    /// <see cref="RevealLastTyped"/> on iOS and on Android while "Show passwords" is on, <see cref="All"/> elsewhere.
    /// </summary>
    System,
}
