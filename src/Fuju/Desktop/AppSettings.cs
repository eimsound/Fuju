using System.Globalization;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The application's settings: small typed values kept across runs in the place each system keeps them (see
/// <see cref="IPlatformSettingsStore"/>), read and written as tracked state.
/// </summary>
/// <remarks>
/// <para>
/// Declare each setting once, usually as a static field, and read or write its <see cref="Setting{T}.Value"/> like any
/// state: a binding that reads it follows it, and a write is stored at once.
/// </para>
/// <code>
/// static readonly Setting&lt;bool&gt; ShowGrid = AppSettings.Bool("showGrid", true);
/// ...
/// ToggleSwitch(() =&gt; ShowGrid.Value, v =&gt; ShowGrid.Value = v)
/// </code>
/// <para>
/// A setting is read from the store the first time its value is read while an application runs (or, in a test, while a
/// window is open), and again when a later run reaches another store. Where no store can be reached (before
/// <see cref="App.Run"/>, or on a platform that keeps no settings) it holds its default and what is written to it,
/// and a value written then is stored, replacing what was stored, once a store is reached. Values are stored as text: <c>true</c>/<c>false</c>, invariant-culture numbers and
/// the string itself; a stored value that does not parse counts as none. Changes another process makes are not
/// followed. Two settings with one key share the stored value but not their tracked state. Settings belong on the UI
/// thread, as all state does.
/// </para>
/// </remarks>
public static class AppSettings
{
    /// <summary>A setting holding a Boolean.</summary>
    /// <param name="key">The name it is stored under.</param>
    /// <param name="defaultValue">Its value when nothing is stored.</param>
    public static Setting<bool> Bool(string key, bool defaultValue = false) => new(key, defaultValue, BoolCodec.Instance);

    /// <summary>A setting holding an integer.</summary>
    /// <param name="key">The name it is stored under.</param>
    /// <param name="defaultValue">Its value when nothing is stored.</param>
    public static Setting<int> Int(string key, int defaultValue = 0) => new(key, defaultValue, IntCodec.Instance);

    /// <summary>A setting holding a number.</summary>
    /// <param name="key">The name it is stored under.</param>
    /// <param name="defaultValue">Its value when nothing is stored.</param>
    public static Setting<double> Double(string key, double defaultValue = 0) => new(key, defaultValue, DoubleCodec.Instance);

    /// <summary>A setting holding a string.</summary>
    /// <param name="key">The name it is stored under.</param>
    /// <param name="defaultValue">Its value when nothing is stored.</param>
    public static Setting<string> String(string key, string defaultValue = "") => new(key, defaultValue, StringCodec.Instance);

    /// <summary>The store of the platform the running application (or the window whose code runs) is on, if it keeps settings.</summary>
    internal static IPlatformSettingsStore? Store => (App.RunningPlatform ?? WindowHost.Ambient?.Platform ?? UIDispatcher.Current?.Platform) as IPlatformSettingsStore;

    /// <summary>Turns values into text and back.</summary>
    internal abstract class Codec<T>
    {
        public abstract string Format(T value);

        public abstract bool TryParse(string text, out T value);
    }

    private sealed class BoolCodec : Codec<bool>
    {
        public static readonly BoolCodec Instance = new();

        public override string Format(bool value) => value ? "true" : "false";

        public override bool TryParse(string text, out bool value)
        {
            value = text == "true";
            return value || text == "false";
        }
    }

    private sealed class IntCodec : Codec<int>
    {
        public static readonly IntCodec Instance = new();

        public override string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

        public override bool TryParse(string text, out int value) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private sealed class DoubleCodec : Codec<double>
    {
        public static readonly DoubleCodec Instance = new();

        public override string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        public override bool TryParse(string text, out double value) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private sealed class StringCodec : Codec<string>
    {
        public static readonly StringCodec Instance = new();

        public override string Format(string value) => value;

        public override bool TryParse(string text, out string value)
        {
            value = text;
            return true;
        }
    }
}

/// <summary>One of the application's settings (see <see cref="AppSettings"/>): a typed value kept across runs, tracked.</summary>
/// <typeparam name="T"><see cref="bool"/>, <see cref="int"/>, <see cref="double"/> or <see cref="string"/>.</typeparam>
public sealed class Setting<T> : Observable
{
    private readonly AppSettings.Codec<T> _codec;
    private T _value;
    private IPlatformSettingsStore? _store; // The store the value was last read from.
    private bool _pending; // Written while no store could be reached: stored when one is.

    internal Setting(string key, T defaultValue, AppSettings.Codec<T> codec)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(defaultValue);
        Key = key;
        DefaultValue = defaultValue;
        _codec = codec;
        _value = defaultValue;
    }

    /// <summary>The name the value is stored under.</summary>
    public string Key { get; }

    /// <summary>The value when nothing is stored.</summary>
    public T DefaultValue { get; }

    /// <summary>The value; tracked. Setting it stores it at once.</summary>
    public T Value
    {
        get
        {
            Load();
            return Get(ref _value);
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            IPlatformSettingsStore? store = Load();
            if (Set(ref _value, value))
            {
                if (store is null)
                    _pending = true;
                else
                    store.WriteSetting(Key, _codec.Format(value));
            }
        }
    }

    /// <summary>Forgets the stored value: the setting goes back to <see cref="DefaultValue"/>.</summary>
    public void Reset()
    {
        IPlatformSettingsStore? store = Load();
        Set(ref _value, DefaultValue);
        _pending = store is null;
        store?.WriteSetting(Key, null);
    }

    /// <summary>Reads the value from the store that can be reached now, if it is not the one last read; returns that store.</summary>
    private IPlatformSettingsStore? Load()
    {
        IPlatformSettingsStore? store = AppSettings.Store;
        if (store is null || ReferenceEquals(store, _store))
            return store;
        _store = store; // Another application run (or test platform) reads its own value.
        if (_pending)
        {
            _pending = false; // What was written before the application ran wins, and is stored now.
            store.WriteSetting(Key, EqualityComparer<T>.Default.Equals(_value, DefaultValue) ? null : _codec.Format(_value));
            return store;
        }

        Set(ref _value, store.ReadSetting(Key) is { } text && _codec.TryParse(text, out T stored) ? stored : DefaultValue);
        return store;
    }
}
