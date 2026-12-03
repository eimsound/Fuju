using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

[TestClass]
public sealed class AsyncImageDecodingTests
{
    private static readonly Color Red = new(1, 0, 0, 1);
    private static readonly Color Blue = new(0, 0, 1, 1);

    [TestCleanup]
    public void Cleanup() => ImageCache.Clear();

    [TestMethod]
    public void DecodeAsyncCancellationAbortsWhenLastWaiterLeavesButFinishesWhenOneStays()
    {
        var decoder = new AsyncControllerDecoder
        {
            DecodeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        ImageSource source = ImageSource.FromBytes(FakeImageDecoder.Encode(24, 24, Red), "async-shared-decode");
        var showFirst = new Signal<bool>(true);
        var showSecond = new Signal<bool>(true);
        ImageNode? second = null;

        using var ui = Harness.Open(
            () => Column(
                Show(() => showFirst.Value, () => Image(source)),
                Show(() => showSecond.Value, () => second = Image(source))),
            configure: p => p.ImageDecoder = decoder);

        ui.PumpUntil(() => Volatile.Read(ref decoder.DecodeAsyncCalls) == 1);
        ImageEntry entry = ImageCache.Entry(source, 1);
        ui.PumpUntil(() => entry.WaitersForTest == 2);

        showFirst.Value = false;
        ui.Pump();
        Assert.AreEqual(0, Volatile.Read(ref decoder.Cancelled), "one waiter remains so DecodeAsync continues");

        decoder.DecodeGate.TrySetResult();
        ui.PumpUntil(() => second!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(1, Volatile.Read(ref decoder.DecodeAsyncCalls));

        // Now test cancellation when the sole waiter unmounts mid-DecodeAsync.
        var soloSource = ImageSource.FromBytes(FakeImageDecoder.Encode(28, 28, Blue), "async-solo-decode");
        decoder.DecodeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var showSolo = new Signal<bool>(true);
        using var soloUi = Harness.Open(
            () => Column(Show(() => showSolo.Value, () => Image(soloSource))),
            configure: p => p.ImageDecoder = decoder);

        soloUi.PumpUntil(() => Volatile.Read(ref decoder.DecodeAsyncCalls) == 2);
        showSolo.Value = false;
        soloUi.Pump();
        Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref decoder.Cancelled) == 1, TimeSpan.FromSeconds(10)));
        soloUi.Pump();
        Assert.AreEqual(1, ImageCache.Count, "failed/cancelled solo entry is pruned from cache");
    }

    [TestMethod]
    public void FailedDecodeAsyncPrunesPendingWorkSoRetriesSucceed()
    {
        var decoder = new AsyncControllerDecoder { ThrowOnDecode = true };
        ImageSource source = ImageSource.FromBytes(FakeImageDecoder.Encode(20, 20, Red), "async-fail-retry");
        var show = new Signal<bool>(true);
        ImageNode? node = null;

        using var ui = Harness.Open(
            () => Column(Show(() => show.Value, () => node = Image(source))),
            configure: p => p.ImageDecoder = decoder);

        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Failed);
        Assert.IsInstanceOfType<ImageDecodeException>(node!.LoadError);

        decoder.ThrowOnDecode = false;
        show.Value = false;
        ui.Pump();
        show.Value = true;
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(new Size(20, 20), node!.NaturalSize);
        Assert.AreEqual(2, Volatile.Read(ref decoder.DecodeAsyncCalls));
    }

    private sealed class AsyncControllerDecoder : IImageDecoder
    {
        private readonly FakeImageDecoder _inner = new();
        public int ReadInfoAsyncCalls;
        public int DecodeAsyncCalls;
        public int Cancelled;
        public TaskCompletionSource? DecodeGate;
        public bool ThrowOnDecode;

        public bool IsAsynchronous => true;

        public ImageInfo ReadInfo(ReadOnlySpan<byte> data) =>
            throw new InvalidOperationException("Sync ReadInfo must never be called when IsAsynchronous is true.");

        public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Sync Decode must never be called when IsAsynchronous is true.");

        public async ValueTask<ImageInfo> ReadInfoAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref ReadInfoAsyncCalls);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return _inner.ReadInfo(data.Span);
        }

        public async ValueTask<DecodedImage> DecodeAsync(ReadOnlyMemory<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref DecodeAsyncCalls);
            if (DecodeGate is { } gate)
            {
                using CancellationTokenRegistration _ = cancellationToken.Register(() =>
                {
                    Interlocked.Increment(ref Cancelled);
                    gate.TrySetCanceled(cancellationToken);
                });
                await gate.Task.ConfigureAwait(false);
            }
            else
            {
                await Task.Yield();
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (ThrowOnDecode)
                throw new ImageDecodeException("Simulated async decode failure.");
            return _inner.Decode(data.Span, desiredSize, cancellationToken);
        }
    }
}
