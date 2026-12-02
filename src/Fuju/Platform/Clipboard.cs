namespace Fuju.Platform;

/// <summary>The system clipboard, as a platform provides it through <see cref="IPlatform.Clipboard"/>.</summary>
/// <remarks>
/// <para>
/// Both operations are asynchronous because some systems only offer them that way: in a browser the
/// clipboard API returns promises, and on Wayland the clipboard's contents are read from a pipe that the
/// owning application writes to. Platforms whose clipboard is synchronous (macOS, Windows) complete the
/// returned tasks before returning them, which allocates nothing beyond the string read.
/// </para>
/// <para>
/// Call them on the UI thread. The returned tasks complete on the UI thread. Some systems only allow
/// clipboard access while the application is handling user input (a browser requires a user gesture;
/// Wayland and X11 need the serial of a recent input event): call them from an input handler, not from a
/// timer or a background continuation.
/// </para>
/// </remarks>
public interface IClipboard
{
    /// <summary>Reads the clipboard as plain text.</summary>
    /// <param name="cancellationToken">Cancels a read that has not completed (one waiting on another application, say).</param>
    /// <returns>The text, or <see langword="null"/> when the clipboard holds no text or access was refused.</returns>
    ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the clipboard's contents with plain text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Whether the clipboard now holds the text; <see langword="false"/> when access was refused.</returns>
    ValueTask<bool> SetTextAsync(string text);
}
