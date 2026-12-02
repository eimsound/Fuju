using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Fuju.Web.Tests.Support;

/// <summary>
/// Serves a published application's <c>wwwroot</c> over plain HTTP, as any static host would: the SDK's
/// precompressed <c>.br</c> and <c>.gz</c> files when the browser accepts them, <c>Cache-Control: no-store</c> so
/// that every load is a cold one, and a log of what was sent.
/// </summary>
internal sealed class StaticServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly string _root;
    private readonly Task _loop;

    public StaticServer(string root, string host)
    {
        _root = Path.GetFullPath(root);
        Port = FreePort(host);
        Host = host;
        _listener.Prefixes.Add("http://" + host + ":" + Port.ToString() + "/");
        _listener.Start();
        _loop = Task.Run(Loop);
    }

    public string Host { get; }

    public int Port { get; }

    /// <summary>The URL of a path, for example <c>index.html?app=counter</c>.</summary>
    public string Url(string path) => "http://" + Host + ":" + Port.ToString() + "/" + path;

    /// <summary>Requests served: path, encoding, bytes sent.</summary>
    public ConcurrentQueue<(string Path, string Encoding, long Bytes)> Log { get; } = new();

    /// <summary>The machine's first IPv4 address on a local network (not loopback), or null.</summary>
    public static string? LanAddress()
    {
        foreach (System.Net.NetworkInformation.NetworkInterface network in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up ||
                network.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                continue;
            foreach (System.Net.NetworkInformation.UnicastIPAddressInformation address in network.GetIPProperties().UnicastAddresses)
            {
                byte[] bytes = address.Address.GetAddressBytes();
                if (address.Address.AddressFamily == AddressFamily.InterNetwork &&
                    (bytes[0] == 192 && bytes[1] == 168 || bytes[0] == 10 || bytes[0] == 172 && bytes[1] >= 16 && bytes[1] < 32))
                    return address.Address.ToString();
            }
        }
        return null;
    }

    private static int FreePort(string host)
    {
        var probe = new TcpListener(IPAddress.Parse(host), 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private async Task Loop()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception) when (!_listener.IsListening)
            {
                return;
            }
            catch (HttpListenerException)
            {
                return;
            }
            _ = Task.Run(() => Serve(context));
        }
    }

    private void Serve(HttpListenerContext context)
    {
        HttpListenerResponse response = context.Response;
        try
        {
            string path = Uri.UnescapeDataString(context.Request.Url!.AbsolutePath.TrimStart('/'));
            if (path.Length == 0)
                path = "index.html";
            string file = Path.GetFullPath(Path.Combine(_root, path));
            if (!file.StartsWith(_root, StringComparison.Ordinal) || !File.Exists(file))
            {
                response.StatusCode = 404;
                Log.Enqueue((path, "", 0));
                return;
            }

            string accept = context.Request.Headers["Accept-Encoding"] ?? "";
            string encoding = "";
            string served = file;
            if (accept.Contains("br", StringComparison.Ordinal) && File.Exists(file + ".br"))
            {
                encoding = "br";
                served = file + ".br";
            }
            else if (accept.Contains("gzip", StringComparison.Ordinal) && File.Exists(file + ".gz"))
            {
                encoding = "gzip";
                served = file + ".gz";
            }

            byte[] bytes = File.ReadAllBytes(served);
            response.ContentType = ContentType(file);
            response.Headers["Cache-Control"] = "no-store";
            if (encoding.Length > 0)
                response.Headers["Content-Encoding"] = encoding;
            response.ContentLength64 = bytes.Length;
            response.OutputStream.Write(bytes);
            Log.Enqueue((path, encoding, bytes.Length));
        }
        catch (Exception)
        {
            response.StatusCode = 500;
        }
        finally
        {
            try
            {
                response.Close();
            }
            catch (Exception)
            {
                // The browser went away.
            }
        }
    }

    private static string ContentType(string file) => Path.GetExtension(file) switch
    {
        ".html" => "text/html; charset=utf-8",
        ".js" => "text/javascript",
        ".wasm" => "application/wasm",
        ".json" => "application/json",
        ".css" => "text/css",
        ".dat" => "application/octet-stream",
        _ => "application/octet-stream",
    };

    public void Dispose()
    {
        _listener.Stop();
        _listener.Close();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // Stopping the listener ends the loop with an exception.
        }
    }
}
