namespace Fuju.Graphics;

public sealed partial class PaintContext
{
    /// <summary>
    /// Draws a recording where <paramref name="transform"/> maps it: a point <c>p</c> of the recording's coordinates is
    /// drawn where the transform maps it from the current node's logical coordinates, as if the delegate had been run
    /// under <see cref="PushTransform(in AffineTransform)"/>. Scene contexts copy what the recording kept instead of running
    /// it (see <see cref="PaintRecording"/>).
    /// </summary>
    /// <param name="recording">The recording.</param>
    /// <param name="transform">The map from the recording's coordinates to the current node's.</param>
    /// <param name="opacity">From 0 to 1; below 1 the recording is drawn through a layer of that opacity.</param>
    public void DrawRecording(PaintRecording recording, in AffineTransform transform, float opacity = 1)
    {
        ArgumentNullException.ThrowIfNull(recording);
        if (!transform.IsInvertible || !(opacity > 0))
            return;
        opacity = MathF.Min(opacity, 1);
        if (!SceneRendering.IsSupported && _sink is null)
            return;
        bool layer = opacity < 1;
        if (layer)
            PushLayer(opacity);
        if (_sink is not null)
        {
            TransformState saved = PushTransform(in transform);
            recording.Paint(this);
            PopTransform(in saved);
        }
        else
        {
            DrawRecordedScene(recording, in transform);
        }

        if (layer)
            PopLayer();
    }

    /// <summary>The largest factor over the device scale a recording is recorded at.</summary>
    private const float MaxRecordingOctave = 16; // Ours: bounds the glyph and path sizes a zoomed recording rasterises.

    private void DrawRecordedScene(PaintRecording recording, in AffineTransform transform)
    {
        float s = Scale * _k;

        // Recorded at the device scale times the transform's scale rounded up to a power of two (at most 16), so that
        // zooming in records it again once per octave instead of magnifying it, and zooming far out once per two.
        float sigma = MathF.Sqrt(MathF.Abs((transform.M11 * transform.M22) - (transform.M12 * transform.M21)));
        float octave = sigma <= 1 ? 1 : MathF.Min(MaxRecordingOctave, MathF.Pow(2, MathF.Ceiling(MathF.Log2(sigma) - 0.001f)));
        float wanted = s * octave;
        if (!IsRecorded(recording) || recording.Scale < wanted * 0.999f || recording.Scale > wanted * 4.001f)
            Record(recording, wanted);
        Scene source = recording.Scene!;
        int count = source.OpCount;
        if (count == 0)
            return;

        // The recording's coordinates are device pixels from its own origin; here they sit at the node's whole-pixel origin
        // (Replay moves them by it) and are mapped about the node's origin O: R(y) = O + L (y - O) + shift (TransformRecord).
        float f = s / recording.Scale;
        float m11 = transform.M11 * f, m12 = transform.M12 * f, m21 = transform.M21 * f, m22 = transform.M22 * f;
        var record = new TransformRecord
        {
            M11 = m11, M12 = m12, M21 = m21, M22 = m22,
            Ix = _ix, Fx = _fx, Iy = _iy, Fy = _fy,
            ShiftX = (s * transform.OffsetX) + (m11 * _fx) + (m21 * _fy),
            ShiftY = (s * transform.OffsetY) + (m12 * _fx) + (m22 * _fy),
        };
        bool mapped = !record.Relative.IsIdentity;
        if (mapped)
            PushReplayedTransform(record);
        _scene.BeginSpace(replayed: true);
        Replay(source, 0, count, _ix, _iy);
        _scene.EndSpace();
        if (mapped)
            PopReplayedTransform();
    }

    private bool IsRecorded(PaintRecording r) =>
        r.Count >= 0 && r.Scene is not null && ReferenceEquals(r.Atlas, _atlas) && ReferenceEquals(r.Images, _images) &&
        (_atlas is null || r.AtlasEpoch == _atlas.Epoch) && (_images is null || r.ImageEpoch == _images.Epoch);

    /// <summary>Runs a recording's delegate into the recording's own scene, at device scale <paramref name="s"/>.</summary>
    private void Record(PaintRecording r, float s)
    {
        Scene scene = r.Scene ??= new Scene();
        r.Count = -1;
        scene.Clear();

        Scene outer = _scene;
        Scene? previous = _previous;
        ClipState clip = _clip;
        int clipDepth = _clipDepth, layerDepth = _layerDepth, transformDepth = _transformDepth, incomplete = _incomplete;
        DrawTransform transform = _transform;
        float x = _x, y = _y, k = _k, ix = _ix, fx = _fx, iy = _iy, fy = _fy;
        bool subpixel = _subpixel, patching = _patching;
        int missingGlyphs = _missingGlyphCount;
        float scale = Scale;

        _scene = scene;
        _previous = null;
        _clip = new ClipState { Bounds = Unbounded, Index = 0 };
        _layerDepth = 0;
        _transform = DrawTransform.Identity;
        _transformDepth = 0;
        _x = _y = _ix = _fx = _iy = _fy = 0;
        _k = s / Scale;
        _subpixel = false;
        _patching = false;
        StateChanged();
        try
        {
            scene.BeginSpace(replayed: false);
            r.Paint(this);
            if (_clipDepth != clipDepth || _layerDepth != 0)
                throw new InvalidOperationException("A recording's paint calls must close the clips and layers they open.");
            scene.EndSpace();
            scene.Finish();
        }
        finally
        {
            _scene = outer;
            _previous = previous;
            _clip = clip;
            _clipDepth = clipDepth;
            _layerDepth = layerDepth;
            _transform = transform;
            _transformDepth = transformDepth;
            _incomplete = incomplete;
            _x = x;
            _y = y;
            _k = k;
            _ix = ix;
            _fx = fx;
            _iy = iy;
            _fy = fy;
            _subpixel = subpixel;
            _patching = patching;
            Scale = scale;
            StateChanged();
        }

        r.Count = scene.OpCount;
        r.Scale = s;
        r.Atlas = _atlas;
        r.AtlasEpoch = _missingGlyphCount != missingGlyphs ? -1 : _atlas?.Epoch ?? 0; // Without a glyph that is still to come, made again when next drawn.
        r.Images = _images;
        r.ImageEpoch = _images?.Epoch ?? 0;
        r.Recordings++;
        _atlas?.Pins.Add(scene);
        _images?.Pins.Add(scene);
    }
}
