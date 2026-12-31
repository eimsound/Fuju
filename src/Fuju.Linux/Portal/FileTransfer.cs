using System.Text;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Portal;

/// <summary>
/// Files passed between applications through the document portal (<c>org.freedesktop.portal.FileTransfer</c>), for drags
/// and the clipboard: a path means nothing to an application in a sandbox that cannot see it, so the source registers
/// the files with the portal and gives the target a key, and the target asks the portal for paths it can open.
/// </summary>
/// <remarks>
/// <para>
/// The key travels as the data of <see cref="Type"/>, beside <c>text/uri-list</c>. An application outside a sandbox gets
/// the files' own paths back, so both sides can use the portal without knowing whether the other is sandboxed.
/// </para>
/// <para>
/// <b>Giving files.</b> The type is offered when the portal is running (<see cref="DesktopPortal.HasFileTransfer"/>); a
/// sandbox starts it, so where it is not running no one needs it. A transfer is started when a target asks for the
/// key, one for each request, and the portal ends it once the files are retrieved. Nothing is registered by a copy
/// alone, and a paste gets the files as they then are.
/// </para>
/// <para>
/// <b>Taking files.</b> The type is read before <c>text/uri-list</c>, whose paths may be out of reach; when the portal
/// does not give the files, the URIs are read after all.
/// </para>
/// </remarks>
internal static class FileTransfer
{
    /// <summary>The type of a key.</summary>
    public const string Type = "application/vnd.portal.filetransfer";

    /// <summary>The name GTK gave the type first, which some applications still offer alone.</summary>
    public const string OlderType = "application/vnd.portal.files";

    internal const string BusName = "org.freedesktop.portal.Documents";
    internal const string ObjectPath = "/org/freedesktop/portal/documents";
    internal const string Interface = "org.freedesktop.portal.FileTransfer";

    /// <summary>The most descriptors one message carries.</summary>
    internal const int FilesPerCall = 16; // dbus-daemon's default max_message_unix_fds.

    private const int RetrieveTimeout = 5000; // Ours: how long a paste waits for the portal before it reads the URIs.

    /// <summary>The types a key is read from, the preferred first.</summary>
    public static readonly string[] Types = [Type, OlderType];

    /// <summary>Whether a type's data is a key.</summary>
    public static bool IsType(string type) => type is Type or OlderType;

    /// <summary>The offered type that carries a key, or null.</summary>
    public static string? TypeIn(string[] offered) =>
        Array.IndexOf(offered, Type) >= 0 ? Type : Array.IndexOf(offered, OlderType) >= 0 ? OlderType : null;

    /// <summary>Whether files can be given through the portal now.</summary>
    public static bool IsAvailable(LinuxPlatform platform) => platform.OpenDesktopPortal(out _)?.HasFileTransfer() == true;

    /// <summary>
    /// Registers files with the portal and calls <paramref name="done"/> with the key's bytes, or with null when the portal
    /// refused them.
    /// </summary>
    public static async void Start(LinuxPlatform platform, string[] paths, Action<byte[]?> done)
    {
        byte[]? key = null;
        try
        {
            if (platform.OpenDesktopPortal(out _) is { } portal)
            {
                // The portal refuses to pass on as writable what the application cannot write itself.
                string? started = await Register(portal, paths, writable: true).ConfigureAwait(true)
                    ?? await Register(portal, paths, writable: false).ConfigureAwait(true);
                key = started is null ? null : Encoding.UTF8.GetBytes(started);
            }
        }
        catch (IOException)
        {
            // The connection to the bus closed.
        }

        try
        {
            done(key);
        }
        catch (Exception e)
        {
            platform.ReportCallbackError(e);
        }
    }

    private static async Task<string?> Register(DesktopPortal portal, string[] paths, bool writable)
    {
        DBusWriter body = portal.Bus.Body();
        var options = body.BeginArray(8);
        Option(body, "writable", writable);
        Option(body, "autostop", true);
        body.EndArray(options);
        if (await portal.CallAsync(BusName, ObjectPath, Interface, "StartTransfer", "a{sv}").ConfigureAwait(true) is not { Signature: "s" } started)
            return null;
        string key = ReadString(started);
        for (int first = 0; first < paths.Length; first += FilesPerCall)
        {
            if (Libc.OpenPaths(paths.AsSpan(first, Math.Min(FilesPerCall, paths.Length - first))) is not { } descriptors ||
                await AddFiles(portal, key, descriptors).ConfigureAwait(true) is not { Type: DBusMessageType.MethodReturn })
            {
                if (portal.IsOpen)
                {
                    portal.Bus.Body().String(key);
                    portal.Bus.Call(BusName, ObjectPath, Interface, "StopTransfer", "s", null);
                }

                return null;
            }
        }

        return key;
    }

    private static Task<DBusMessage?> AddFiles(DesktopPortal portal, string key, int[] descriptors)
    {
        DBusWriter body = portal.Bus.Body();
        body.String(key);
        var handles = body.BeginArray(4);
        for (int i = 0; i < descriptors.Length; i++)
            body.UInt32((uint)i); // The index of the descriptor in the message.
        body.EndArray(handles);
        body.EndArray(body.BeginArray(8));
        return portal.CallAsync(BusName, ObjectPath, Interface, "AddFiles", "saha{sv}", descriptors);
    }

    private static void Option(DBusWriter body, string name, bool value)
    {
        body.BeginStruct();
        body.String(name);
        body.Variant("b");
        body.Boolean(value);
    }

    private static string ReadString(DBusMessage message)
    {
        DBusReader reader = message.Reader();
        return reader.String();
    }

    /// <summary>The files of a key another application gave, by paths this one can open; null when the portal gives none.</summary>
    public static async Task<StorageItem[]?> RetrieveAsync(LinuxPlatform platform, byte[] data, CancellationToken cancellationToken)
    {
        string key = Encoding.UTF8.GetString(data).TrimEnd('\0', '\r', '\n');
        if (key.Length == 0 || platform.OpenDesktopPortal(out _) is not { } portal)
            return null;
        try
        {
            DBusWriter body = portal.Bus.Body();
            body.String(key);
            body.EndArray(body.BeginArray(8));
            DBusMessage? reply = await portal.CallAsync(BusName, ObjectPath, Interface, "RetrieveFiles", "sa{sv}")
                .WaitAsync(TimeSpan.FromMilliseconds(RetrieveTimeout), cancellationToken).ConfigureAwait(true);
            return reply is { Signature: "as" } ? ReadFiles(reply) : null;
        }
        catch (Exception e) when (e is IOException or TimeoutException)
        {
            return null;
        }
    }

    private static StorageItem[]? ReadFiles(DBusMessage message)
    {
        DBusReader reader = message.Reader();
        var files = new List<StorageItem>();
        int end = reader.BeginArray(4);
        while (reader.Position < end)
        {
            if (reader.String() is { Length: > 0 } path)
                files.Add(StorageItem.FromPath(path));
        }

        return files.Count == 0 ? null : [.. files];
    }
}
