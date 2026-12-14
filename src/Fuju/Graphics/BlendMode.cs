namespace Fuju.Graphics;

/// <summary>
/// How a layer's contents are combined with what is already drawn behind it, as defined by the W3C
/// "Compositing and Blending Level 1" specification. Pass one to
/// <see cref="PaintContext.PushLayer(Rect, BlendMode, float)"/>.
/// </summary>
public enum BlendMode : byte
{
    /// <summary>The layer is drawn over what is behind it; the layer's colours are not mixed with the backdrop's.</summary>
    Normal = 0,

    /// <summary>The colours are multiplied, so the result is never lighter than either.</summary>
    Multiply,

    /// <summary>The colours are inverted, multiplied and inverted again, so the result is never darker than either.</summary>
    Screen,

    /// <summary>Multiplies or screens depending on how light the backdrop is.</summary>
    Overlay,

    /// <summary>The darker of the two colours in each channel.</summary>
    Darken,

    /// <summary>The lighter of the two colours in each channel.</summary>
    Lighten,

    /// <summary>The backdrop is brightened to reflect the layer's colour.</summary>
    ColorDodge,

    /// <summary>The backdrop is darkened to reflect the layer's colour.</summary>
    ColorBurn,

    /// <summary>Multiplies or screens depending on how light the layer's colour is.</summary>
    HardLight,

    /// <summary>A softer <see cref="HardLight"/>: darkens or lightens the backdrop depending on the layer's colour.</summary>
    SoftLight,

    /// <summary>The absolute difference of the two colours in each channel.</summary>
    Difference,

    /// <summary>Like <see cref="Difference"/> with lower contrast.</summary>
    Exclusion,

    /// <summary>The hue of the layer with the saturation and luminosity of the backdrop.</summary>
    Hue,

    /// <summary>The saturation of the layer with the hue and luminosity of the backdrop.</summary>
    Saturation,

    /// <summary>The hue and saturation of the layer with the luminosity of the backdrop.</summary>
    Color,

    /// <summary>The luminosity of the layer with the hue and saturation of the backdrop.</summary>
    Luminosity,

    /// <summary>
    /// The colours and the alpha are added, each at most 1: <c>min(1, S + D)</c> on premultiplied values. Lottie's "add"
    /// blend. A layer with this mode is composited as a <see cref="LayerOperator.Plus"/> operator layer, because the sum
    /// cannot be produced by drawing over the backdrop; a paint sink still receives <see cref="PlusLighter"/>.
    /// </summary>
    PlusLighter,

    /// <summary>
    /// Each channel is 1 where the layer's and the backdrop's colours add up to 1 or more and 0 elsewhere:
    /// <c>B(Cb, Cs) = Cs + Cb ≥ 1 ? 1 : 0</c> on unpremultiplied colours, composited as the separable W3C modes are. After
    /// Effects' and Photoshop's "hard mix", Lottie's blend mode 17 (Skottie's <c>hardMix</c> blender,
    /// <c>min(floor(Cs + Cb), 1)</c>).
    /// </summary>
    HardMix,
}
