using System.Globalization;
using System.Text;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>A remembered window placement: the normal (restored) bounds and the state, in the backend's units.</summary>
internal struct SavedPlacement
{
    /// <summary>Whether <see cref="X"/> and <see cref="Y"/> are known (X11 remembers a position; Wayland cannot).</summary>
    public bool HasPosition;

    /// <summary>The content's top-left corner, in logical pixels from the primary work area's top-left corner.</summary>
    public int X;

    /// <inheritdoc cref="X"/>
    public int Y;

    /// <summary>The normal content size, in logical pixels.</summary>
    public int Width;

    /// <inheritdoc cref="Width"/>
    public int Height;

    /// <summary>The state the window was in.</summary>
    public WindowState State;
}

/// <summary>
/// Remembered placements (<see cref="WindowOptions.PlacementKey"/>) on Linux: one small text file per key,
/// <c>$XDG_STATE_HOME/&lt;id&gt;/placements/&lt;key&gt;</c>, in the application's own state directory
/// (<see cref="ApplicationDirectories.State"/>, named by its identifier; <c>$XDG_STATE_HOME</c> defaults to
/// <c>~/.local/state</c>), written when the window closes and read when it is created.
/// </summary>
/// <remarks>
/// The file is one line, <c>fuju-placement 1 &lt;x&gt; &lt;y&gt; &lt;width&gt; &lt;height&gt; &lt;state&gt;</c>, with
/// <c>-</c> for an unknown position and the state as <c>normal</c>, <c>maximized</c>, <c>minimized</c> or
/// <c>fullscreen</c>; numbers are logical pixels. A key is used as the file name with every character outside
/// <c>A–Z a–z 0–9 . _ -</c> (and a leading dot) written as <c>%XX</c> of its UTF-8 bytes. A file that cannot be read or
/// parsed counts as no placement; one that cannot be written is skipped.
/// </remarks>
internal static class PlacementStore
{
    private const string Magic = "fuju-placement";

    /// <summary>The directory placements are kept in.</summary>
    internal static string Directory(LinuxPlatform platform)
    {
        if (platform.PlacementDirectory is { } overridden)
            return overridden;
        return System.IO.Path.Combine(ApplicationDirectories.State, "placements");
    }

    /// <summary>The file name for a key.</summary>
    internal static string FileName(string key)
    {
        StringBuilder name = new(key.Length);
        Span<byte> utf8 = stackalloc byte[4];
        for (int i = 0; i < key.Length; i++)
        {
            char c = key[i];
            bool plain = c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '-' || (c == '.' && i > 0);
            if (plain)
            {
                name.Append(c);
                continue;
            }
            int length = char.IsHighSurrogate(c) && i + 1 < key.Length && char.IsLowSurrogate(key[i + 1])
                ? Encoding.UTF8.GetBytes(key.AsSpan(i++, 2), utf8)
                : Encoding.UTF8.GetBytes(key.AsSpan(i, 1), utf8);
            for (int b = 0; b < length; b++)
                name.Append('%').Append(utf8[b].ToString("X2", CultureInfo.InvariantCulture));
        }
        return name.Length == 0 ? "%" : name.ToString();
    }

    /// <summary>Reads the placement remembered under <paramref name="key"/>; false if there is none.</summary>
    public static bool TryRead(LinuxPlatform platform, string key, out SavedPlacement placement)
    {
        placement = default;
        string text;
        try
        {
            string file = System.IO.Path.Combine(Directory(platform), FileName(key));
            if (!File.Exists(file))
                return false;
            text = File.ReadAllText(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        return TryParse(text, out placement);
    }

    /// <summary>Parses the file's text.</summary>
    internal static bool TryParse(string text, out SavedPlacement placement)
    {
        placement = default;
        string[] parts = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 7 || parts[0] != Magic || parts[1] != "1")
            return false;
        bool hasPosition = parts[2] != "-" && parts[3] != "-";
        int x = 0, y = 0;
        if (hasPosition && (!Integer(parts[2], out x) || !Integer(parts[3], out y)))
            return false;
        if (!Integer(parts[4], out int width) || !Integer(parts[5], out int height) || width <= 0 || height <= 0)
            return false;
        WindowState state;
        switch (parts[6])
        {
            case "normal":
                state = WindowState.Normal;
                break;
            case "maximized":
                state = WindowState.Maximized;
                break;
            case "minimized":
                state = WindowState.Minimized;
                break;
            case "fullscreen":
                state = WindowState.FullScreen;
                break;
            default:
                return false;
        }
        placement = new SavedPlacement { HasPosition = hasPosition, X = x, Y = y, Width = width, Height = height, State = state };
        return true;
    }

    /// <summary>The file's text for a placement.</summary>
    internal static string Format(in SavedPlacement placement)
    {
        string state = placement.State switch
        {
            WindowState.Maximized => "maximized",
            WindowState.Minimized => "minimized",
            WindowState.FullScreen => "fullscreen",
            _ => "normal",
        };
        CultureInfo c = CultureInfo.InvariantCulture;
        return Magic + " 1 " + (placement.HasPosition ? placement.X.ToString(c) + " " + placement.Y.ToString(c) : "- -") + " " +
            placement.Width.ToString(c) + " " + placement.Height.ToString(c) + " " + state + "\n";
    }

    /// <summary>Remembers a placement under <paramref name="key"/>, replacing the file atomically.</summary>
    public static void Write(LinuxPlatform platform, string key, in SavedPlacement placement)
    {
        try
        {
            string directory = Directory(platform);
            if (!OperatingSystem.IsWindows())
                System.IO.Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            string file = System.IO.Path.Combine(directory, FileName(key));
            string temporary = file + ".tmp-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
            File.WriteAllText(temporary, Format(placement));
            File.Move(temporary, file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool Integer(string text, out int value) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
}
