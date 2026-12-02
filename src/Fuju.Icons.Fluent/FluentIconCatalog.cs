using System.Diagnostics.CodeAnalysis;

namespace Fuju;

/// <summary>
/// Every icon of <see cref="FluentIcons"/> by name, for an application that lists icons or looks them up at run time:
/// an icon picker, a browser of the set, icons named in data or settings. <see cref="Count"/> icons, each with its
/// name (<see cref="NameAt"/>, sorted by ordinal comparison), found by name (<see cref="IndexOf"/>,
/// <see cref="TryGet"/>, <see cref="Get(string)"/>) and drawn as a path (<see cref="Get(int)"/>).
/// </summary>
/// <example>
/// <code>
/// for (int i = 0; i &lt; FluentIconCatalog.Count; i++)
///     if (FluentIconCatalog.NameAt(i).StartsWith("Arrow", StringComparison.Ordinal)) ...
/// VectorPath? saved = FluentIconCatalog.TryGet(settings.Icon, out VectorPath? icon) ? icon : null;
/// </code>
/// </example>
/// <remarks>
/// <para>
/// <b>Cost.</b> The catalogue is opt-in: an application that names its icons (<c>FluentIcons.Add20Regular</c>) keeps
/// only those, and nothing of this class. One that uses the catalogue keeps every icon of the set, as one table of
/// their data (about 9.4 MB) with the names (about 0.5 MB) and a 12-byte record per icon, and no code per icon. Reading
/// a name allocates its string the first time; drawing an icon decodes its path the first time and keeps it.
/// </para>
/// <para>
/// <b>Names</b> are those of the <see cref="FluentIcons"/> properties (<c>Add20Regular</c>,
/// <c>TextBold16Regular_ko</c>). The catalogue holds its own copy of each icon's data, so the path it returns is equal in
/// shape to the property's but not the same instance.
/// </para>
/// </remarks>
public static partial class FluentIconCatalog
{
    private const int RecordSize = 12;

    private static string?[]? s_names;
    private static VectorPath?[]? s_paths;

    /// <summary>The name of the icon at an index, from 0 to <see cref="Count"/> − 1, in ordinal order.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the catalogue.</exception>
    public static string NameAt(int index)
    {
        ReadOnlySpan<byte> record = RecordAt(index);
        string?[] names = s_names ??= new string?[Count];
        return names[index] ??= System.Text.Encoding.ASCII.GetString(NameBytes(record));
    }

    /// <summary>The icon at an index, from 0 to <see cref="Count"/> − 1, as the path <c>UI.Icon</c> draws.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the catalogue.</exception>
    public static VectorPath Get(int index)
    {
        ReadOnlySpan<byte> record = RecordAt(index);
        VectorPath?[] paths = s_paths ??= new VectorPath?[Count];
        return paths[index] ??= Decode(index, record);
    }

    /// <summary>The icon with a name (a <see cref="FluentIcons"/> property's name, compared ordinally).</summary>
    /// <exception cref="KeyNotFoundException">No icon has the name.</exception>
    public static VectorPath Get(string name)
    {
        int index = IndexOf(name);
        return index >= 0 ? Get(index) : throw new KeyNotFoundException("Fluent UI System Icons has no icon named \"" + name + "\".");
    }

    /// <summary>Finds the icon with a name; whether there is one.</summary>
    public static bool TryGet(string name, [NotNullWhen(true)] out VectorPath? icon)
    {
        int index = IndexOf(name);
        icon = index >= 0 ? Get(index) : null;
        return icon is not null;
    }

    /// <summary>The index of the icon with a name (compared ordinally), or -1.</summary>
    public static int IndexOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0 || name.Length > 255)
            return -1;
        Span<byte> key = stackalloc byte[name.Length];
        for (int i = 0; i < name.Length; i++)
        {
            if (name[i] > 127)
                return -1;
            key[i] = (byte)name[i];
        }

        int low = 0, high = Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int order = NameBytes(Records.Slice(middle * RecordSize, RecordSize)).SequenceCompareTo(key);
            if (order == 0)
                return middle;
            if (order < 0)
                low = middle + 1;
            else
                high = middle - 1;
        }

        return -1;
    }

    private static ReadOnlySpan<byte> RecordAt(int index)
    {
        if ((uint)index >= Count)
            throw new ArgumentOutOfRangeException(nameof(index), "Must be from 0 to Count - 1.");
        return Records.Slice(index * RecordSize, RecordSize);
    }

    private static ReadOnlySpan<byte> NameBytes(ReadOnlySpan<byte> record) =>
        Names.Slice(record[8] | record[9] << 8 | record[10] << 16, record[11]);

    private static VectorPath Decode(int index, ReadOnlySpan<byte> record)
    {
        ReadOnlySpan<byte> data = DataOf(record[0]).Slice(record[1] | record[2] << 8 | record[3] << 16, record[4] | record[5] << 8);
        bool mirrored = (record[7] & 1) != 0;
        bool color = (record[7] & 2) != 0;
        if (color)
        {
            return record[6] != 0
                ? VectorPath.FromEncodedColor(data, record[6], mirrored)
                : VectorPath.FromEncodedColor(data, RectangleViewBoxOf(index), mirrored);
        }

        return record[6] != 0
            ? VectorPath.FromEncoded(data, record[6], mirrored)
            : VectorPath.FromEncoded(data, RectangleViewBoxOf(index), mirrored);
    }
}
