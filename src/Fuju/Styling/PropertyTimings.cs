using System.Numerics;
using Fuju.Animation;

namespace Fuju.Styling;

/// <summary>
/// Per-property timings for <c>.EnterTiming(...)</c> and <c>.ExitTiming(...)</c>, allocated on a node's style only
/// when one of those modifiers is called. An application that never uses them constructs no subclass, so Native AOT
/// drops the timing table, array, lookup and delay arithmetic from the binary.
/// </summary>
internal abstract class PropertyTimings
{
    /// <summary>Starts the track for <paramref name="property"/> if an entry names it.</summary>
    public abstract bool TryStart(ref Track track, StyleProperties property, Vector4 from, Vector4 to, TimeSpan now, Theming.Theme theme);
}

/// <summary>The one implementation of <see cref="PropertyTimings"/>, instantiated only by <c>EnterTiming</c> and <c>ExitTiming</c>.</summary>
internal sealed class PropertyTimingTable : PropertyTimings
{
    private readonly struct Entry(StyleProperties properties, Motion motion, bool isSpring, Spring spring, Theming.ThemeToken<Spring>? springToken, long delayTicks)
    {
        public readonly StyleProperties Properties = properties;
        public readonly Motion Motion = motion;
        public readonly bool IsSpring = isSpring;
        public readonly Spring Spring = spring;
        public readonly Theming.ThemeToken<Spring>? SpringToken = springToken;
        public readonly long DelayTicks = delayTicks;
    }

    private Entry[] _entries;

    private PropertyTimingTable(Entry entry) => _entries = [entry];

    public static PropertyTimings Add(PropertyTimings? existing, StyleProperties properties, Motion motion, TimeSpan delay) =>
        Add(existing, new Entry(properties, motion, false, default, null, delay.Ticks));

    public static PropertyTimings Add(PropertyTimings? existing, StyleProperties properties, Spring spring, Theming.ThemeToken<Spring>? token, TimeSpan delay) =>
        Add(existing, new Entry(properties, default, true, spring, token, delay.Ticks));

    private static PropertyTimings Add(PropertyTimings? existing, Entry entry)
    {
        if (existing is PropertyTimingTable table)
        {
            int count = table._entries.Length;
            var grown = new Entry[count + 1];
            Array.Copy(table._entries, grown, count);
            grown[count] = entry;
            table._entries = grown;
            return table;
        }

        return new PropertyTimingTable(entry);
    }

    public override bool TryStart(ref Track track, StyleProperties property, Vector4 from, Vector4 to, TimeSpan now, Theming.Theme theme)
    {
        Entry[] entries = _entries;
        // Later declarations win.
        for (int i = entries.Length - 1; i >= 0; i--)
        {
            if ((entries[i].Properties & property) != 0)
            {
                ref readonly Entry entry = ref entries[i];
                if (entry.IsSpring)
                    track.StartSpring(from, to, entry.SpringToken is { } token ? theme.Get(token) : entry.Spring);
                else
                    track.StartTween(from, to, entry.Motion);
                long delay = entry.DelayTicks;
                track.StartAt(delay != 0 ? now + TimeSpan.FromTicks(delay) : now);
                return true;
            }
        }

        return false;
    }
}
