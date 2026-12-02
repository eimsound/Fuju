using Fuju.Linux.DBus;

namespace Fuju.Linux.Portal;

/// <summary>
/// One call to the desktop portal that is answered through an <c>org.freedesktop.portal.Request</c> object, from the
/// parent window's identifier to the request's end: a file dialog (<see cref="PortalFileDialog"/>) or opening a URI
/// (<see cref="PortalUriRequest"/>). The kind writes the call and takes the answer.
/// </summary>
/// <remarks>
/// <para>
/// <b>Steps.</b> The window first finds its identifier for <c>parent_window</c> (<see cref="OnParentKnown"/>: at once
/// on X11 and without a window, after the compositor's answer on Wayland). Then the request is subscribed to and the
/// call sent; the call's reply names the request object, which is followed instead if it is not the predicted one;
/// its <c>Response</c> ends the request.
/// </para>
/// <para>
/// <b>Ends.</b> Exactly one of <see cref="Answered"/> (the <c>Response</c>), <see cref="Refused"/> (an error answer to
/// the call) and <see cref="Failed"/> (the call could not be sent, an unexpected reply, or the bus went away) is called,
/// once, after the request has been unsubscribed; or none, when the kind ends it itself with <see cref="Finish"/>.
/// </para>
/// </remarks>
internal abstract class PortalRequest(DesktopPortal portal)
{
    private IDisposable? _parentExport;
    private string? _path;
    private bool _called;

    /// <summary>The portal connection the request is made on.</summary>
    protected DesktopPortal Portal => portal;

    /// <summary>Whether the request has ended.</summary>
    protected bool IsDone { get; private set; }

    /// <summary>The path of the request object, once the call is sent.</summary>
    protected string? RequestPath => _path;

    /// <summary>
    /// Starts the request for <paramref name="window"/> (a window, not a popup), or for no window with an empty
    /// <c>parent_window</c>: asks for the window's identifier, which may call <see cref="OnParentKnown"/> before this
    /// returns.
    /// </summary>
    public void Start(Platform.LinuxWindow? window)
    {
        if (window is null || window.IsClosed)
        {
            OnParentKnown("");
            return;
        }
        IDisposable? export = window.ExportForPortal(this);
        if (IsDone)
            export?.Dispose();
        else
            _parentExport = export;
    }

    /// <summary>The window's identifier for <c>parent_window</c> (empty when it has none); sends the call. Once only.</summary>
    internal void OnParentKnown(string parentWindow)
    {
        if (IsDone || _called)
            return;
        _called = true;
        (string token, string path) = portal.NextRequest();
        _path = path;
        portal.Subscribe(path, this);
        try
        {
            Call(portal.Bus, parentWindow, token, OnReply);
        }
        catch (IOException e)
        {
            Fail(e);
        }
    }

    /// <summary>
    /// Writes and sends the call with <paramref name="parentWindow"/> and the <c>handle_token</c> option
    /// <paramref name="token"/>, with <paramref name="reply"/> as its reply handler.
    /// </summary>
    protected abstract void Call(DBusConnection bus, string parentWindow, string token, Action<DBusMessage> reply);

    /// <summary>The request's <c>Response</c>: its code (0 success, 1 cancelled by the user, 2 ended otherwise) and its results, <c>a{sv}</c>.</summary>
    protected abstract void Answered(uint response, ref DBusReader results);

    /// <summary>The portal answered the call with an error.</summary>
    protected abstract void Refused(DBusMessage error);

    /// <summary>The call could not be sent or was answered with something other than a request object, or the bus went away.</summary>
    protected abstract void Failed(Exception error);

    /// <summary>Called by <see cref="Finish"/>, for what the kind releases when the request ends.</summary>
    protected virtual void OnFinished()
    {
    }

    private void OnReply(DBusMessage reply)
    {
        if (IsDone)
        {
            // Ended before the reply: close the request it names, if that is not the one already ended.
            if (reply.Type == DBusMessageType.MethodReturn && reply.Signature == "o" && Handle(reply) is { } late && late != _path)
                portal.Close(late);
            return;
        }
        if (reply.Type == DBusMessageType.Error)
        {
            Finish();
            Refused(reply);
            return;
        }
        if (reply.Signature != "o" || Handle(reply) is not { } handle)
        {
            Fail(new IOException("The XDG desktop portal answered with '" + reply.Signature + "' instead of a request."));
            return;
        }
        if (handle != _path)
        {
            // A portal older than 0.9 chose its own path: follow that one.
            portal.Unsubscribe(_path!);
            _path = handle;
            portal.Subscribe(handle, this);
        }
    }

    private static string? Handle(DBusMessage reply)
    {
        DBusReader reader = reply.Reader();
        return reader.String();
    }

    /// <summary>The request's <c>Response</c> signal (<c>ua{sv}</c>).</summary>
    internal void OnResponse(DBusMessage signal)
    {
        if (IsDone)
            return;
        Finish();
        DBusReader reader = signal.Reader();
        uint response = reader.UInt32();
        Answered(response, ref reader);
    }

    /// <summary>Ends the request with an error.</summary>
    internal void Fail(Exception error)
    {
        if (IsDone)
            return;
        Finish();
        Failed(error);
    }

    /// <summary>Ends the request: stops following its object and releases the parent window's export.</summary>
    protected void Finish()
    {
        IsDone = true;
        if (_path is not null)
            portal.Unsubscribe(_path);
        _parentExport?.Dispose();
        _parentExport = null;
        OnFinished();
    }
}
