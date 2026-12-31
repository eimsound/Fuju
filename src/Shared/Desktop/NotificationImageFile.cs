using System.Globalization;
using Fuju.Imaging;

namespace Fuju.Platform;

/// <summary>
/// A notification's picture as a PNG file, for the systems that take a notification's picture by its address. Compiled
/// into each platform assembly that needs it.
/// </summary>
internal sealed class NotificationImageFile : IDisposable
{
    private static readonly string s_run = Guid.NewGuid().ToString("N")[..12];
    private static int s_next;

    private NotificationImageFile(string path) => Path = path;

    /// <summary>The file's full path.</summary>
    public string Path { get; }

    /// <summary>Writes a picture to a file of its own in a folder, which is made if it is missing. Off the UI thread.</summary>
    public static NotificationImageFile Write(string folder, DecodedImage image)
    {
        byte[] png = ClipboardImage.EncodePng(image);
        Directory.CreateDirectory(folder);
        string path = System.IO.Path.Combine(folder, s_run + "-" + Interlocked.Increment(ref s_next).ToString(CultureInfo.InvariantCulture) + ".png");
        File.WriteAllBytes(path, png);
        return new NotificationImageFile(path);
    }

    /// <summary>Whether a file in the folder was written by an earlier run.</summary>
    public static bool IsFromEarlierRun(string path) => !System.IO.Path.GetFileName(path).StartsWith(s_run, StringComparison.Ordinal);

    /// <summary>Deletes the file; one in use, or already taken by the system, is left alone.</summary>
    public void Dispose() => Delete(Path);

    /// <summary>Deletes a file if it is there and can be deleted.</summary>
    public static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
