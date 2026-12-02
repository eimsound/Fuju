using System.Text;
using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.Portal;

/// <summary>
/// One file dialog through the portal's FileChooser (<c>OpenFile</c> or <c>SaveFile</c>), from the request to its
/// <c>Response</c>: the options copied when it was asked for, the parent window's identifier, the request object, and
/// the task.
/// </summary>
/// <remarks>
/// <para>
/// <b>Steps.</b> The window first finds its identifier for <c>parent_window</c> (<see cref="OnParentKnown"/>: at once
/// on X11, after the compositor's answer on Wayland). Then the request is subscribed to and the call sent; the
/// call's reply names the request object, which is followed instead if it is not the predicted one; its
/// <c>Response</c> ends the dialog.
/// </para>
/// <para>
/// <b>Results.</b> Response 0 gives <c>uris</c>, which become paths (<see cref="PathOfUri"/>); URIs that are not
/// local <c>file://</c> ones are left out, and when none is left the result is null, as when the user cancels.
/// Response 1 (the user cancelled) and 2 (the interaction ended some other way: the GTK back end reports closing the
/// dialog's window, or Escape, so) are both null. An error answer to the call fails the task with an
/// <see cref="IOException"/>.
/// </para>
/// <para>
/// <b>Cancellation.</b> The token, which may be cancelled on any thread, posts <see cref="Cancel"/> to the UI thread:
/// it sends <c>Request.Close</c>, after which the portal sends no <c>Response</c>, and makes the task cancelled.
/// </para>
/// </remarks>
internal sealed class PortalFileDialog
{
    private readonly DesktopPortal _portal;
    private readonly LinuxPlatform _platform;
    private readonly FileDialogKind _kind;
    private readonly bool _multiple;
    private readonly string _title;
    private readonly FileFilter[] _filters;
    private readonly string? _folder;
    private readonly string? _name;
    private readonly CancellationToken _token;
    private readonly TaskCompletionSource<FileItem[]?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenRegistration _registration;
    private IDisposable? _parentExport;
    private string? _path;
    private bool _called;
    private bool _done;

    public PortalFileDialog(DesktopPortal portal, LinuxPlatform platform, FileDialogKind kind, bool multiple, FileDialogOptions options, CancellationToken token)
    {
        _portal = portal;
        _platform = platform;
        _kind = kind;
        _multiple = multiple && kind != FileDialogKind.Save;
        _title = options.Title ?? "";
        _filters = kind == FileDialogKind.Folder ? [] : (FileFilter[])options.Filters.Clone();
        _folder = options.Folder;
        _name = kind == FileDialogKind.Save ? options.DefaultName : null;
        _token = token;
    }

    public Task<FileItem[]?> Task => _result.Task;

    /// <summary>
    /// Starts the dialog for <paramref name="window"/> (a window, not a popup): asks for its identifier, which may call
    /// <see cref="OnParentKnown"/> before this returns.
    /// </summary>
    public void Start(Platform.LinuxWindow window)
    {
        _registration = _token.Register(static state =>
        {
            var self = (PortalFileDialog)state!;
            self._platform.Post(self.Cancel);
        }, this);
        IDisposable? export = window.ExportForPortal(this);
        if (_done)
            export?.Dispose();
        else
            _parentExport = export;
    }

    /// <summary>The window's identifier for <c>parent_window</c> (empty when it has none); sends the call. Once only.</summary>
    internal void OnParentKnown(string parentWindow)
    {
        if (_done || _called)
            return;
        _called = true;
        (string token, string path) = _portal.NextRequest();
        _path = path;
        _portal.Subscribe(path, this);
        try
        {
            WriteCall(_portal.Bus.Body(), parentWindow, token);
            _portal.Bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, DesktopPortal.FileChooserInterface,
                _kind == FileDialogKind.Save ? "SaveFile" : "OpenFile", "ssa{sv}", OnReply);
        }
        catch (IOException e)
        {
            Fail(e);
        }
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

    private void OnReply(DBusMessage reply)
    {
        if (_done)
        {
            // Cancelled before the reply: close the request it names, if that is not the one already closed.
            if (reply.Type == DBusMessageType.MethodReturn && reply.Signature == "o" && Handle(reply) is { } late && late != _path)
                _portal.Close(late);
            return;
        }
        if (reply.Type == DBusMessageType.Error)
        {
            Fail(new IOException("The XDG desktop portal refused the file dialog: " + reply.ErrorText()));
            return;
        }
        if (reply.Signature != "o" || Handle(reply) is not { } handle)
        {
            Fail(new IOException("The XDG desktop portal answered the file dialog with '" + reply.Signature + "'."));
            return;
        }
        if (handle != _path)
        {
            // A portal older than 0.9 chose its own path: follow that one.
            _portal.Unsubscribe(_path!);
            _path = handle;
            _portal.Subscribe(handle, this);
        }
    }

    private static string? Handle(DBusMessage reply)
    {
        DBusReader reader = reply.Reader();
        return reader.String();
    }

    /// <summary>The request's <c>Response</c>: <c>u</c> response, <c>a{sv}</c> results.</summary>
    internal void OnResponse(DBusMessage signal)
    {
        if (_done)
            return;
        DBusReader reader = signal.Reader();
        uint response = reader.UInt32();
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
        Finish();
        _result.TrySetResult(response == 0 && items is { Count: > 0 } ? [.. items] : null);
    }

    /// <summary>Closes the dialog and cancels the task; on the UI thread.</summary>
    internal void Cancel()
    {
        if (_done)
            return;
        string? path = _path;
        Finish();
        if (path is not null)
            _portal.Close(path);
        _result.TrySetCanceled(_token);
    }

    /// <summary>Ends the dialog with an error.</summary>
    internal void Fail(Exception error)
    {
        if (_done)
            return;
        Finish();
        _result.TrySetException(error);
    }

    private void Finish()
    {
        _done = true;
        if (_path is not null)
            _portal.Unsubscribe(_path);
        _registration.Dispose();
        _parentExport?.Dispose();
        _parentExport = null;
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
