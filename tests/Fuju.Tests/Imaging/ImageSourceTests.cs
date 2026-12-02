using System.Net;
using System.Net.Sockets;
using System.Text;
using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>Embedded resources with high-DPI variants, and addresses served by a loopback HTTP server.</summary>
[TestClass]
public sealed class ImageSourceTests
{
    [TestMethod]
    public void AnEmbeddedResourceLoadsWithItsHighDpiVariant()
    {
        ImageSource source = ImageSource.FromResource(typeof(ImageSourceTests).Assembly, "Fuju.Tests.Images.logo.png");
        ImageNode? node = null;
        using (var ui = Harness.Open(() => Column(node = Image(source)), scale: 1))
        {
            ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
            Assert.AreEqual(new Size(10, 10), node!.NaturalSize);
            Assert.AreEqual(10, node.ShownRendition!.Width);
        }

        using (var ui = Harness.Open(() => Column(node = Image(source)), scale: 2))
        {
            ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
            Assert.AreEqual(new Size(10, 10), node!.NaturalSize, "the @2x variant: 20 pixels at scale 2");
            Assert.AreEqual(20, node.ShownRendition!.Width);
        }
    }

    [TestMethod]
    public void AnAddressIsDownloadedAndAFailureOrACancellationShowsAsSuch()
    {
        byte[] image = FakeImageDecoder.Encode(12, 6, new Color(0, 1, 0, 1));
        using var server = new LoopbackServer(image);
        var shown = new Signal<bool>(true);
        ImageNode? good = null, missing = null, slow = null;
        using var ui = Harness.Open(() => Column(
            good = Image(ImageSource.FromUri(new Uri(server.Address + "image"))),
            missing = Image(ImageSource.FromUri(new Uri(server.Address + "missing"))),
            Show(() => shown.Value, () => slow = Image(ImageSource.FromUri(new Uri(server.Address + "slow"))))));

        ui.PumpUntil(() => good!.LoadState == ImageLoadState.Loaded && missing!.LoadState == ImageLoadState.Failed);
        Assert.AreEqual(new Size(12, 6), good!.NaturalSize);
        Assert.IsInstanceOfType<HttpRequestException>(missing!.LoadError);
        Assert.AreEqual(12 * 6 * 4 + image.Length, ImageCache.Size, "the downloaded bytes are kept within the capacity");

        // The slow request is cancelled with its node: the server sees the connection closed.
        Assert.IsTrue(server.SlowRequestArrived.Wait(TimeSpan.FromSeconds(10)), "the slow request reached the server");
        Assert.AreEqual(ImageLoadState.Loading, slow!.LoadState);
        shown.Value = false;
        ui.Pump();
        Assert.IsTrue(server.SlowRequestAborted.Wait(TimeSpan.FromSeconds(10)), "the download was cancelled");
    }

    /// <summary>
    /// A minimal HTTP/1.1 server on the loopback interface: <c>/image</c> answers with the image, <c>/slow</c> never
    /// answers (and notices when the client gives up), anything else is 404.
    /// </summary>
    private sealed class LoopbackServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly byte[] _image;
        private readonly CancellationTokenSource _stop = new();

        public LoopbackServer(byte[] image)
        {
            _image = image;
            _listener.Start();
            Address = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
            _ = Task.Run(AcceptAsync);
        }

        public string Address { get; }

        public ManualResetEventSlim SlowRequestArrived { get; } = new();

        public ManualResetEventSlim SlowRequestAborted { get; } = new();

        private async Task AcceptAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_stop.Token);
                }
                catch (Exception)
                {
                    return;
                }

                _ = Task.Run(() => ServeAsync(client));
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using (client)
            {
                NetworkStream stream = client.GetStream();
                var buffer = new byte[4096];
                int read = await stream.ReadAsync(buffer);
                string request = Encoding.ASCII.GetString(buffer, 0, read);
                string path = request.Split(' ')[1];
                if (path == "/slow")
                {
                    SlowRequestArrived.Set();
                    try
                    {
                        // The client closes the connection when its request is cancelled.
                        while (await stream.ReadAsync(buffer, _stop.Token) > 0)
                        {
                        }
                    }
                    catch (Exception)
                    {
                    }

                    SlowRequestAborted.Set();
                    return;
                }

                byte[] body = path == "/image" ? _image : "not found"u8.ToArray();
                string status = path == "/image" ? "200 OK" : "404 Not Found";
                byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(head);
                await stream.WriteAsync(body);
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
        }
    }
}
