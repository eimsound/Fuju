using System.Buffers.Binary;

namespace Fuju.Typography;

/// <summary>What a font file says about one of its faces: its family names, style name, weight and slant.</summary>
/// <remarks>
/// Read from the file's own tables (<c>name</c>, <c>OS/2</c>, <c>head</c>) by <see cref="Read"/>, the same on every
/// system, so that an application's font is known by the same names everywhere. Text systems that match faces
/// themselves (the Linux one, the web's) use it; Core Text and DirectWrite read the same tables.
/// </remarks>
public readonly struct FontFaceInfo : IEquatable<FontFaceInfo>
{
    /// <summary>Describes a face.</summary>
    /// <param name="Index">The face's index in its file: 0, or its position in a collection (<c>.ttc</c>, <c>.otc</c>).</param>
    /// <param name="Family">The typographic family name (<c>name</c> 16, else 1), such as <c>"Inter"</c>.</param>
    /// <param name="LegacyFamily">The family name of the four-style model (<c>name</c> 21, else 1), such as <c>"Inter Display"</c>; often the same.</param>
    /// <param name="Weight">The weight class, 1 to 1000; 400 is regular.</param>
    /// <param name="Italic">Whether the face is italic or oblique.</param>
    /// <param name="IsVariable">Whether the face has variation axes (<c>fvar</c>), such as a weight axis.</param>
    public FontFaceInfo(int Index, string Family, string LegacyFamily, int Weight, bool Italic, bool IsVariable)
    {
        this.Index = Index;
        this.Family = Family;
        this.LegacyFamily = LegacyFamily;
        this.Weight = Weight;
        this.Italic = Italic;
        this.IsVariable = IsVariable;
    }

    /// <summary>The face's index in its file: 0, or its position in a collection.</summary>
    public int Index { get; init; }

    /// <summary>The typographic family name (<c>name</c> ID 16, else ID 1); empty in the default value.</summary>
    public string Family { get => field ?? ""; init; }

    /// <summary>The family name of the weight, width and slope model (<c>name</c> ID 21, else ID 1); often <see cref="Family"/>; empty in the default value.</summary>
    public string LegacyFamily { get => field ?? ""; init; }

    /// <summary>The weight class (<c>OS/2.usWeightClass</c>), 1 to 1000; 400 is regular.</summary>
    public int Weight { get; init; }

    /// <summary>Whether the face is italic or oblique (<c>OS/2.fsSelection</c>, else <c>head.macStyle</c>).</summary>
    public bool Italic { get; init; }

    /// <summary>Whether the face has variation axes (an <c>fvar</c> table).</summary>
    public bool IsVariable { get; init; }

    /// <summary>
    /// The face's style name (<c>name</c> ID 17, else ID 2), such as <c>"Bold Italic"</c> or <c>"SemiBold Condensed"</c>;
    /// empty when the file gives none (see <see cref="FontDescriptor.StyleName"/>).
    /// </summary>
    public string Style { get => field ?? ""; init; }

    // A variable face's named instances, as fvar lists them: each one's style name and axis values.
    private (string Name, FontVariations Axes)[]? Instances { get; init; }

    /// <summary>
    /// The axis values of the variable face's named instance (an <c>fvar</c> instance) whose style name is
    /// <paramref name="styleName"/>, without regard to case, or <see langword="null"/> when it has none of that name.
    /// </summary>
    public FontVariations? NamedInstance(string? styleName)
    {
        if (Instances is null || string.IsNullOrWhiteSpace(styleName))
            return null;
        foreach ((string name, FontVariations axes) in Instances)
        {
            if (string.Equals(name, styleName.Trim(), StringComparison.OrdinalIgnoreCase))
                return axes;
        }

        return null;
    }

    /// <summary>
    /// Reads the faces of a font file: OpenType or TrueType (<c>.otf</c>, <c>.ttf</c>) or a collection of them
    /// (<c>.ttc</c>, <c>.otc</c>). Compressed web fonts (WOFF, WOFF2) are not read.
    /// </summary>
    /// <param name="data">The whole file.</param>
    /// <returns>Every face in the file, in order.</returns>
    /// <exception cref="ArgumentException">The data is not such a font file, or a face has no family name.</exception>
    public static FontFaceInfo[] Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < 12)
            throw NotAFont("it is too short");
        uint tag = BinaryPrimitives.ReadUInt32BigEndian(data);
        if (tag == Tag('t', 't', 'c', 'f'))
        {
            if (data.Length < 12)
                throw NotAFont("its collection header is cut short");
            uint count = BinaryPrimitives.ReadUInt32BigEndian(data[8..]);
            if (count == 0 || count > 4096 || data.Length < 12 + (4 * (long)count))
                throw NotAFont("its collection header is damaged");
            var faces = new FontFaceInfo[count];
            for (int i = 0; i < count; i++)
            {
                uint offset = BinaryPrimitives.ReadUInt32BigEndian(data[(12 + (4 * i))..]);
                faces[i] = ReadFace(data, offset, i);
            }

            return faces;
        }

        if (tag == Tag('w', 'O', 'F', 'F') || tag == Tag('w', 'O', 'F', '2'))
            throw NotAFont("it is a compressed web font (WOFF); use the .ttf or .otf it was made from");
        return [ReadFace(data, 0, 0)];
    }

    private static FontFaceInfo ReadFace(ReadOnlySpan<byte> data, uint offset, int index)
    {
        if (offset > data.Length - 12)
            throw NotAFont("a face lies outside the file");
        ReadOnlySpan<byte> face = data[(int)offset..];
        uint version = BinaryPrimitives.ReadUInt32BigEndian(face);
        if (version != 0x00010000 && version != Tag('O', 'T', 'T', 'O') && version != Tag('t', 'r', 'u', 'e'))
            throw NotAFont("it does not start like an OpenType or TrueType font");
        int tables = BinaryPrimitives.ReadUInt16BigEndian(face[4..]);
        if (12 + (16 * tables) > face.Length)
            throw NotAFont("its table directory is cut short");

        ReadOnlySpan<byte> name = default, os2 = default, head = default, fvar = default;
        for (int t = 0; t < tables; t++)
        {
            ReadOnlySpan<byte> record = face.Slice(12 + (16 * t), 16);
            uint tableTag = BinaryPrimitives.ReadUInt32BigEndian(record);
            uint at = BinaryPrimitives.ReadUInt32BigEndian(record[8..]);
            uint length = BinaryPrimitives.ReadUInt32BigEndian(record[12..]);
            if (at > data.Length || length > data.Length - at)
                continue;
            ReadOnlySpan<byte> table = data.Slice((int)at, (int)length);
            if (tableTag == Tag('n', 'a', 'm', 'e'))
                name = table;
            else if (tableTag == Tag('O', 'S', '/', '2'))
                os2 = table;
            else if (tableTag == Tag('h', 'e', 'a', 'd'))
                head = table;
            else if (tableTag == Tag('f', 'v', 'a', 'r'))
                fvar = table;
        }

        string? legacy = ReadName(name, 1);
        string? typographic = ReadName(name, 16) ?? legacy;
        string? wws = ReadName(name, 21) ?? legacy;
        if (typographic is null || wws is null)
            throw NotAFont("a face has no family name");

        int weight = os2.Length >= 6 ? BinaryPrimitives.ReadUInt16BigEndian(os2[4..]) : 400;
        if (weight is < 1 or > 1000)
            weight = 400;
        bool italic = os2.Length >= 64
            ? (BinaryPrimitives.ReadUInt16BigEndian(os2[62..]) & 0x201) != 0
            : head.Length >= 46 && (BinaryPrimitives.ReadUInt16BigEndian(head[44..]) & 2) != 0;
        return new FontFaceInfo(index, typographic, wws, weight, italic, !fvar.IsEmpty)
        {
            Style = ReadName(name, 17) ?? ReadName(name, 2) ?? "",
            Instances = ReadInstances(fvar, name),
        };
    }

    /// <summary>The named instances of <c>fvar</c>: each one's subfamily name and its coordinates on every axis.</summary>
    private static (string Name, FontVariations Axes)[]? ReadInstances(ReadOnlySpan<byte> fvar, ReadOnlySpan<byte> name)
    {
        if (fvar.Length < 16)
            return null;
        int axesOffset = BinaryPrimitives.ReadUInt16BigEndian(fvar[4..]);
        int axisCount = BinaryPrimitives.ReadUInt16BigEndian(fvar[8..]);
        int axisSize = BinaryPrimitives.ReadUInt16BigEndian(fvar[10..]);
        int instanceCount = BinaryPrimitives.ReadUInt16BigEndian(fvar[12..]);
        int instanceSize = BinaryPrimitives.ReadUInt16BigEndian(fvar[14..]);
        if (instanceCount == 0 || axisSize < 20 || instanceSize < 4 + (4 * axisCount) || axesOffset + ((long)axisCount * axisSize) > fvar.Length)
            return null;
        var instances = new List<(string, FontVariations)>(instanceCount);
        int first = axesOffset + (axisCount * axisSize);
        var settings = new FontVariation[axisCount];
        for (int i = 0; i < instanceCount; i++)
        {
            int at = first + (i * instanceSize);
            if (at + instanceSize > fvar.Length)
                break;
            if (ReadName(name, BinaryPrimitives.ReadUInt16BigEndian(fvar[at..])) is not { } instanceName)
                continue;
            for (int a = 0; a < axisCount; a++)
            {
                uint tag = BinaryPrimitives.ReadUInt32BigEndian(fvar[(axesOffset + (a * axisSize))..]);
                settings[a] = new FontVariation(tag, BinaryPrimitives.ReadInt32BigEndian(fvar[(at + 4 + (4 * a))..]) / 65536f);
            }

            instances.Add((instanceName, FontVariations.Of(settings)));
        }

        return instances.Count == 0 ? null : instances.ToArray();
    }

    /// <summary>
    /// A name from the <c>name</c> table: Windows Unicode English (US) first, then any Windows Unicode, then Unicode,
    /// then Macintosh Roman.
    /// </summary>
    private static string? ReadName(ReadOnlySpan<byte> table, int nameId)
    {
        if (table.Length < 6)
            return null;
        int count = BinaryPrimitives.ReadUInt16BigEndian(table[2..]);
        int storage = BinaryPrimitives.ReadUInt16BigEndian(table[4..]);
        int best = -1, bestRank = int.MaxValue;
        for (int i = 0; i < count && 6 + (12 * (i + 1)) <= table.Length; i++)
        {
            ReadOnlySpan<byte> r = table.Slice(6 + (12 * i), 12);
            if (BinaryPrimitives.ReadUInt16BigEndian(r[6..]) != nameId)
                continue;
            int platform = BinaryPrimitives.ReadUInt16BigEndian(r);
            int encoding = BinaryPrimitives.ReadUInt16BigEndian(r[2..]);
            int language = BinaryPrimitives.ReadUInt16BigEndian(r[4..]);
            int rank = platform switch
            {
                3 when encoding is 1 or 10 => language == 0x409 ? 0 : 1,
                0 => 2,
                1 when encoding == 0 => language == 0 ? 3 : 4,
                _ => int.MaxValue,
            };
            if (rank < bestRank)
            {
                bestRank = rank;
                best = i;
            }
        }

        if (best < 0)
            return null;
        ReadOnlySpan<byte> record = table.Slice(6 + (12 * best), 12);
        int length = BinaryPrimitives.ReadUInt16BigEndian(record[8..]);
        int offset = storage + BinaryPrimitives.ReadUInt16BigEndian(record[10..]);
        if (offset > table.Length || length > table.Length - offset)
            return null;
        ReadOnlySpan<byte> bytes = table.Slice(offset, length);
        string text;
        if (bestRank <= 2)
        {
            Span<char> chars = bytes.Length / 2 <= 256 ? stackalloc char[bytes.Length / 2] : new char[bytes.Length / 2];
            for (int c = 0; c < chars.Length; c++)
                chars[c] = (char)BinaryPrimitives.ReadUInt16BigEndian(bytes[(2 * c)..]);
            text = new string(chars);
        }
        else
        {
            // Macintosh Roman: family names are ASCII in practice; anything above is replaced.
            Span<char> chars = bytes.Length <= 256 ? stackalloc char[bytes.Length] : new char[bytes.Length];
            for (int c = 0; c < chars.Length; c++)
                chars[c] = bytes[c] < 0x80 ? (char)bytes[c] : '�';
            text = new string(chars);
        }

        text = text.Trim();
        return text.Length == 0 ? null : text;
    }

    private static uint Tag(char a, char b, char c, char d) => ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | d;

    private static ArgumentException NotAFont(string why) =>
        new("The data is not a font that can be loaded: " + why + ".", "data");

    /// <inheritdoc/>
    public bool Equals(FontFaceInfo other) =>
        Index == other.Index && string.Equals(Family, other.Family, StringComparison.Ordinal) &&
        string.Equals(LegacyFamily, other.LegacyFamily, StringComparison.Ordinal) && Weight == other.Weight &&
        Italic == other.Italic && IsVariable == other.IsVariable && string.Equals(Style, other.Style, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontFaceInfo other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(Index, Family is null ? 0 : string.GetHashCode(Family, StringComparison.Ordinal), Weight, Italic);

    /// <summary>Whether two descriptions are equal.</summary>
    public static bool operator ==(FontFaceInfo left, FontFaceInfo right) => left.Equals(right);

    /// <summary>Whether two descriptions differ.</summary>
    public static bool operator !=(FontFaceInfo left, FontFaceInfo right) => !left.Equals(right);
}
