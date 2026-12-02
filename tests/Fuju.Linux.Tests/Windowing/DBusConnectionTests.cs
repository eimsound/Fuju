using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>The D-Bus client on a private dbus-daemon: sending what the socket cannot take at once.</summary>
[TestClass]
public sealed class DBusConnectionTests
{
    [TestMethod]
    public void ALargeMessageIsSentWithoutWaitingAndArrivesWhole()
    {
        using PrivateBus bus = new();
        using DBusConnection sender = DBusConnection.Open(bus.Address, out string? error) ?? throw new InvalidOperationException(error);
        using DBusConnection receiver = DBusConnection.Open(bus.Address, out error) ?? throw new InvalidOperationException(error);
        DBusMessage? received = null;
        receiver.MethodCallHandler = call => received = call;

        byte[] data = new byte[16 * 1024 * 1024];
        for (int i = 0; i < data.Length; i++)
            data[i] = (byte)(i * 31);
        DBusWriter body = sender.Body();
        var array = body.BeginArray(1);
        body.Raw(data);
        body.EndArray(array);
        long start = Environment.TickCount64;
        sender.Call(receiver.UniqueName, "/", "org.example.Large", "Take", "ay", null);
        Assert.IsLessThan(1000L, Environment.TickCount64 - start, "the call did not wait for the bus to read it");
        Assert.IsTrue(sender.HasPendingOutput, "more than the socket takes at once is kept");

        DBusConnection[] both = [sender, receiver];
        PumpUntil(both, () => received is not null, 20000);
        Assert.IsNotNull(received, "the message arrived");
        Assert.IsFalse(sender.HasPendingOutput);
        DBusReader reader = received.Reader();
        int end = reader.BeginArray(1);
        Assert.AreEqual(data.Length, end - reader.Position);
        CollectionAssert.AreEqual(data, received.Body.AsSpan(reader.Position, data.Length).ToArray());

        // What follows it keeps its order.
        sender.Body().String("after");
        sender.Call(receiver.UniqueName, "/", "org.example.Large", "Next", "s", null);
        received = null;
        PumpUntil(both, () => received is not null, 5000);
        Assert.AreEqual("Next", received?.Member);
    }

    /// <summary>Lets each connection write and read what it can until <paramref name="condition"/> holds or the time is up.</summary>
    private static unsafe void PumpUntil(DBusConnection[] connections, Func<bool> condition, int milliseconds)
    {
        long deadline = Environment.TickCount64 + milliseconds;
        while (!condition() && Environment.TickCount64 < deadline)
        {
            foreach (DBusConnection connection in connections)
            {
                PollFd poll = new() { Fd = connection.Fd, Events = connection.Events };
                if (Libc.poll(&poll, 1, 5) > 0)
                    connection.OnReady(poll.Revents);
            }
        }
    }
}
