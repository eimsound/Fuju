using System.Text;
using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.Portal;

/// <summary>
/// One file dialog through the portal's FileChooser (<c>OpenFile</c> or <c>SaveFile</c>): the options copied when it
/// was asked for, and the task. The request itself is a <see cref="PortalRequest"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Results.</b> Response 0 gives <c>uris</c>, which become paths (<see cref="PathOfUri"/>); URIs that are not
/// local <c>file://</c> ones are left out, and when none is left the result is null, as when the user cancels.
/// Response 1 (the user cancelled) and 2 (the interaction ended some other way: the GTK back end reports closing the
/// dialog's window, or Escape, so) are both null. An error answer to the call fails the task with an
/// <see cref="IOException"/>, as does a bus that goes away while the dialog is up.
/// </para>
/// <para>
/// <b>Cancellation.</b> The token, which may be cancelled on any thread, posts <see cref="Cancel"/> to the UI thread:
/// it sends <c>Request.Close</c>, after which the portal sends no <c>Response</c>, and makes the task cancelled.
/// </para>
/// </remarks>
internal sealed class PortalFileDialog : PortalRequest
{
    private readonly LinuxPlatform _platform;
    private readonly FileDialogKind _kind;
    private readonly bool _multiple;
    private readonly string _title;
    private readonly FileFilter[] _filters;
    private readonly string? _folder;
    private readonly string? _name;
    private readonly CancellationToken _token;
    private readonly TaskCompletionSource<FileItem[]?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenRegistration _registration;

    public PortalFileDialog(DesktopPortal portal, LinuxPlatform platform, FileDialogKind kind, bool multiple, FileDialogOptions options, CancellationToken token)
        : base(portal)
    {
        _platform = platform;
        _kind = kind;
        _multiple = multiple && kind != FileDialogKind.Save;
        _title = options.Title ?? "";
        _filters = kind == FileDialogKind.Folder ? [] : (FileFilter[])options.Filters.Clone();
        _folder = options.Folder;
        _name = kind == FileDialogKind.Save ? options.DefaultName : null;
        _token = token;
        _registration = token.Register(static state =>
        {
            var self = (PortalFileDialog)state!;
            self._platform.Post(self.Cancel);
        }, this);
    }

    public Task<FileItem[]?> Task => _result.Task;

    protected override void Call(DBusConnection bus, string parentWindow, string token, Action<DBusMessage> reply)
    {
        WriteCall(bus.Body(), parentWindow, token);
        bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, DesktopPortal.FileChooserInterface,
            _kind == FileDialogKind.Save ? "SaveFile" : "OpenFile", "ssa{sv}", reply);
    }

    /// <summary>The body of <c>OpenFile</c> or <c>SaveFile</c>: <c>parent_window</c>, <c>title</c> and the options.</summary>
    internal void WriteCall(DBusWriter body, string parentWindow, string token)
    {
        body.String(parentWindow);
        body.String(_title);
        var options = body.BeginArray(8);
        Entry(body, "handle_token", "s");
        body.String(token);
        Entry(body, "modal", "b");
        body.Boolean(true);
        if (_kind != FileDialogKind.Save)
        {
            Entry(body, "multiple", "b");
            body.Boolean(_multiple);
        }
        if (_kind == FileDialogKind.Folder)
        {
            Entry(body, "directory", "b");
            body.Boolean(true);
        }
        if (_filters.Length > 0)
        {
            Entry(body, "filters", "a(sa(us))");
            var filters = body.BeginArray(8);
            foreach (FileFilter filter in _filters)
                Filter(body, filter);
            body.EndArray(filters);
            Entry(body, "current_filter", "(sa(us))");
            Filter(body, _filters[0]);
        }
        if (_name is { Length: > 0 } name)
        {
            Entry(body, "current_name", "s");
            body.String(name);
        }
        if (_folder is { Length: > 0 } folder)
        {
            Entry(body, "current_folder", "ay");
            body.NulTerminatedBytes(folder);
        }
        body.EndArray(options);
    }

    private static void Entry(DBusWriter body, string key, string signature)
    {
        body.BeginStruct();
        body.String(key);
        body.Variant(signature);
    }

    /// <summary>A filter, <c>(sa(us))</c>: its name and a glob pattern (kind 0) per extension.</summary>
    private static void Filter(DBusWriter body, FileFilter filter)
    {
        string[] extensions = filter.Extensions ?? [];
        body.BeginStruct();
        body.String(filter.Name is { Length: > 0 } name ? name : Patterns(extensions));
        var patterns = body.BeginArray(8);
        if (extensions.Length == 0)
        {
            body.BeginStruct();
            body.UInt32(0);
            body.String("*");
        }
        foreach (string extension in extensions)
        {
            body.BeginStruct();
            body.UInt32(0);
            body.String(Pattern(extension));
        }
        body.EndArray(patterns);
    }

    private static string Patterns(string[] extensions)
    {
        if (extensions.Length == 0)
            return "*";
        StringBuilder text = new();
        foreach (string extension in extensions)
        {
            if (text.Length > 0)
                text.Append(", ");
            text.Append(extension.TrimStart('.') is { Length: > 0 } e && e != "*" ? "*." + e : "*");
        }
        return text.ToString();
    }

    /// <summary>
    /// The glob for an extension: <c>*</c> for every file, else <c>*.</c> and the extension with each letter matching
    /// either case (<c>png</c> gives <c>*.[pP][nN][gG]</c>), as the portal's patterns are case-sensitive and the other
    /// systems match extensions in either case. Glob characters in the extension are escaped.
    /// </summary>
    internal static string Pattern(string extension)
    {
        string trimmed = extension.TrimStart('.');
        if (trimmed.Length == 0 || trimmed == "*")
            return "*";
        StringBuilder glob = new("*.", 2 + trimmed.Length * 4);
        foreach (char c in trimmed)
        {
            char lower = char.ToLowerInvariant(c), upper = char.ToUpperInvariant(c);
            if (lower != upper)
                glob.Append('[').Append(lower).Append(upper).Append(']');
            else if (c is '*' or '?' or '[' or ']' or '\\')
                glob.Append('[').Append(c).Append(']');
            else
                glob.Append(c);
        }
        return glob.ToString();
    }

    /// <summary>The <c>Response</c>: the <c>uris</c> of response 0 as paths.</summary>
    protected override void Answered(uint response, ref DBusReader reader)
    {
        List<FileItem>? items = null;
        int end = reader.BeginArray(8);
        while (reader.Position < end)
        {
            reader.BeginStruct();
            string key = reader.String();
            string type = reader.Signature();
            if (key != "uris" || type != "as")
            {
                reader.Skip(type);
                continue;
            }
            int uris = reader.BeginArray(4);
            while (reader.Position < uris)
            {
                if (PathOfUri(reader.String()) is { } path)
                    (items ??= []).Add(new FileItem(path));
            }
        }
        _result.TrySetResult(response == 0 && items is { Count: > 0 } ? [.. items] : null);
    }

    protected override void Refused(DBusMessage error) =>
        _result.TrySetException(new IOException("The XDG desktop portal refused the file dialog: " + error.ErrorText()));

    protected override void Failed(Exception error) => _result.TrySetException(error);

    protected override void OnFinished() => _registration.Dispose();

    /// <summary>Closes the dialog and cancels the task; on the UI thread.</summary>
    internal void Cancel()
    {
        if (IsDone)
            return;
        string? path = RequestPath;
        Finish();
        if (path is not null)
            Portal.Close(path);
        _result.TrySetCanceled(_token);
    }

    /// <summary>
    /// The local path of a <c>file://</c> URI (<c>file:///p</c> or <c>file://localhost/p</c>), percent-decoded as UTF-8
    /// bytes; null for any other URI, a remote host, or a path with a NUL.
    /// </summary>
    internal static string? PathOfUri(string uri)
    {
        const string scheme = "file://";
        if (!uri.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            return null;
        ReadOnlySpan<char> rest = uri.AsSpan(scheme.Length);
        int slash = rest.IndexOf('/');
        if (slash < 0)
            return null;
        ReadOnlySpan<char> host = rest[..slash];
        if (host.Length > 0 && !host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return null;
        rest = rest[slash..];
        int end = rest.IndexOfAny('?', '#');
        if (end >= 0)
            rest = rest[..end];
        if (rest.IndexOf('%') < 0)
            return rest.ToString();

        byte[] bytes = new byte[Encoding.UTF8.GetMaxByteCount(rest.Length)];
        int count = 0;
        for (int i = 0; i < rest.Length; i++)
        {
            char c = rest[i];
            if (c == '%' && i + 2 < rest.Length && IsHex(rest[i + 1]) && IsHex(rest[i + 2]))
            {
                byte b = (byte)(HexValue(rest[i + 1]) << 4 | HexValue(rest[i + 2]));
                if (b == 0)
                    return null;
                bytes[count++] = b;
                i += 2;
            }
            else
            {
                count += Encoding.UTF8.GetBytes(rest.Slice(i, char.IsHighSurrogate(c) && i + 1 < rest.Length ? 2 : 1), bytes.AsSpan(count));
                if (char.IsHighSurrogate(c) && i + 1 < rest.Length)
                    i++;
            }
        }
        return Encoding.UTF8.GetString(bytes, 0, count);
    }

    private static bool IsHex(char c) => c is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F');

    private static int HexValue(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;
}
