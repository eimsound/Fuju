namespace Fuju.Testing;

/// <summary>
/// Pixels captured from a renderer or read from a file: RGBA, 8 bits per channel, rows top to bottom,
/// with premultiplied alpha, as <see cref="Graphics.IRenderer.RenderToPixels"/> returns them.
/// </summary>
public sealed class Image
{
    /// <summary>Wraps pixels without copying them.</summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="premultipliedRgba"><c>width * height * 4</c> bytes, premultiplied.</param>
    public Image(int width, int height, byte[] premultipliedRgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        ArgumentNullException.ThrowIfNull(premultipliedRgba);
        if (premultipliedRgba.Length != width * height * 4)
            throw new ArgumentException("The pixel array must hold width * height * 4 bytes.", nameof(premultipliedRgba));
        Width = width;
        Height = height;
        Bytes = premultipliedRgba;
    }

    /// <summary>The width in pixels.</summary>
    public int Width { get; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; }

    /// <summary>The pixels: rows top to bottom, red, green, blue, alpha, premultiplied.</summary>
    public byte[] Bytes { get; }

    /// <summary>The pixel at a position, premultiplied.</summary>
    /// <param name="x">The column, from the left.</param>
    /// <param name="y">The row, from the top.</param>
    public Pixel this[int x, int y]
    {
        get
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
                throw new ArgumentOutOfRangeException(nameof(x), "The position lies outside the image.");
            int i = (y * Width + x) * 4;
            return new Pixel(Bytes[i], Bytes[i + 1], Bytes[i + 2], Bytes[i + 3]);
        }
    }

    /// <summary>Reads a PNG file (8-bit greyscale, grey with alpha, RGB or RGBA; see <see cref="Png"/>), premultiplying its alpha.</summary>
    public static Image Load(string path) => Png.Decode(File.ReadAllBytes(path));

    /// <summary>Writes the image as a PNG file with straight alpha, creating the directory if needed.</summary>
    public void Save(string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null)
            Directory.CreateDirectory(directory);
        File.WriteAllBytes(path, Png.Encode(this));
    }

    /// <summary>A copy of a rectangle of the image.</summary>
    public Image Crop(int x, int y, int width, int height)
    {
        if (x < 0 || y < 0 || width < 0 || height < 0 || x + width > Width || y + height > Height)
            throw new ArgumentOutOfRangeException(nameof(x), "The rectangle lies outside the image.");
        var bytes = new byte[width * height * 4];
        for (int row = 0; row < height; row++)
            Array.Copy(Bytes, ((y + row) * Width + x) * 4, bytes, row * width * 4, width * 4);
        return new Image(width, height, bytes);
    }
}

/// <summary>One premultiplied RGBA pixel.</summary>
public readonly struct Pixel : IEquatable<Pixel>
{
    /// <summary>Creates a pixel from premultiplied channels.</summary>
    public Pixel(byte R, byte G, byte B, byte A)
    {
        this.R = R;
        this.G = G;
        this.B = B;
        this.A = A;
    }

    /// <summary>Red, premultiplied.</summary>
    public byte R { get; init; }

    /// <summary>Green, premultiplied.</summary>
    public byte G { get; init; }

    /// <summary>Blue, premultiplied.</summary>
    public byte B { get; init; }

    /// <summary>Alpha.</summary>
    public byte A { get; init; }

    /// <summary>The largest difference between corresponding channels of two pixels.</summary>
    public static int Distance(Pixel a, Pixel b) =>
        Math.Max(Math.Max(Math.Abs(a.R - b.R), Math.Abs(a.G - b.G)), Math.Max(Math.Abs(a.B - b.B), Math.Abs(a.A - b.A)));

    /// <summary>The pixel an opaque colour is drawn as.</summary>
    public static Pixel Of(Color color)
    {
        float a = Math.Clamp(color.A, 0, 1);
        return new Pixel(ToByte(color.R * a), ToByte(color.G * a), ToByte(color.B * a), ToByte(a));
    }

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255), 0, 255);

    /// <inheritdoc/>
    public bool Equals(Pixel other) => R == other.R && G == other.G && B == other.B && A == other.A;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Pixel other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => R | (G << 8) | (B << 16) | (A << 24);

    /// <summary>Whether two pixels are equal.</summary>
    public static bool operator ==(Pixel left, Pixel right) => left.Equals(right);

    /// <summary>Whether two pixels differ.</summary>
    public static bool operator !=(Pixel left, Pixel right) => !left.Equals(right);

    /// <summary>The channels as <c>(r, g, b, a)</c>, for assertion messages.</summary>
    public override string ToString() =>
        "(" + R.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", " + G.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", "
        + B.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", " + A.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
}
