using Fuju;
using static Fuju.UI;

namespace Async;

// A source of data that calls back on a thread of its own.
public interface IThermometer
{
    void Subscribe(Func<double, bool> onReading);
}

// snippet: inbox
public sealed partial class TemperatureView(IThermometer thermometer) : Component
{
    [State] public partial double Celsius { get; set; }

    protected override Node Build()
    {
        // Send may be called on any thread; the handler runs on the UI thread, in this component.
        var readings = new Inbox<double>(value => Celsius = value);
        thermometer.Subscribe(readings.Send);

        return Text(() => $"{Celsius:0.0} degrees").TestId("temperature");
    }
}
// endsnippet: inbox

// snippet: consume
public sealed class ChatView(IAsyncEnumerable<string> messages) : Component
{
    public StateList<string> Messages { get; } = new();

    protected override Node Build()
    {
        // Enumerated on the thread pool, handled on the UI thread, stopped when the component unmounts.
        Inbox.Consume(messages, message => Messages.Add(message));

        return Text(() => Messages.Count == 0 ? "No messages" : $"{Messages.Count} messages, the last: {Messages[^1]}")
            .TestId("chat");
    }
}
// endsnippet: consume
