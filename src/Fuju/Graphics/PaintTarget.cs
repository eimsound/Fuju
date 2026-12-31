using System.Numerics;
using Fuju.Styling;
using Fuju.Typography;
using TransformState = Fuju.Graphics.PaintContext.TransformState;

namespace Fuju.Graphics;

/// <summary>
/// What a <see cref="PaintContext"/> paints into: the one contract between painting and what a window shows. A window
/// has one target, chosen when it opens: <see cref="ScenePaintTarget"/> makes the primitives a renderer draws,
/// <see cref="SinkPaintTarget"/> the commands of an <see cref="IPaintSink"/>. Nodes, controls and the context do not
/// know which.
/// </summary>
/// <remarks>
/// <para>
/// <b>Who does what.</b> The context and the nodes decide what is painted and in which order: the walk over the tree,
/// which nodes paint again, what they inherit, and the order of clips, layers and transforms. The target decides how
/// that reaches its output: where the origin is in its own coordinates, snapping, atlases, tessellation, encoding, and
/// what it keeps from one frame to the next.
/// </para>
/// <para>
/// <b>Coordinates.</b> Every command is in logical pixels relative to the current origin, which is the painting node's
/// top-left corner moved by what <see cref="Translate"/> added since. The target keeps the origin in the form it needs
/// (device pixels split into whole and fraction for a scene, logical pixels from the enclosing node for a sink) and
/// gives the state back through <see cref="TransformState"/>, which only it reads.
/// </para>
/// <para>
/// <b>Checked before.</b> The context has checked every argument and left out what shows nothing (a transparent
/// colour, an empty path) before it calls, so a target draws what it is given. Clips and layers a target is asked to
/// pop were pushed.
/// </para>
/// <para>
/// <b>Retention.</b> For each node the tree walk says one of three things: keep it as it was
/// (<see cref="RetainNode"/>, which a target may refuse, and the node is then painted), paint it again though its own
/// paint did not change (<see cref="BeginNode"/> with <c>anew</c> false), or paint it again. What a target holds of a
/// node from frame to frame it keeps in the node's <see cref="PaintRecord"/>, which no one else reads.
/// </para>
/// <para>
/// <b>Capabilities.</b> What only some targets can do is asked, never assumed from the kind of target: effect shaders
/// (<see cref="Supports"/>), text drawn as text (<see cref="ReadsText"/>), and the members that do nothing by default
/// (external and video textures, native text fields).
/// </para>
/// <para>A frame is started on the target itself, with what that kind of target needs for one.</para>
/// </remarks>
internal abstract class PaintTarget
{
    // The origin in logical window coordinates, and the clips and layers open: kept the same way by every target.
    private protected float _x;
    private protected float _y;
    private protected int _clipDepth;
    private protected int _layerDepth;

    /// <summary>The context that paints into this target.</summary>
    internal PaintContext Context { get; private set; } = null!;

    /// <summary>Binds the target to the one context that paints into it.</summary>
    internal void Attach(PaintContext context)
    {
        if (Context is not null)
            throw new InvalidOperationException("A paint target serves one paint context.");
        Context = context;
    }

    /// <summary>Device pixels per logical pixel in the frame being painted.</summary>
    internal float Scale { get; private protected set; } = 1;

    /// <summary>Where the painting node's top-left corner is, in logical window coordinates.</summary>
    internal float X => _x;

    /// <inheritdoc cref="X"/>
    internal float Y => _y;

    /// <summary>The number of clips open.</summary>
    internal int ClipDepth => _clipDepth;

    /// <summary>The number of layers open.</summary>
    internal int LayerDepth => _layerDepth;

    /// <summary>
    /// A number for the state nodes are entered with, fresh whenever any of it changes; zero for a target that keeps none.
    /// </summary>
    internal ulong Epoch { get; set; }

    /// <summary>The number of nodes whose paint code ran in the last frame.</summary>
    internal int PaintedNodes { get; private protected set; }

    /// <summary>The number of nodes kept from the frame before in the last frame (descendants of those not counted).</summary>
    internal int ReplayedNodes { get; private protected set; }

    /// <summary>The number of operations replayed in the last frame.</summary>
    internal int ReplayedOps { get; private protected set; }

    /// <summary>The number of nodes whose range was left out of the last frame because nothing of it could be seen.</summary>
    internal int DroppedNodes { get; private protected set; }

    /// <summary>The number of nodes the last patched frame painted again in place.</summary>
    internal int PatchedNodes { get; private protected set; }

    /// <summary>Why the last frame that could have been patched was not, for tests and diagnostics; null if it was.</summary>
    internal string? PatchRefusal { get; private protected set; }

    // ---- Capabilities ----

    /// <summary>Whether a layer can run <paramref name="shader"/>; when not, callers fall back or leave it out.</summary>
    internal abstract bool Supports(EffectShader shader);

    /// <summary>Whether the target draws the text glyph runs stand for, and so takes the source characters with them.</summary>
    internal virtual bool ReadsText => false;

    /// <summary>
    /// Whether a node's style transform is pushed inside the node, as part of the node's own commands, which a kept node
    /// keeps; otherwise it is pushed around the node, before the node begins.
    /// </summary>
    internal virtual bool KeepsTransformsInNodes => false;

    /// <summary>
    /// Whether a node that draws several runs strokes them itself as one path (<see cref="AddGlyphOutlines"/>,
    /// <see cref="StrokeGlyphOutlines"/>) instead of giving each run its stroke.
    /// </summary>
    internal virtual bool StrokesGlyphsAcrossRuns => false;

    /// <summary>Whether what the target holds now draws <paramref name="bitmap"/>; a target that keeps no count says yes.</summary>
    internal virtual bool Shows(Bitmap bitmap) => true;

    /// <summary>A node unmounted from the window dropped the bitmaps it drew.</summary>
    internal virtual void OnImagesReleased(Node node)
    {
    }

    /// <summary>The window closed: no bitmap is kept for any node.</summary>
    internal virtual void ForgetImages()
    {
    }

    // ---- Nodes ----

    /// <summary>
    /// Moves the origin into a node at <paramref name="position"/>, returning the state <see cref="PopTransform"/> goes
    /// back to. Called before anything else touches the node's record.
    /// </summary>
    internal abstract TransformState EnterNode(Node node, ref PaintRecord record, Point position);

    /// <summary>
    /// Keeps a node nothing changed in as the target holds it from the last frame, where it is now. The origin is at the node.
    /// </summary>
    /// <returns>Whether it was kept; if not, the node is painted, starting with <see cref="BeginNode"/>.</returns>
    internal abstract bool RetainNode(Node node, ref PaintRecord record, Point position);

    /// <summary>Starts a node that paints afresh. The origin is at the node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="record">The node's record.</param>
    /// <param name="position">The node's position in its parent.</param>
    /// <param name="anew">
    /// Whether the node's own paint may differ from its last painting; <see langword="false"/> when it is painted only
    /// because something inside it changed (see <see cref="IPaintSink.BeginNode"/>).
    /// </param>
    internal abstract void BeginNode(Node node, ref PaintRecord record, Point position, bool anew);

    /// <summary>Ends the node started by <see cref="BeginNode"/>.</summary>
    internal abstract void EndNode(ref PaintRecord record);

    // ---- The origin and transforms ----

    /// <summary>Moves the origin by an amount in logical pixels.</summary>
    internal abstract void Translate(float dx, float dy);

    /// <summary>
    /// Applies a translation, then a uniform scale about a pivot, to what follows, painted at that value; see
    /// <see cref="PaintContext.PushTransform(float, float, float, float, float, bool)"/>.
    /// </summary>
    internal abstract TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY, bool subpixel);

    /// <summary>
    /// Applies a translation and scale painted at one value and shown at another; see
    /// <see cref="PaintContext.PushTransform(float, float, float, float, float, float, float, float)"/>.
    /// </summary>
    internal abstract TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY,
        float shownTranslateX, float shownTranslateY, float shownScale);

    /// <summary>
    /// Applies affine maps, painted at one and shown at another, of which at least one is not a translation with a
    /// positive uniform scale; see <see cref="PaintContext.PushTransform(in AffineTransform, in AffineTransform)"/>.
    /// </summary>
    internal abstract TransformState PushTransform(in AffineTransform painted, in AffineTransform shown);

    /// <summary>Goes back to the state a push or <see cref="EnterNode"/> saved.</summary>
    internal abstract void PopTransform(in TransformState saved);

    /// <summary>Turns on drawing quads without snapping them, returning the flag before; a target that never snaps keeps none.</summary>
    internal virtual bool PushSubpixel(bool subpixel) => false;

    /// <summary>Puts back the flag <see cref="PushSubpixel"/> returned.</summary>
    internal virtual void PopSubpixel(bool previous)
    {
    }

    /// <summary>
    /// Moves the origin so that the centre of <paramref name="logicalHeight"/> falls where a snapped rectangle of that
    /// height has its centre; a target that never snaps moves nothing. See <see cref="PaintContext.PushAlignedVerticalCenter"/>.
    /// </summary>
    internal abstract TransformState PushAlignedVerticalCenter(float logicalHeight, bool subpixel);

    // ---- Drawing ----

    /// <summary>Fills a rectangle with optional border and rounded corners; a quad without a border comes with no border colour and widths.</summary>
    internal abstract void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii);

    /// <summary>Draws a border cut into the dashes of a style that is not solid, in a colour that shows.</summary>
    internal abstract void DrawBorder(Rect bounds, Color color, Edges widths, CornerRadii cornerRadii, BorderStyle style);

    /// <summary>Draws the shadow of a rounded box.</summary>
    internal abstract void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow);

    /// <summary>Draws a straight or wavy line.</summary>
    internal abstract void DrawUnderline(float x, float y, float width, float thickness, Color color, bool wavy);

    /// <summary>
    /// Draws a run of glyphs in a colour, with the characters they stand for when the caller has them, and a stroke along
    /// their outlines when <paramref name="stroked"/>.
    /// </summary>
    internal abstract void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, bool colorGlyphs, float opacity,
        ReadOnlySpan<char> text, int textStart, float advance, bool isRightToLeft, FontFeatures? features, in TextStroke stroke, bool stroked);

    /// <summary>
    /// Draws glyphs filled with a gradient; <paramref name="first"/> is the colour of its first stop at the brush's
    /// opacity, which a target that cannot paint the gradient draws the glyphs in.
    /// </summary>
    internal abstract void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, in PaintBrush brush, Color first);

    /// <summary>Draws glyphs that each have a transform of their own, of which there is one for every glyph.</summary>
    internal abstract void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, ReadOnlySpan<AffineTransform> transforms, float fontSize, Color color);

    /// <summary>Adds the outlines of a run's glyphs to the path <see cref="StrokeGlyphOutlines"/> strokes (see <see cref="StrokesGlyphsAcrossRuns"/>).</summary>
    internal virtual void AddGlyphOutlines(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize)
    {
    }

    /// <summary>Strokes the outlines added since the last call as one path, and empties it.</summary>
    internal virtual void StrokeGlyphOutlines(in TextStroke stroke, float opacity)
    {
    }

    /// <summary>Draws part of a bitmap scaled to a rectangle, multiplied by a tint.</summary>
    internal abstract void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest);

    /// <summary>Draws the whole of an external texture; a target without such textures draws nothing.</summary>
    internal virtual void DrawExternalTexture(ExternalTexture texture, Rect bounds, CornerRadii cornerRadii, float opacity, bool nearest,
        ImageOrientation orientation)
    {
    }

    /// <summary>Draws part of an external texture; a target without such textures draws nothing.</summary>
    internal virtual void DrawExternalTexture(ExternalTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest,
        ImageOrientation orientation)
    {
    }

    /// <summary>Draws part of the last frame of a video texture; a target without such textures draws nothing.</summary>
    internal virtual void DrawVideoTexture(VideoTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint,
        ImageOrientation orientation)
    {
    }

    /// <summary>A stroke is about to be drawn: a target that strokes paths itself gets what it strokes with.</summary>
    internal virtual void EnsureStroker()
    {
    }

    /// <summary>Fills what a builder holds with a colour that shows, or strokes it when <paramref name="stroke"/> has a width.</summary>
    internal abstract void DrawPath(PathBuilder path, Point origin, float scale, Color color, in StrokeStyle stroke, bool snap, Rect extent);

    /// <summary>Fills or strokes what a builder holds with a brush that is not a solid colour.</summary>
    internal abstract void DrawPath(PathBuilder path, Point origin, float scale, in PaintBrush brush, in StrokeStyle stroke);

    /// <summary>Draws the Gaussian-blurred silhouette of what a builder holds, filled or stroked, in a colour.</summary>
    internal abstract void DrawBlurredPath(PathBuilder path, Point origin, float scale, Color color, float blur, in StrokeStyle stroke);

    /// <summary>Fills or strokes a path that is not a colour path being filled, in a colour that shows.</summary>
    internal abstract void DrawPath(VectorPath path, Point origin, float scale, Color color, in StrokeStyle stroke, float mirrorAxis, bool snap);

    /// <summary>Paints a colour path with its own paints, at <paramref name="alpha"/>.</summary>
    internal abstract void DrawColorPath(VectorPath path, ColorPath colors, Point origin, float scale, float alpha, float mirrorAxis, bool snap);

    /// <summary>Draws a recording where <paramref name="transform"/>, which can be undone, maps it.</summary>
    internal abstract void DrawRecording(PaintRecording recording, in AffineTransform transform);

    /// <summary>Places a native text field in the paint order; a target that shows none does nothing.</summary>
    internal virtual void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds)
    {
    }

    // ---- Clips and layers ----

    /// <summary>Confines what follows to a rounded rectangle.</summary>
    /// <returns><see langword="false"/> if nothing was pushed because nothing inside it could be seen.</returns>
    internal abstract bool PushClip(Rect bounds, CornerRadii cornerRadii);

    /// <summary>Confines what follows to a path that is not empty.</summary>
    /// <returns><see langword="false"/> if nothing was pushed because nothing inside it could be seen.</returns>
    internal abstract bool PushClipPath(VectorPath path, Point origin, float scale, float mirrorAxis, bool snap);

    /// <inheritdoc cref="PushClipPath(VectorPath, Point, float, float, bool)"/>
    internal abstract bool PushClipPath(PathBuilder path, Point origin, float scale, bool snap);

    /// <summary>A clip that confines to nothing was asked for and not pushed: what the caller skips is missing from this frame. Returns false.</summary>
    internal abstract bool MarkClipVanished();

    /// <summary>Ends the innermost clip.</summary>
    internal abstract void PopClip();

    /// <summary>Starts a layer composited at an opacity.</summary>
    internal abstract void PushLayer(float opacity);

    /// <summary>Starts a layer confined to a rounded rectangle and composited at an opacity.</summary>
    internal abstract void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity);

    /// <summary>Starts a layer blended with what is behind it by a mode other than <see cref="BlendMode.Normal"/>.</summary>
    internal abstract void PushBlendLayer(Rect bounds, CornerRadii cornerRadii, BlendMode mode, float opacity);

    /// <summary>Starts a layer composited with what is behind it by an operator.</summary>
    internal abstract void PushOperatorLayer(Rect bounds, CornerRadii cornerRadii, LayerOperator op, float opacity);

    /// <summary>Starts a layer that runs a chain of effect passes.</summary>
    internal abstract void PushEffectLayer(Rect bounds, CornerRadii cornerRadii, ReadOnlySpan<EffectPass> passes,
        ReadOnlySpan<Vector4> parameters, float opacity);

    /// <summary>Ends the innermost layer.</summary>
    internal abstract void PopLayer();
}
