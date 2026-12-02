using System.Buffers.Binary;
using Fuju.Imaging;

namespace Fuju.Tests.Fakes;

/// <summary>
/// A decoder of a made-up format, so that loading, caching and the image node can be tested without a real codec:
/// <c>"FAKE"</c>, width and height (16 bits each, little-endian), frame count, then per frame a duration in
/// milliseconds (16 bits) and an RGBA colour. Every frame is that colour, straight alpha, at whatever size is decoded.
/// It counts its calls and can be made to wait or fail.
/// </summary>
internal sealed class FakeImageDecoder : IImageDecoder
{
    private int _infoCalls;
    private int _decodeCalls;

    /// <summary>Header reads so far.</summary>
    public int InfoCalls => Volatile.Read(ref _infoCalls);

    /// <summary>Decodes so far.</summary>
    public int DecodeCalls => Volatile.Read(ref _decodeCalls);

    /// <summary>The sizes asked for, in order.</summary>
    public List<PixelSize> Requests { get; } = [];

    /// <summary>When set, decodes wait for it (and give up when their token is cancelled).</summary>
    public ManualResetEventSlim? Gate { get; set; }

    /// <summary>Signalled when a decode starts waiting at the gate.</summary>
    public SemaphoreSlim Waiting { get; } = new(0);

    /// <summary>How many decodes saw their token cancelled.</summary>
    public int Cancelled;

    /// <summary>Pumps <paramref name="ui"/> (so async header reads can start <see cref="Decode"/>) until a decode reaches the gate.</summary>
    public void WaitUntilWaiting(Harness ui, int timeoutSeconds = 10)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (!Waiting.Wait(0))
        {
            ui.Pump();
            if (Waiting.Wait(10))
                return;
            if (DateTime.UtcNow >= deadline)
                throw new TimeoutException("The gated decode did not start.");
        }
    }

    public static byte[] Encode(int width, int height, Color color) => Encode(width, height, (0, color));

    public static byte[] Encode(int width, int height, params (int Duration, Color Color)[] frames)
    {
        var data = new byte[9 + frames.Length * 6];
        "FAKE"u8.CopyTo(data);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(6), (ushort)height);
        data[8] = (byte)frames.Length;
        for (int i = 0; i < frames.Length; i++)
        {
            int at = 9 + i * 6;
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at), (ushort)frames[i].Duration);
            Color c = frames[i].Color;
            data[at + 2] = (byte)MathF.Round(c.R * 255);
            data[at + 3] = (byte)MathF.Round(c.G * 255);
            data[at + 4] = (byte)MathF.Round(c.B * 255);
            data[at + 5] = (byte)MathF.Round(c.A * 255);
        }

        return data;
    }

    public ImageInfo ReadInfo(ReadOnlySpan<byte> data)
    {
        Interlocked.Increment(ref _infoCalls);
        (int w, int h, int n) = Header(data);
        return new ImageInfo(w, h, n > 1);
    }

    public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _decodeCalls);
        lock (Requests)
            Requests.Add(desiredSize);
        (int w, int h, int n) = Header(data);
        if (Gate is { } gate)
        {
            Waiting.Release();
            try
            {
                gate.Wait(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref Cancelled);
                throw;
            }
        }

        PixelSize size = ImagePixels.CoverSize(new PixelSize(w, h), desiredSize);
        var frames = new ImageFrame[n];
        for (int i = 0; i < n; i++)
        {
            int at = 9 + i * 6;
            var pixels = new byte[size.Width * size.Height * 4];
            for (int p = 0; p < pixels.Length; p += 4)
                data.Slice(at + 2, 4).CopyTo(pixels.AsSpan(p));
            ImagePixels.Premultiply(pixels);
            frames[i] = new ImageFrame(pixels, n > 1 ? ImagePixels.FrameDuration(BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(at))) : 0);
        }

        return new DecodedImage(size.Width, size.Height, w, h, frames, n > 1 ? 0 : 1);
    }

    private static (int W, int H, int N) Header(ReadOnlySpan<byte> data)
    {
        if (data.Length < 9 || !data.StartsWith("FAKE"u8))
            throw new ImageDecodeException("Not a fake image.");
        int w = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4));
        int h = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(6));
        int n = data[8];
        if (w == 0 || h == 0 || n == 0 || data.Length < 9 + n * 6)
            throw new ImageDecodeException("A damaged fake image.");
        return (w, h, n);
    }
}
