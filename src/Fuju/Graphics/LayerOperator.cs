namespace Fuju.Graphics;

/// <summary>
/// How a layer's content is composited with what is already drawn behind it, so that one piece of content masks
/// another: the Porter-Duff operators and two luminance mattes. Pass one to
/// <see cref="PaintContext.PushLayer(Rect, LayerOperator, float)"/>.
/// </summary>
/// <remarks>
/// <para>
/// Below, S is the layer's content and D is what is behind it (the backdrop), both premultiplied; αS and αD are their
/// alphas, and L(D) is the luminance of D's premultiplied colour, <c>0.2126 R + 0.7152 G + 0.0722 B</c>, which is 0
/// where D is transparent.
/// </para>
/// <para>
/// Unlike a <see cref="BlendMode"/>, the result <b>replaces</b> what is behind the layer inside the layer's bounds
/// instead of being drawn over it: pixels the content does not cover are cleared when the operator says so (the
/// backdrop is gone under <see cref="SourceIn"/> wherever the layer has nothing), and pixels outside the bounds are
/// untouched. The result is mixed with the backdrop by the layer's opacity times its shape's coverage, so the
/// anti-aliased edge of a rounded shape and a fading opacity blend smoothly with what was there.
/// </para>
/// <para>
/// <b>Track mattes</b> (as in Lottie): draw the matte, then the content to be matted in a layer with an operator, inside
/// an isolated group (<see cref="PaintContext.PushLayer(float)"/>) so that the matte is not drawn over what is behind
/// the group. The content's layer must cover the group's bounds. Use <see cref="SourceIn"/> for an alpha matte (the
/// content shows where the matte is opaque), <see cref="SourceOut"/> for an inverted alpha matte,
/// <see cref="LumaIn"/> for a luma matte and <see cref="LumaOut"/> for an inverted luma matte. The matte itself is
/// not visible: it is the backdrop the operator reads inside the group, and the result replaces it.
/// </para>
/// <para>
/// <b>Combined masks</b>: draw the masks into an isolated group, each in a layer whose operator combines it with the
/// masks drawn before it: <see cref="BlendMode.Normal"/> (an ordinary layer) adds, <see cref="DestinationOut"/> subtracts,
/// <see cref="DestinationIn"/> intersects, <see cref="Xor"/> takes the difference (Lottie's add, subtract,
/// intersect and difference), <see cref="Maximum"/> lightens and <see cref="Minimum"/> darkens (Lottie's lighten and
/// darken: the larger or the smaller of the mask and the masks before it). Then use the group as a matte as above.
/// A mask's feather is a Gaussian blur of the mask group: give the group an effect chain that blurs its content
/// (<see cref="EffectPass.Blur"/>) and use it as the matte, so a feathered edge is a ramp instead of a step.
/// </para>
/// </remarks>
public enum LayerOperator : byte
{
    /// <summary>The content where the backdrop is: <c>S · αD</c>. The backdrop is replaced; an alpha track matte.</summary>
    SourceIn = 0,

    /// <summary>The content where the backdrop is not: <c>S · (1 − αD)</c>. An inverted alpha track matte.</summary>
    SourceOut,

    /// <summary>The content over the backdrop, but only where the backdrop is: <c>S · αD + D · (1 − αS)</c>.</summary>
    SourceAtop,

    /// <summary>The backdrop where the content is: <c>D · αS</c>. Intersects a mask with what was drawn before it.</summary>
    DestinationIn,

    /// <summary>The backdrop where the content is not: <c>D · (1 − αS)</c>. Subtracts the content from what was drawn before it.</summary>
    DestinationOut,

    /// <summary>The backdrop over the content, but only where the content is: <c>D · αS + S · (1 − αD)</c>.</summary>
    DestinationAtop,

    /// <summary>Each where the other is not: <c>S · (1 − αD) + D · (1 − αS)</c>. The difference of two masks.</summary>
    Xor,

    /// <summary>The content scaled by the luminance of the backdrop: <c>S · L(D)</c>. A luma track matte.</summary>
    LumaIn,

    /// <summary>The content scaled by one minus the luminance of the backdrop: <c>S · (1 − L(D))</c>. An inverted luma track matte.</summary>
    LumaOut,

    /// <summary>The larger of the two, per channel and in alpha: <c>max(S, D)</c>. Lottie's "lighten" mask mode.</summary>
    Maximum,

    /// <summary>The smaller of the two, per channel and in alpha: <c>min(S, D)</c>. Lottie's "darken" mask mode.</summary>
    Minimum,

    /// <summary>The sum, at most 1, per channel and in alpha: <c>min(1, S + D)</c>. Lottie's "add" blend; <see cref="BlendMode.PlusLighter"/>.</summary>
    Plus,
}
