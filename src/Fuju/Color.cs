using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fuju;

/// <summary>
/// A colour with straight (non-premultiplied) alpha. Components are in the sRGB transfer curve
/// and range from 0 to 1.
/// </summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("R {R}, G {G}, B {B}, A {A}")]
public readonly struct Color : IEquatable<Color>
{
    /// <summary>Creates a colour from components between 0 and 1.</summary>
    /// <param name="R">The red component.</param>
    /// <param name="G">The green component.</param>
    /// <param name="B">The blue component.</param>
    /// <param name="A">The alpha component; 1 is opaque.</param>
    public Color(float R, float G, float B, float A)
    {
        this.R = R;
        this.G = G;
        this.B = B;
        this.A = A;
    }

    /// <summary>Fully transparent.</summary>
    public static Color Transparent => default;

    /// <summary>Opaque black.</summary>
    public static Color Black => new(0, 0, 0, 1); // Ours: the definition of black, not a design value.

    /// <summary>Opaque white.</summary>
    public static Color White => new(1, 1, 1, 1); // Ours: the definition of white, not a design value.

    /// <summary>The red component.</summary>
    public float R { get; init; }

    /// <summary>The green component.</summary>
    public float G { get; init; }

    /// <summary>The blue component.</summary>
    public float B { get; init; }

    /// <summary>The alpha component; 1 is opaque.</summary>
    public float A { get; init; }

    /// <summary>Creates an opaque colour from 8-bit components.</summary>
    public static Color Rgb(byte r, byte g, byte b) => new(r / 255f, g / 255f, b / 255f, 1);

    /// <summary>Creates a colour from 8-bit components.</summary>
    public static Color Rgba(byte r, byte g, byte b, byte a) => new(r / 255f, g / 255f, b / 255f, a / 255f);

    /// <summary>Creates an opaque colour from a <c>0xRRGGBB</c> value.</summary>
    public static Color Hex(uint rgb) => Rgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    /// <summary>Creates a colour from a <c>0xAARRGGBB</c> value, the order XAML's <c>#AARRGGBB</c> writes.</summary>
    public static Color Argb(uint argb) => Rgba((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));

    /// <summary>Returns this colour with a different alpha.</summary>
    public Color WithAlpha(float alpha) => this with { A = alpha };

    /// <inheritdoc/>
    public bool Equals(Color other) => R.Equals(other.R) && G.Equals(other.G) && B.Equals(other.B) && A.Equals(other.A);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Color other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(R, G, B, A);

    /// <summary>Whether two colours are equal.</summary>
    public static bool operator ==(Color left, Color right) => left.Equals(right);

    /// <summary>Whether two colours differ.</summary>
    public static bool operator !=(Color left, Color right) => !left.Equals(right);
}
