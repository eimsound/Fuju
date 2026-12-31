using System.Text;
using Fuju.Linux.Portal;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>
/// Files on the clipboard, as the file managers of Linux put them there: <c>text/uri-list</c>, which every application
/// reads, and beside it whether they were copied or cut, in the way each family of desktops says it.
/// </summary>
/// <remarks>
/// GNOME Files, Nemo, Caja, Thunar and PCManFM write <c>x-special/gnome-copied-files</c>: a line <c>copy</c> or
/// <c>cut</c>, then a URI per line, with no line end after the last. KDE's Dolphin writes
/// <c>application/x-kde-cutselection</c> with <c>1</c> for files that were cut. Each reads only its own, so both are
/// written. For applications in a sandbox a key of the document portal goes first (<see cref="FileTransfer"/>).
/// </remarks>
internal sealed class ClipboardFiles
{
    public const string GnomeCopiedFiles = "x-special/gnome-copied-files";
    public const string KdeCutSelection = "application/x-kde-cutselection";

    /// <summary>The types that name files by URI, the first offered one first.</summary>
    public static readonly string[] ReadTypes = [DragFormats.UriList, GnomeCopiedFiles];

    /// <summary>Every type files are read from, the first offered one first.</summary>
    public static readonly string[] OfferedTypes = [.. FileTransfer.Types, .. ReadTypes];

    /// <summary>The types that say whether files were cut, the first offered one first.</summary>
    public static readonly string[] CutTypes = [GnomeCopiedFiles, KdeCutSelection];

    private readonly string[] _paths;

    private ClipboardFiles(string[] paths, bool cut, LinuxPlatform? transfers)
    {
        _paths = paths;
        IsCut = cut;
        var uris = new StringBuilder();
        var gnome = new StringBuilder(cut ? "cut" : "copy");
        foreach (string path in paths)
        {
            string uri = DragFormats.FileUri(path);
            uris.Append(uri).Append("\r\n");
            gnome.Append('\n').Append(uri);
        }

        Types = [DragFormats.UriList, GnomeCopiedFiles, KdeCutSelection];
        Data = [Encoding.UTF8.GetBytes(uris.ToString()), Encoding.UTF8.GetBytes(gnome.ToString()), cut ? "1"u8.ToArray() : "0"u8.ToArray()];
        if (transfers is null)
            return;
        Types = [FileTransfer.Type, .. Types];
        Data = [[], .. Data];
        StartTransfer = done => FileTransfer.Start(transfers, paths, done);
    }

    /// <summary>The types the files are offered in.</summary>
    public string[] Types { get; }

    /// <summary>The bytes of each of <see cref="Types"/>; none for <see cref="FileTransfer.Type"/>, whose key is made for each request.</summary>
    public byte[][] Data { get; }

    /// <summary>
    /// Registers the files with the document portal and gives the key, or null when it refused them; null where
    /// <see cref="FileTransfer.Type"/> is not offered. (A delegate, so that the clipboard's serving code does not hold the
    /// portal's in an application that copies no files.)
    /// </summary>
    public Action<Action<byte[]?>>? StartTransfer { get; }

    /// <summary>Whether a requested type is the portal's.</summary>
    public bool IsTransfer(int index) => StartTransfer is not null && index == 0;

    /// <summary>Whether whoever pastes the files moves them.</summary>
    public bool IsCut { get; }

    /// <summary>The files as a read gives them.</summary>
    public StorageItem[] Items => Array.ConvertAll(_paths, StorageItem.FromPath);

    /// <summary>The clipboard's form of files; null when there are none or one has no path.</summary>
    /// <param name="files">The files.</param>
    /// <param name="cut">Whether they are to be moved.</param>
    /// <param name="platform">The platform to offer them through the document portal on, where it runs; null for none.</param>
    public static ClipboardFiles? From(IReadOnlyList<StorageItem> files, bool cut, LinuxPlatform? platform = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
            return null;
        var paths = new string[files.Count];
        for (int i = 0; i < paths.Length; i++)
        {
            if (files[i].LocalPath is not { Length: > 0 } path)
                return null;
            paths[i] = path;
        }

        return new ClipboardFiles(paths, cut, platform is not null && FileTransfer.IsAvailable(platform) ? platform : null);
    }

    /// <summary>One of <see cref="Types"/> as text, or null when the files are not offered in the type.</summary>
    public string? Get(string mimeType)
    {
        int index = Array.FindIndex(Types, type => string.Equals(type, mimeType, StringComparison.OrdinalIgnoreCase));
        return index < 0 || IsTransfer(index) ? null : Encoding.UTF8.GetString(Data[index]);
    }

    /// <summary>The local files of one of <see cref="ReadTypes"/>; null when it names none.</summary>
    public static StorageItem[]? Read(byte[]? data) =>
        data is null ? null : DragFormats.Decode(DataFormat.Files, DragFormats.UriList, data) as StorageItem[]; // "copy" and "cut" are no URI.

    /// <inheritdoc cref="SaysCut"/>
    public static async Task<bool> SaysCutAsync(Task<byte[]?> data) => await data.ConfigureAwait(true) is { } bytes && SaysCut(bytes);

    /// <summary>
    /// The files another application copied: through the document portal where it offers a key, else, or when the portal
    /// does not give them, by their URIs.
    /// </summary>
    /// <param name="platform">The platform.</param>
    /// <param name="read">Reads the first of some types the clipboard offers.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public static async Task<StorageItem[]?> ReadAsync(LinuxPlatform platform, Func<string[], Task<ClipboardData?>> read, CancellationToken cancellationToken)
    {
        ClipboardData? data = await read(OfferedTypes).ConfigureAwait(true);
        if (data is not null && FileTransfer.IsType(data.Type))
        {
            if (await FileTransfer.RetrieveAsync(platform, data.Bytes, cancellationToken).ConfigureAwait(true) is { } files)
                return files;
            data = await read(ReadTypes).ConfigureAwait(true);
        }

        return Read(data?.Bytes);
    }

    /// <inheritdoc cref="SaysCut"/>
    public static async Task<bool> SaysCutAsync(Task<ClipboardData?> read) => await read.ConfigureAwait(true) is { } data && SaysCut(data.Bytes);

    /// <summary>Whether the bytes of one of <see cref="CutTypes"/> say that the files were cut.</summary>
    public static bool SaysCut(ReadOnlySpan<byte> data)
    {
        int end = data.IndexOfAny((byte)'\n', (byte)'\r', (byte)0);
        ReadOnlySpan<byte> line = end < 0 ? data : data[..end];
        return line.SequenceEqual("cut"u8) || line.SequenceEqual("1"u8);
    }
}
