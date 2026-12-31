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
/// <b>Commands.</b> A command has one description, the one a sink receives (<see cref="PaintGlyphRun"/>,
/// <see cref="PaintPath"/> with <see cref="PaintBrush"/>, <see cref="PaintLayer"/>), relative to the current origin. Every
/// target draws the abstract ones. A richer one is a <c>Try</c> method, which a target that draws it better as a whole takes;
/// where it returns <see langword="false"/> the context makes the command of simpler ones, as the method says, and no target
/// does so itself: a target never calls the context back.
/// </para>
/// <para>
/// <b>Checked before.</b> The context has checked every argument and left out what shows nothing (a transparent
/// colour, an empty path) before it calls, so a target draws what it is given. Clips and layers a target is asked to
/// pop were pushed.
/// </para>
/// <para>
/// <b>Retention.</b> The tree walk enters each node (<see cref="EnterNode"/>), hands over its style's transform if it has
/// one (<see cref="TransformNode"/>), and says one of three things: keep it as it was
/// (<see cref="RetainNode"/>, which a target may refuse, and the node is then painted), paint it again though its own
/// paint did not change (<see cref="BeginNode"/> with <c>anew</c> false), or paint it again. What a target holds of a
/// node from frame to frame it keeps in the node's <see cref="PaintRecord"/>, which no one else reads. Then it leaves the
/// node (<see cref="LeaveNode"/>).
/// </para>
/// <para>
/// <b>Capabilities.</b> What only some targets do is asked, never assumed from the kind of target, and only where painting
/// must know before it paints: effect shaders (<see cref="Supports"/>), what costs work to find for a target that does not
/// read it (<see cref="ReadsText"/>, <see cref="ReadsAnew"/>), strokes across runs (<see cref="StrokesGlyphsAcrossRuns"/>) and
/// native text fields (<see cref="PlacesTextFields"/>). A command a target has nothing to draw with does nothing by default.
/// </para>
/// <para>
/// A frame is started on the target itself, with what that kind of target needs for one and the context its nodes paint
/// through.
/// </para>
/// </remarks>
internal abstract class PaintTarget
{
    // The origin in logical window coordinates, and the clips and layers open: kept the same way by every target.
    private protected float _x;
    private protected float _y;
    private protected int _clipDepth;
    private protected int _layerDepth;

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

    /// <summary>The number of nodes whose paint code ran in the last frame.</summary>
    internal int PaintedNodes { get; private protected set; }

    /// <summary>The number of nodes kept from the frame before in the last frame (descendants of those not counted).</summary>
    internal int ReplayedNodes { get; private protected set; }

    // ---- Capabilities ----

    /// <summary>Whether a layer can run <paramref name="shader"/>; when not, callers fall back or leave it out.</summary>
    internal abstract bool Supports(EffectShader shader);

    /// <summary>
    /// Whether the target draws the text glyph runs stand for, so that runs come with their source characters. Finding those
    /// can cost a copy of the paragraph (<see cref="TextSource.ParagraphText"/>), which others are spared.
    /// </summary>
    internal virtual bool ReadsText => false;

    /// <summary>
    /// Whether <see cref="BeginNode"/> reads <c>anew</c>, so that layout marks the nodes around one laid out again; the walk
    /// up is spared where it does not.
    /// </summary>
    internal bool ReadsAnew { get; private protected init; }

    /// <summary>Whether native text fields are placed in the paint order (<see cref="PlaceTextField"/>).</summary>
    internal virtual bool PlacesTextFields => false;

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
    /// Moves the origin into a node at <paramref name="position"/> in its parent, returning what <see cref="LeaveNode"/>
    /// goes back to. Called before anything else touches the node's record.
    /// </summary>
    internal abstract NodeEntry EnterNode(Node node, Point position);

    /// <summary>
    /// Applies the transform of the style of the node just entered to the whole of the node, before it is retained or begun;
    /// it ends with the node. A node retained keeps the transform it was painted with where the target holds it as part of
    /// the node.
    /// </summary>
    internal abstract void TransformNode(ref NodeEntry entry, in TransformPair transform);

    /// <summary>
    /// Keeps the node entered, in which nothing changed, as the target holds it from the last frame, where it is now.
    /// </summary>
    /// <returns>Whether it was kept; if not, the node is painted, starting with <see cref="BeginNode"/>.</returns>
    internal abstract bool RetainNode(Node node);

    /// <summary>Starts painting the node entered afresh.</summary>
    /// <param name="node">The node.</param>
    /// <param name="anew">
    /// Whether the node's own paint may differ from its last painting; <see langword="false"/> when it is painted only
    /// because something inside it changed (see <see cref="IPaintSink.BeginNode"/>).
    /// </param>
    internal abstract void BeginNode(Node node, bool anew);

    /// <summary>Ends the innermost node started by <see cref="BeginNode"/>.</summary>
    internal abstract void EndNode();

    /// <summary>Leaves the node <see cref="EnterNode"/> moved into: the state it found comes back exactly.</summary>
    internal abstract void LeaveNode(in NodeEntry entry);

    // ---- The origin and transforms ----

    /// <summary>Moves the origin by an amount in logical pixels.</summary>
    internal abstract void Translate(float dx, float dy);

    /// <summary>
    /// Applies a transform to what follows, painted at one value and shown at the same or another; see the overloads of
    /// <see cref="PaintContext.PushTransform(in AffineTransform, in AffineTransform)"/>.
    /// </summary>
    internal abstract TransformState PushTransform(in TransformPair transform);

    /// <summary>Goes back to the state <see cref="PushTransform"/> or <see cref="PushAlignedVerticalCenter"/> saved.</summary>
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

    /// <summary>
    /// Draws a border cut into the dashes of a style that is not solid, in a colour that shows. Not taken, it is a path that
    /// holds a contour for each dash, or the quad's border where the dashes are too fine to see.
    /// </summary>
    internal virtual bool TryDrawBorder(Rect bounds, Color color, Edges widths, CornerRadii cornerRadii, BorderStyle style) => false;

    /// <summary>Draws the shadow of a rounded box.</summary>
    internal abstract void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow);

    /// <summary>
    /// Draws a straight line that fills <paramref name="bounds"/>, or a wavy one along the top of it whose thickness is its height.
    /// </summary>
    internal abstract void DrawUnderline(Rect bounds, Color color, bool wavy);

    /// <summary>
    /// Draws a run of glyphs, of which there is at least one, in its colour, with a stroke along their outlines if the run has
    /// one, whose colour then shows. The colour may be transparent for a run with a stroke, which is then all there is to see.
    /// </summary>
    internal abstract void DrawGlyphs(in PaintGlyphRun run);

    /// <summary>
    /// Draws a run filled with its gradient (<see cref="PaintGlyphRun.HasBrush"/>), or, where the target can paint none, in its
    /// colour. Not taken, it is a layer of the glyphs with the gradient laid where they are.
    /// </summary>
    internal virtual bool TryDrawGradientGlyphs(in PaintGlyphRun run) => false;

    /// <summary>
    /// Draws glyphs that each have a transform of their own, of which there is one for every glyph. Not taken, it is
    /// <see cref="DrawGlyph"/> for each whose transform is finite.
    /// </summary>
    internal virtual bool TryDrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, ReadOnlySpan<AffineTransform> transforms, float fontSize, Color color) => false;

    /// <summary>Draws one glyph between a push and a pop of a transform of its own; its horizontal position is the transform's to give.</summary>
    internal void DrawGlyph(in ShapedGlyph glyph, in AffineTransform t, float fontSize, Color color)
    {
        var upright = new ShapedGlyph { Font = glyph.Font, Glyph = glyph.Glyph, Cluster = glyph.Cluster };
        var own = new AffineTransform(t.M11, t.M12, t.M21, t.M22,
            t.OffsetX + t.M21 * glyph.Y, t.OffsetY + t.M22 * glyph.Y);
        TransformState saved = PushTransform(TransformPair.Of(own, own));
        DrawGlyphs(new PaintGlyphRun(new ReadOnlySpan<ShapedGlyph>(in upright), default, fontSize, color));
        PopTransform(in saved);
    }

    /// <summary>Adds the outlines of a run's glyphs to the path <see cref="StrokeGlyphOutlines"/> strokes (see <see cref="StrokesGlyphsAcrossRuns"/>).</summary>
    internal virtual void AddGlyphOutlines(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize)
    {
    }

    /// <summary>Strokes the outlines added since the last call as one path, and empties it.</summary>
    internal virtual void StrokeGlyphOutlines(in TextStroke stroke, float opacity)
    {
    }

    /// <summary>Draws part of a bitmap scaled to a rectangle, multiplied by a tint that shows.</summary>
    internal abstract void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest);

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

    /// <summary>
    /// A stroke is about to be drawn: a target that strokes paths itself gets what it strokes with, which an application that
    /// only fills paths does not carry.
    /// </summary>
    internal virtual void EnsureStroker()
    {
    }

    /// <summary>
    /// Fills or strokes a path of one layer in one colour that shows: a solid brush of that colour and perhaps a stroke, with
    /// nothing else set.
    /// </summary>
    internal abstract void DrawPath(in PaintPath path, in PaintBrush brush);

    /// <summary>
    /// Fills or strokes what a builder holds with any other brush: a gradient, a picture, or a solid one with a blur. A command
    /// of its own, so that an application that paints with colours alone does not carry the rest.
    /// </summary>
    internal abstract void DrawPaintedPath(in PaintPath path, in PaintBrush brush);

    /// <summary>
    /// Fills a path of several layers (<see cref="PaintPath.Source"/>), each at its own alpha, with a solid brush. Not taken, it
    /// is a path for each layer, those without alpha included.
    /// </summary>
    internal virtual bool TryDrawLayers(in PaintPath path, in PaintBrush brush) => false;

    /// <summary>
    /// Paints a colour path (<see cref="PaintPath.Source"/>) with its own paints, at <paramref name="alpha"/>. Not taken, it is
    /// a path for each paint of each shape, without the shapes' shadows.
    /// </summary>
    internal virtual bool TryDrawColorPath(in PaintPath path, ColorPath colors, float alpha) => false;

    /// <summary>
    /// Draws a recording where <paramref name="transform"/>, which can be undone, maps it, from what the target keeps of it,
    /// recorded through <paramref name="context"/> when it keeps nothing that serves. Not taken, the recording's delegate paints
    /// under the transform.
    /// </summary>
    internal virtual bool TryDrawRecording(PaintContext context, PaintRecording recording, in AffineTransform transform) => false;

    /// <summary>Places a native text field in the paint order; a target that shows none does nothing.</summary>
    internal virtual void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds)
    {
    }

    // ---- Clips and layers ----

    /// <summary>Confines what follows to a rounded rectangle.</summary>
    /// <returns><see langword="false"/> if nothing was pushed because nothing inside it could be seen.</returns>
    internal abstract bool PushClip(Rect bounds, CornerRadii cornerRadii);

    /// <summary>Confines what follows to a path that is not empty, the union of its layers.</summary>
    /// <returns><see langword="false"/> if nothing was pushed because nothing inside it could be seen.</returns>
    internal abstract bool PushClip(in PaintPath path);

    /// <summary>A clip that confines to nothing was asked for and not pushed: what the caller skips is missing from this frame.</summary>
    internal virtual void NoteClipVanished()
    {
    }

    /// <summary>Ends the innermost clip.</summary>
    internal abstract void PopClip();

    /// <summary>
    /// Starts a layer: a plain one, or one that runs the passes it carries, which form a valid chain. A layer combined with
    /// what is behind it comes to <see cref="TryPushBlendLayer"/> or <see cref="TryPushOperatorLayer"/>.
    /// </summary>
    internal abstract void PushLayer(in PaintLayer layer);

    /// <summary>
    /// Starts a layer blended over what is behind it by its <see cref="PaintLayer.BlendMode"/>, any but
    /// <see cref="BlendMode.PlusLighter"/>. Not taken, because the target cannot combine it, it is a plain layer.
    /// </summary>
    internal virtual bool TryPushBlendLayer(in PaintLayer layer) => false;

    /// <summary>
    /// Starts a layer that replaces what is behind it by the two combined: by its <see cref="PaintLayer.Operator"/>, or, as
    /// the sum of the two, by <see cref="BlendMode.PlusLighter"/>. Not taken, it is a plain layer. It is a command of its own
    /// so that an application that uses only one of the two links only what that one needs.
    /// </summary>
    internal virtual bool TryPushOperatorLayer(in PaintLayer layer) => false;

    /// <summary>Ends the innermost layer.</summary>
    internal abstract void PopLayer();
}

/// <summary>What <see cref="PaintTarget.EnterNode"/> leaves with the tree walk for <see cref="PaintTarget.LeaveNode"/> to put back; only the target reads it.</summary>
internal struct NodeEntry
{
    /// <summary>The origin, scale, clip and transform around the node.</summary>
    public TransformState Outside;

    /// <summary>The scene target's number for the state around the node (<see cref="ScenePaintTarget"/>).</summary>
    public ulong Epoch;
}
