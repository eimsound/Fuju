namespace Fuju.Platform;

/// <summary>
/// Files a drag carries as contents rather than as paths (a mail's attachment, a file inside an archive): written to a
/// folder of the drop's own in the temporary directory, read-only, and deleted when the application ends. Compiled into
/// each platform assembly that needs it. UI thread only, but for <see cref="Take"/>.
/// </summary>
internal static class DroppedFiles
{
    private static readonly List<string> s_folders = [];

    /// <summary>A new folder that only the user can read.</summary>
    public static string NewFolder()
    {
        string folder = Directory.CreateTempSubdirectory("fuju-drop-").FullName;
        s_folders.Add(folder);
        return folder;
    }

    /// <summary>
    /// The path in the folder for a file the source named: the name's folders are made, whatever could lead out of the
    /// folder or name something other than a file is replaced, and a name already taken gets a number.
    /// </summary>
    /// <param name="folder">The drop's folder.</param>
    /// <param name="name">A file name, or a relative path with either separator.</param>
    /// <param name="top">The first part of the path: the item in the drop's folder that holds the file.</param>
    public static string PathFor(string folder, string name, out string top)
    {
        string[] parts = name.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            parts = [""];
        for (int i = 0; i < parts.Length; i++)
            parts[i] = SafeName(parts[i]);
        string parent = Path.Combine([folder, .. parts.AsSpan(0, parts.Length - 1)]);
        Directory.CreateDirectory(parent);
        string path = Path.Combine(parent, parts[^1]);
        for (int n = 2; File.Exists(path) || (parts.Length == 1 && Directory.Exists(path)); n++)
        {
            path = Path.Combine(parent, Path.GetFileNameWithoutExtension(parts[^1]) + " (" + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")"
                + Path.GetExtension(parts[^1]));
        }

        top = parts.Length == 1 ? path : Path.Combine(folder, parts[0]);
        return path;
    }

    /// <summary>One part of a path as a plain file name on every system.</summary>
    internal static string SafeName(string part)
    {
        char[] chars = part.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] < ' ' || "<>:\"/\\|?*".Contains(chars[i]))
                chars[i] = '_';
        }

        string name = new string(chars).TrimEnd(' ', '.'); // Windows drops them, so "a." and ".." would name something else.
        if (name.Length == 0)
            return "_";
        int dot = name.IndexOf('.');
        string stem = (dot < 0 ? name : name[..dot]).TrimEnd().ToUpperInvariant();
        bool device = stem is "CON" or "PRN" or "AUX" or "NUL" // Windows opens the device of that name, whatever the extension.
            || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsAsciiDigit(stem[3]));
        return device ? "_" + name : name;
    }

    /// <summary>Marks a written file read-only: it is a copy, and what is written to it would be lost.</summary>
    public static void Take(string path)
    {
        try
        {
            if (File.Exists(path))
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Deletes every folder of this run; what is still in use is left to the system's cleaning of temporary files.</summary>
    public static void DeleteAll()
    {
        foreach (string folder in s_folders)
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal); // Windows deletes no read-only file.
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        s_folders.Clear();
    }
}
