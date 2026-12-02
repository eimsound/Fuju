using System.Buffers.Binary;
using System.Text;

namespace Fuju.Linux.DBus;

/// <summary>D-Bus message types.</summary>
internal enum DBusMessageType : byte
{
    Invalid = 0,
    MethodCall = 1,
    MethodReturn = 2,
    Error = 3,
    Signal = 4,
}

/// <summary>
/// Writes values in the D-Bus wire format, little-endian, into a growing buffer. Alignment is relative to the start of
/// the buffer, which is where a message (or its body, which starts at a multiple of 8) begins.
/// </summary>
internal sealed class DBusWriter
{
    private byte[] _buffer = new byte[256];
    private int _length;

    /// <summary>The bytes written so far.</summary>
    public ReadOnlySpan<byte> Written => _buffer.AsSpan(0, _length);

    public int Length => _length;

    public void Clear() => _length = 0;

    public void Align(int alignment)
    {
        int padded = (_length + alignment - 1) & ~(alignment - 1);
        Reserve(padded - _length);
        _buffer.AsSpan(_length, padded - _length).Clear();
        _length = padded;
    }

    public void Byte(byte value)
    {
        Reserve(1);
        _buffer[_length++] = value;
    }

    public void Boolean(bool value) => UInt32(value ? 1u : 0u);

    public void UInt32(uint value)
    {
        Align(4);
        Reserve(4);
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_length), value);
        _length += 4;
    }

    public void Int32(int value) => UInt32((uint)value);

    public void Double(double value)
    {
        Align(8);
        Reserve(8);
        BinaryPrimitives.WriteDoubleLittleEndian(_buffer.AsSpan(_length), value);
        _length += 8;
    }

    /// <summary>A STRING or OBJECT_PATH: a 32-bit length, the UTF-8 bytes and a NUL.</summary>
    public void String(string value)
    {
        int count = Encoding.UTF8.GetByteCount(value);
        UInt32((uint)count);
        Reserve(count + 1);
        Encoding.UTF8.GetBytes(value, _buffer.AsSpan(_length));
        _length += count;
        _buffer[_length++] = 0;
    }

    /// <summary>A SIGNATURE: an 8-bit length, the ASCII bytes and a NUL.</summary>
    public void Signature(string value)
    {
        Byte((byte)value.Length);
        Reserve(value.Length + 1);
        for (int i = 0; i < value.Length; i++)
            _buffer[_length++] = (byte)value[i];
        _buffer[_length++] = 0;
    }

    /// <summary>An ARRAY of BYTE (<c>ay</c>) holding <paramref name="text"/> in UTF-8 followed by a NUL, as the portals pass paths.</summary>
    public void NulTerminatedBytes(string text)
    {
        int count = Encoding.UTF8.GetByteCount(text);
        UInt32((uint)(count + 1));
        Reserve(count + 1);
        Encoding.UTF8.GetBytes(text, _buffer.AsSpan(_length));
        _length += count;
        _buffer[_length++] = 0;
    }

    /// <summary>Starts an array whose elements align to <paramref name="elementAlignment"/>; pass the result to <see cref="EndArray"/>.</summary>
    public (int LengthAt, int Start) BeginArray(int elementAlignment)
    {
        UInt32(0);
        int lengthAt = _length - 4;
        Align(elementAlignment);
        return (lengthAt, _length);
    }

    public void EndArray((int LengthAt, int Start) array) =>
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(array.LengthAt), (uint)(_length - array.Start));

    /// <summary>Starts a STRUCT or DICT_ENTRY.</summary>
    public void BeginStruct() => Align(8);

    /// <summary>Starts a VARIANT holding a value of <paramref name="signature"/>, which the caller writes next.</summary>
    public void Variant(string signature) => Signature(signature);

    public void Raw(ReadOnlySpan<byte> bytes)
    {
        Reserve(bytes.Length);
        bytes.CopyTo(_buffer.AsSpan(_length));
        _length += bytes.Length;
    }

    private void Reserve(int count)
    {
        if (_length + count > _buffer.Length)
            Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _length + count));
    }
}

/// <summary>Reads values in the D-Bus wire format (little-endian only, as this client asks for nothing else).</summary>
internal ref struct DBusReader
{
    private readonly ReadOnlySpan<byte> _data;
    private int _position;

    /// <param name="data">The bytes, from a position aligned to 8 (a message, or its body).</param>
    public DBusReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _position = 0;
    }

    public readonly int Position => _position;

    public readonly bool AtEnd => _position >= _data.Length;

    public void Align(int alignment)
    {
        _position = (_position + alignment - 1) & ~(alignment - 1);
        if (_position > _data.Length)
            throw new InvalidDataException("A D-Bus value runs past the end of its message.");
    }

    public byte Byte()
    {
        Need(1);
        return _data[_position++];
    }

    public bool Boolean() => UInt32() != 0;

    public uint UInt32()
    {
        Align(4);
        Need(4);
        uint value = BinaryPrimitives.ReadUInt32LittleEndian(_data.Slice(_position));
        _position += 4;
        return value;
    }

    public int Int32() => (int)UInt32();

    public ulong UInt64()
    {
        Align(8);
        Need(8);
        ulong value = BinaryPrimitives.ReadUInt64LittleEndian(_data.Slice(_position));
        _position += 8;
        return value;
    }

    public double Double() => BitConverter.UInt64BitsToDouble(UInt64());

    public string String()
    {
        int length = (int)UInt32();
        Need(length + 1);
        string value = Encoding.UTF8.GetString(_data.Slice(_position, length));
        _position += length + 1;
        return value;
    }

    public string Signature()
    {
        int length = Byte();
        Need(length + 1);
        string value = Encoding.ASCII.GetString(_data.Slice(_position, length));
        _position += length + 1;
        return value;
    }

    /// <summary>A STRING or OBJECT_PATH as its UTF-8 bytes (without the NUL), without creating a string.</summary>
    public ReadOnlySpan<byte> StringBytes()
    {
        int length = (int)UInt32();
        Need(length + 1);
        ReadOnlySpan<byte> value = _data.Slice(_position, length);
        _position += length + 1;
        return value;
    }

    /// <summary>A SIGNATURE (a variant's type, say) as its ASCII bytes (without the NUL), without creating a string.</summary>
    public ReadOnlySpan<byte> SignatureBytes()
    {
        int length = Byte();
        Need(length + 1);
        ReadOnlySpan<byte> value = _data.Slice(_position, length);
        _position += length + 1;
        return value;
    }

    /// <summary>Starts an array: returns the position where it ends.</summary>
    public int BeginArray(int elementAlignment)
    {
        int length = (int)UInt32();
        Align(elementAlignment);
        Need(length);
        return _position + length;
    }

    public void BeginStruct() => Align(8);

    /// <summary>Skips one complete value of the single complete type at the start of <paramref name="signature"/>.</summary>
    public void Skip(ReadOnlySpan<char> signature)
    {
        int used = SkipOne(signature);
        if (used != signature.Length)
            Skip(signature.Slice(used));
    }

    private int SkipOne(ReadOnlySpan<char> signature)
    {
        switch (signature[0])
        {
            case 'y':
                Byte();
                return 1;
            case 'n' or 'q':
                Align(2);
                Need(2);
                _position += 2;
                return 1;
            case 'b' or 'i' or 'u' or 'h':
                UInt32();
                return 1;
            case 'x' or 't' or 'd':
                UInt64();
                return 1;
            case 's' or 'o':
                String();
                return 1;
            case 'g':
                Signature();
                return 1;
            case 'v':
            {
                string inner = Signature();
                Skip(inner);
                return 1;
            }
            case 'a':
            {
                int elementLength = CompleteTypeLength(signature.Slice(1));
                int end = BeginArray(AlignmentOf(signature[1]));
                _position = end;
                return 1 + elementLength;
            }
            case '(' or '{':
            {
                int length = CompleteTypeLength(signature);
                BeginStruct();
                Skip(signature.Slice(1, length - 2));
                return length;
            }
            default:
                throw new InvalidDataException("Unknown D-Bus type '" + signature[0] + "'.");
        }
    }

    /// <summary>The number of characters of the single complete type at the start of <paramref name="signature"/>.</summary>
    internal static int CompleteTypeLength(ReadOnlySpan<char> signature)
    {
        if (signature[0] == 'a')
            return 1 + CompleteTypeLength(signature.Slice(1));
        if (signature[0] is '(' or '{')
        {
            int depth = 0;
            for (int i = 0; i < signature.Length; i++)
            {
                if (signature[i] is '(' or '{')
                    depth++;
                else if (signature[i] is ')' or '}' && --depth == 0)
                    return i + 1;
            }
            throw new InvalidDataException("Unbalanced D-Bus signature.");
        }
        return 1;
    }

    internal static int AlignmentOf(char type) => type switch
    {
        'y' or 'g' or 'v' => 1,
        'n' or 'q' => 2,
        'x' or 't' or 'd' or '(' or '{' => 8,
        _ => 4,
    };

    private readonly void Need(int count)
    {
        if (_position + count > _data.Length)
            throw new InvalidDataException("A D-Bus value runs past the end of its message.");
    }
}

/// <summary>A received message: its header fields and its body.</summary>
internal sealed class DBusMessage
{
    public DBusMessageType Type { get; init; }

    public byte Flags { get; init; }

    public uint Serial { get; init; }

    public uint ReplySerial { get; init; }

    public string? Path { get; init; }

    public string? Interface { get; init; }

    public string? Member { get; init; }

    public string? ErrorName { get; init; }

    public string? Destination { get; init; }

    public string? Sender { get; init; }

    public string Signature { get; init; } = "";

    public byte[] Body { get; init; } = [];

    /// <summary>A reader over the body.</summary>
    public DBusReader Reader() => new(Body);

    /// <summary>The first string of an error's body, its message, if it has one.</summary>
    public string ErrorText()
    {
        if (Signature.Length > 0 && Signature[0] == 's')
        {
            DBusReader reader = Reader();
            return ErrorName + ": " + reader.String();
        }
        return ErrorName ?? "error";
    }

    /// <summary>The total length of the message that starts with <paramref name="data"/>, or -1 if its fixed header is incomplete.</summary>
    internal static int MessageLength(ReadOnlySpan<byte> data)
    {
        if (data.Length < 16)
            return -1;
        if (data[0] != (byte)'l')
            throw new InvalidDataException("The bus sent a big-endian message, which this client does not read.");
        uint body = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4));
        uint fields = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(12));
        long header = (16 + fields + 7) & ~7L;
        long total = header + body;
        if (total > 128 * 1024 * 1024)
            throw new InvalidDataException("A D-Bus message is longer than the protocol allows.");
        return (int)total;
    }

    /// <summary>Parses one complete message.</summary>
    internal static DBusMessage Parse(ReadOnlySpan<byte> data)
    {
        DBusReader reader = new(data);
        reader.Byte();
        DBusMessageType type = (DBusMessageType)reader.Byte();
        byte flags = reader.Byte();
        reader.Byte(); // Protocol version.
        uint bodyLength = reader.UInt32();
        uint serial = reader.UInt32();
        string? path = null, iface = null, member = null, error = null, destination = null, sender = null, signature = null;
        uint replySerial = 0;
        int end = reader.BeginArray(8);
        while (reader.Position < end)
        {
            reader.BeginStruct();
            byte code = reader.Byte();
            string inner = reader.Signature();
            switch (code)
            {
                case 1: path = reader.String(); break;
                case 2: iface = reader.String(); break;
                case 3: member = reader.String(); break;
                case 4: error = reader.String(); break;
                case 5: replySerial = reader.UInt32(); break;
                case 6: destination = reader.String(); break;
                case 7: sender = reader.String(); break;
                case 8: signature = reader.Signature(); break;
                default: reader.Skip(inner); break;
            }
        }
        reader.Align(8);
        return new DBusMessage
        {
            Type = type,
            Flags = flags,
            Serial = serial,
            ReplySerial = replySerial,
            Path = path,
            Interface = iface,
            Member = member,
            ErrorName = error,
            Destination = destination,
            Sender = sender,
            Signature = signature ?? "",
            Body = data.Slice(reader.Position, (int)bodyLength).ToArray(),
        };
    }
}
