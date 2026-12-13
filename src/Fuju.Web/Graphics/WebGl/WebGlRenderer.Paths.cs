using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using static Fuju.Web.Graphics.WebGl.Gl;

namespace Fuju.Web.Graphics.WebGl;

/// <summary>
/// The passes of a frame's paths (see "Paths" in <c>fuju_common.wgsl</c>), before anything else is drawn, inside the
/// rectangles <see cref="PathCoverageLayout"/> gave the paths, once per layer of the array textures the path batches
/// read: every piece of every path filled with one colour, and every silhouette of a shadow, into a framebuffer of a 4x
/// multisampled R8 renderbuffer and a 4x multisampled depth-stencil renderbuffer, resolved into the R8 coverage texture
/// with <c>blitFramebuffer</c>; the silhouettes blurred along their rows straight into a layer of the R8 blur texture;
/// and the pictures of the colour paths into a framebuffer of a 4x multisampled RGBA8 renderbuffer and the same
/// depth-stencil renderbuffer, resolved into the RGBA8 colour texture with <c>blitFramebuffer</c>. The draws of the blur
/// and colour passes read their <see cref="PathPaintUniforms"/> from one uniform buffer the frame uploads once, a slot
/// per draw, bound with <c>bindBufferRange</c>.
/// </summary>
/// <remarks>
/// GL counts a target's rows from the bottom. The path passes draw with a negative viewport height and its origin at the
/// bottom, so that texel row y of the layout is stored as row y, as in WebGPU: the scissor rectangles are the layout's,
/// <c>gl_FragCoord</c> in the blur and paint fragments is the texel the layout names, and <c>path_fragment</c> fetches
/// the texel the layout names. The positions of a pixel's four samples are the implementation's.
/// </remarks>
internal sealed unsafe partial class WebGlRenderer
{
    private const uint UnitPaths = 9;      // the paths' instance texture (group 0, binding 8)
    private const uint UnitCoverage = 10;  // the coverage array texture (group 1, binding 6)
    private const uint UnitPathBlur = 11;  // the blur array texture (group 1, binding 8)
    private const uint UnitPathColor = 12; // the colour array texture (group 1, binding 9)

    private readonly PathCoverageLayout _pathLayout = new();
    private byte[] _pathCopy = [];
    private byte[] _pathPaintStaging = [];
    private Program _pathProgram;
    private Program _pathStencilProgram;
    private Program _pathCoverProgram;
    private Program _pathBlurProgram;
    private Program _pathPaintProgram;
    private InstanceTexture _paths;
    private uint _pathVertexArray;
    private uint _pathVertexBuffer;
    private int _pathVertexCapacity;
    private uint _pathPaintBuffer;
    private int _pathPaintCapacity;
    private int _pathPaintSlot;
    private uint _pathFramebuffer;
    private uint _pathColorFramebuffer;
    private uint _pathResolveFramebuffer;
    private uint _pathSamples;
    private uint _pathColorSamples;
    private uint _pathStencil;
    private uint _pathCoverage;
    private uint _pathDummyCoverage;
    private uint _pathBlur;
    private uint _pathColor;
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;
    private int _pathBlurLayers;
    private int _pathColorLayers;

    private void CreatePathObjects()
    {
        _pathProgram = Link(Shaders.PathVertexGlsl, Shaders.PathFragmentGlsl, scene: true);
        _pathStencilProgram = Link(Shaders.PathCoverageVertexGlsl, Shaders.PathStencilFragmentGlsl, scene: false);
        _pathCoverProgram = Link(Shaders.PathCoverVertexGlsl, Shaders.PathCoverFragmentGlsl, scene: false);
        _pathBlurProgram = Link(Shaders.PathCoverVertexGlsl, Shaders.PathBlurFragmentGlsl, scene: true);
        _pathPaintProgram = Link(Shaders.PathCoverVertexGlsl, Shaders.PathPaintFragmentGlsl, scene: true);
        _paths = CreateInstanceTexture(UnitPaths, 1);

        // The triangles' points: attribute 0, two floats each.
        uint vertexArray, buffer;
        glGenVertexArrays(1, &vertexArray);
        glGenBuffers(1, &buffer);
        _pathVertexArray = vertexArray;
        _pathVertexBuffer = buffer;
        glBindVertexArray(vertexArray);
        glBindBuffer(ARRAY_BUFFER, buffer);
        glEnableVertexAttribArray(0);
        glVertexAttribPointer(0, 2, FLOAT, 0, Shaders.PathVertexStride, null);
        glBindVertexArray(0);
        glBindBuffer(ARRAY_BUFFER, 0);
        _pathVertexCapacity = 0;

        // The paint uniforms: a slot per draw, each at an offset bindBufferRange accepts.
        glGenBuffers(1, &buffer);
        _pathPaintBuffer = buffer;
        _pathPaintCapacity = 0;
        int alignment;
        glGetIntegerv(UNIFORM_BUFFER_OFFSET_ALIGNMENT, &alignment);
        alignment = Math.Max(alignment, 1);
        _pathPaintSlot = (sizeof(PathPaintUniforms) + alignment - 1) / alignment * alignment;

        uint framebuffer;
        glGenFramebuffers(1, &framebuffer);
        _pathFramebuffer = framebuffer;
        glGenFramebuffers(1, &framebuffer);
        _pathColorFramebuffer = framebuffer;
        glGenFramebuffers(1, &framebuffer);
        _pathResolveFramebuffer = framebuffer;
        _pathDummyCoverage = CreateArrayTexture(UnitCoverage, R8, 1, 1, 1);
    }

    /// <summary>
    /// Lays out the scene's paths and uploads the renderer's copy of them, with each path's coverage layer and offset
    /// written in (<see cref="PathCoverageLayout.WriteOffsets"/>).
    /// </summary>
    private void UploadPaths(Scene scene, PixelSize size)
    {
        ReadOnlySpan<byte> paths = MemoryMarshal.AsBytes(scene.PathFills);
        if (paths.IsEmpty && scene.LayerMasks.IsEmpty)
        {
            Upload(ref _paths, UnitPaths, paths, 0);
            return;
        }

        _pathLayout.Build(scene, size, _maxTextureSize);
        if (paths.IsEmpty)
        {
            Upload(ref _paths, UnitPaths, paths, 0);
            return;
        }
        if (_pathCopy.Length < paths.Length)
            _pathCopy = new byte[(int)BitOperations.RoundUpToPowerOf2((uint)paths.Length)];
        Span<byte> copy = _pathCopy.AsSpan(0, paths.Length);
        paths.CopyTo(copy);
        _pathLayout.WriteOffsets(copy);
        Upload(ref _paths, UnitPaths, copy, scene.PathFills.Length * Shaders.PathTexels);
    }

    /// <summary>
    /// Draws the passes of the paths <see cref="UploadPaths"/> laid out: the coverage passes, then the blur passes, then
    /// the colour passes, layer by layer, and leaves the GL state as the scene's passes expect it: no stencil or scissor
    /// test, every colour channel written, blending off, the scene's vertex array bound. The coverage and colour
    /// textures exist afterwards even when no path is drawn.
    /// </summary>
    private void DrawPaths(Scene scene)
    {
        PathCoverageLayout paths = _pathLayout;
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount, paths.ColorLayerCount, paths.BlurLayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        ReadOnlySpan<PathBlurDraw> blurDraws = paths.BlurDraws;
        ReadOnlySpan<PathColorDraw> colorDraws = paths.ColorDraws;
        if (draws.IsEmpty && colorDraws.IsEmpty)
            return;

        ReadOnlySpan<byte> vertices = MemoryMarshal.AsBytes(paths.Vertices);
        glBindBuffer(ARRAY_BUFFER, _pathVertexBuffer);
        if (_pathVertexCapacity < vertices.Length)
        {
            _pathVertexCapacity = (int)Math.Max(4096, BitOperations.RoundUpToPowerOf2((uint)vertices.Length));
            glBufferData(ARRAY_BUFFER, _pathVertexCapacity, null, DYNAMIC_DRAW);
        }
        fixed (byte* data = vertices)
            glBufferSubData(ARRAY_BUFFER, 0, vertices.Length, data);
        glBindBuffer(ARRAY_BUFFER, 0);
        UploadPathPaints(paths.Uniforms);

        // Points in texels of the target, rows counted from the bottom (see the class remarks).
        Shaders.Uniforms uniforms = new()
        {
            ViewportWidth = _pathTargetWidth,
            ViewportHeight = -_pathTargetHeight,
            ClipCount = (uint)scene.Clips.Length,
            OriginY = _pathTargetHeight,
        };
        glBindBuffer(UNIFORM_BUFFER, _uniformBuffer);
        glBufferSubData(UNIFORM_BUFFER, 0, sizeof(Shaders.Uniforms), &uniforms);

        // The blur and paint fragments read the coverage and blur textures on their units; without a blur texture, a
        // paint reads nothing, but its unit holds a texture of the type it declares.
        glActiveTexture(TEXTURE0 + UnitCoverage);
        glBindTexture(TEXTURE_2D_ARRAY, _pathCoverage);
        glActiveTexture(TEXTURE0 + UnitPathBlur);
        glBindTexture(TEXTURE_2D_ARRAY, _pathBlur != 0 ? _pathBlur : _pathCoverage);

        glBindVertexArray(_pathVertexArray);
        glViewport(0, 0, _pathTargetWidth, _pathTargetHeight);
        glClearColor(0, 0, 0, 0);
        glClearStencil(0);
        glBlendFunc(CONSTANT_COLOR, ONE_MINUS_CONSTANT_COLOR);
        for (int first = 0, end; first < draws.Length; first = end)
        {
            int layer = draws[first].Layer;
            for (end = first; end < draws.Length && draws[end].Layer == layer; end++)
            {
            }

            DrawPathLayer(draws[first..end], layer, paths.Height);
        }

        for (int first = 0, end; first < blurDraws.Length; first = end)
        {
            int layer = blurDraws[first].Layer;
            for (end = first; end < blurDraws.Length && blurDraws[end].Layer == layer; end++)
            {
            }

            DrawBlurLayer(blurDraws[first..end], layer);
        }

        glBlendFunc(ONE, ONE_MINUS_SRC_ALPHA);
        for (int first = 0, end; first < colorDraws.Length; first = end)
        {
            int layer = colorDraws[first].Layer;
            for (end = first; end < colorDraws.Length && colorDraws[end].Layer == layer; end++)
            {
            }

            DrawColorLayer(colorDraws[first..end], layer, paths.Height);
        }

        glBindVertexArray(_vertexArray);
        glBindFramebuffer(FRAMEBUFFER, 0);
    }

    /// <summary>Uploads the paint uniforms of a frame's blur and colour passes, the one of index i into slot i.</summary>
    private void UploadPathPaints(ReadOnlySpan<PathPaintUniforms> paints)
    {
        if (paints.IsEmpty)
            return;
        int size = paints.Length * _pathPaintSlot;
        if (_pathPaintStaging.Length < size)
            _pathPaintStaging = new byte[(int)BitOperations.RoundUpToPowerOf2((uint)size)];
        for (int i = 0; i < paints.Length; i++)
            MemoryMarshal.Write(_pathPaintStaging.AsSpan(i * _pathPaintSlot), in paints[i]);
        glBindBuffer(UNIFORM_BUFFER, _pathPaintBuffer);
        if (_pathPaintCapacity < size)
        {
            _pathPaintCapacity = _pathPaintStaging.Length;
            glBufferData(UNIFORM_BUFFER, _pathPaintCapacity, null, DYNAMIC_DRAW);
        }
        fixed (byte* data = _pathPaintStaging)
            glBufferSubData(UNIFORM_BUFFER, 0, size, data);
    }

    /// <summary>Binds slot <paramref name="index"/> of the paint uniforms to the block the blur and paint fragments read.</summary>
    private void BindPathPaint(int index) =>
        glBindBufferRange(UNIFORM_BUFFER, BlockPathPaint, _pathPaintBuffer, (nint)index * _pathPaintSlot, sizeof(PathPaintUniforms));

    private void DrawPathLayer(ReadOnlySpan<PathCoverageDraw> draws, int layer, int rows)
    {
        glBindFramebuffer(FRAMEBUFFER, _pathFramebuffer);
        glClear(COLOR_BUFFER_BIT | STENCIL_BUFFER_BIT);
        glEnable(STENCIL_TEST);
        glEnable(SCISSOR_TEST);
        for (int i = 0; i < draws.Length; i++)
        {
            PathCoverageDraw draw = draws[i];
            var r = draw.Scissor;
            glScissor(r.X, r.Y, r.Width, r.Height);

            // The triangles into the stencil, no colour written.
            FillPathStencil(draw.VertexStart, draw.VertexCount, draw.EvenOdd);

            // The piece's alpha (the blend constant) over what the pieces before it wrote, where the stencil is not
            // zero, zeroing it there.
            glUseProgram(_pathCoverProgram.Handle);
            glColorMask(1, 1, 1, 1);
            glEnable(BLEND);
            glBlendColor(draw.Alpha, draw.Alpha, draw.Alpha, draw.Alpha);
            glStencilFunc(NOTEQUAL, 0, 0xFF);
            glStencilOp(KEEP, KEEP, ZERO);
            glDrawArrays(TRIANGLE_STRIP, 0, 4);
        }

        ResolvePathLayer(_pathFramebuffer, _pathCoverage, layer, rows);
    }

    /// <summary>The blur pass of a layer: each silhouette blurred along its rows straight into the layer of the blur texture.</summary>
    private void DrawBlurLayer(ReadOnlySpan<PathBlurDraw> draws, int layer)
    {
        glBindFramebuffer(FRAMEBUFFER, _pathResolveFramebuffer);
        glFramebufferTextureLayer(FRAMEBUFFER, COLOR_ATTACHMENT0, _pathBlur, 0, layer);
        glClear(COLOR_BUFFER_BIT);
        glDisable(BLEND);
        glEnable(SCISSOR_TEST);
        glUseProgram(_pathBlurProgram.Handle);
        foreach (PathBlurDraw draw in draws)
        {
            var r = draw.Scissor;
            glScissor(r.X, r.Y, r.Width, r.Height);
            BindPathPaint(draw.Uniforms);
            glDrawArrays(TRIANGLE_STRIP, 0, 4);
        }

        glDisable(SCISSOR_TEST);
    }

    /// <summary>The colour pass of a layer: each colour path's pieces and paints, resolved into the layer of the colour texture.</summary>
    private void DrawColorLayer(ReadOnlySpan<PathColorDraw> draws, int layer, int rows)
    {
        glBindFramebuffer(FRAMEBUFFER, _pathColorFramebuffer);
        glClear(COLOR_BUFFER_BIT | STENCIL_BUFFER_BIT);
        glEnable(STENCIL_TEST);
        glEnable(SCISSOR_TEST);
        uint boundImage = 0;
        foreach (PathColorDraw draw in draws)
        {
            var r = draw.Scissor;
            glScissor(r.X, r.Y, r.Width, r.Height);
            switch (draw.Kind)
            {
                case PathColorDrawKind.Stencil:
                    FillPathStencil(draw.VertexStart, draw.VertexCount, draw.EvenOdd);
                    continue;

                case PathColorDrawKind.ResetStencil:
                    // The cover quad with no colour written: the stencil zeroed where it is not zero.
                    glUseProgram(_pathCoverProgram.Handle);
                    glColorMask(0, 0, 0, 0);
                    glDisable(BLEND);
                    glStencilFunc(NOTEQUAL, 0, 0xFF);
                    glStencilOp(KEEP, KEEP, ZERO);
                    break;

                default:
                {
                    // A paint where the stencil is not zero, zeroing it there or keeping it; a shadow everywhere.
                    bool shadow = draw.Kind == PathColorDrawKind.Shadow;
                    glUseProgram(_pathPaintProgram.Handle);
                    glColorMask(1, 1, 1, 1);
                    glEnable(BLEND);
                    glStencilFunc(shadow ? ALWAYS : NOTEQUAL, 0, 0xFF);
                    glStencilOp(KEEP, KEEP, !shadow && draw.ZeroStencil ? ZERO : KEEP);
                    BindPathPaint(draw.Uniforms);
                    if (!shadow && _pathLayout.Uniforms[draw.Uniforms].Kind == (uint)PathPaintKind.Image)
                    {
                        // The picture's texture, or a transparent texel where there is none.
                        uint texture = draw.Texture.Value;
                        uint image = _textures.IsLive(texture) && _glTextures[texture] != 0 ? _glTextures[texture] : _transparent;
                        if (image != boundImage)
                        {
                            glActiveTexture(TEXTURE0 + UnitImage);
                            glBindTexture(TEXTURE_2D, image);
                            boundImage = image;
                        }
                    }

                    break;
                }
            }

            glDrawArrays(TRIANGLE_STRIP, 0, 4);
        }

        glColorMask(1, 1, 1, 1);
        ResolvePathLayer(_pathColorFramebuffer, _pathColor, layer, rows);
    }

    /// <summary>Fills a piece's triangles into the stencil by the even-odd or the non-zero rule, writing no colour.</summary>
    private void FillPathStencil(int vertexStart, int vertexCount, bool evenOdd)
    {
        glUseProgram(_pathStencilProgram.Handle);
        glColorMask(0, 0, 0, 0);
        glDisable(BLEND);
        glStencilFunc(ALWAYS, 0, 0xFF);
        if (evenOdd)
        {
            glStencilOp(KEEP, KEEP, INVERT);
        }
        else
        {
            glStencilOpSeparate(FRONT, KEEP, KEEP, INCR_WRAP);
            glStencilOpSeparate(BACK, KEEP, KEEP, DECR_WRAP);
        }
        glDrawArrays(TRIANGLES, vertexStart, vertexCount);
    }

    /// <summary>
    /// Resolves the multisampled framebuffer of a pass into a layer of an array texture, its first <paramref name="rows"/>
    /// rows, and turns off the tests and blending the pass used.
    /// </summary>
    private void ResolvePathLayer(uint framebuffer, uint texture, int layer, int rows)
    {
        // The scissor test applies to blits too.
        glDisable(SCISSOR_TEST);
        glDisable(STENCIL_TEST);
        glDisable(BLEND);
        glBindFramebuffer(READ_FRAMEBUFFER, framebuffer);
        glBindFramebuffer(DRAW_FRAMEBUFFER, _pathResolveFramebuffer);
        glFramebufferTextureLayer(DRAW_FRAMEBUFFER, COLOR_ATTACHMENT0, texture, 0, layer);
        glBlitFramebuffer(0, 0, _pathTargetWidth, rows, 0, 0, _pathTargetWidth, rows, COLOR_BUFFER_BIT, NEAREST);
        glBindFramebuffer(READ_FRAMEBUFFER, 0);
        glBindFramebuffer(DRAW_FRAMEBUFFER, 0);
    }

    /// <summary>
    /// The coverage array texture, at least <paramref name="width"/> by <paramref name="height"/> texels by
    /// <paramref name="layers"/> layers, and the multisampled renderbuffers each layer is resolved from; the colour and
    /// blur array textures of the same size with the layers they need, and the multisampled renderbuffer the colour
    /// texture is resolved from: grown by powers of two, never shrunk. Without colour paths the colour texture is a
    /// single texel, which the path batches still read.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers, int colorLayers, int blurLayers)
    {
        int h = 64;
        while (h < height && h < _maxTextureSize)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (_pathCoverage == 0 || _pathTargetWidth < width || _pathTargetHeight < h || _pathTargetLayers < l)
        {
            width = Math.Max(width, _pathTargetWidth);
            h = Math.Max(h, _pathTargetHeight);
            l = Math.Max(l, _pathTargetLayers);
            DeletePathTargets();
            _pathCoverage = CreateArrayTexture(UnitCoverage, R8, width, h, l);
            _pathSamples = CreateRenderbuffer(R8, width, h);
            _pathStencil = CreateRenderbuffer(DEPTH24_STENCIL8, width, h);
            AttachPathTarget(_pathFramebuffer, _pathSamples, "coverage");
            _pathTargetWidth = width;
            _pathTargetHeight = h;
            _pathTargetLayers = l;
        }

        if (colorLayers > _pathColorLayers || _pathColor == 0)
        {
            DeleteTexture(ref _pathColor);
            DeleteRenderbuffer(ref _pathColorSamples);
            _pathColorLayers = 0;
            if (colorLayers > 0)
            {
                int cl = 1;
                while (cl < colorLayers)
                    cl *= 2;
                _pathColor = CreateArrayTexture(UnitPathColor, RGBA8, _pathTargetWidth, _pathTargetHeight, cl);
                _pathColorSamples = CreateRenderbuffer(RGBA8, _pathTargetWidth, _pathTargetHeight);
                AttachPathTarget(_pathColorFramebuffer, _pathColorSamples, "colour");
                _pathColorLayers = cl;
            }
            else
            {
                _pathColor = CreateArrayTexture(UnitPathColor, RGBA8, 1, 1, 1);
            }
        }

        if (blurLayers > _pathBlurLayers)
        {
            DeleteTexture(ref _pathBlur);
            int bl = 1;
            while (bl < blurLayers)
                bl *= 2;
            _pathBlur = CreateArrayTexture(UnitPathBlur, R8, _pathTargetWidth, _pathTargetHeight, bl);
            _pathBlurLayers = bl;
        }
    }

    /// <summary>An array texture of one level, read texel for texel, left bound to <paramref name="unit"/>.</summary>
    private static uint CreateArrayTexture(uint unit, uint format, int width, int height, int layers)
    {
        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + unit);
        glBindTexture(TEXTURE_2D_ARRAY, texture);
        glTexStorage3D(TEXTURE_2D_ARRAY, 1, format, width, height, layers);
        glTexParameteri(TEXTURE_2D_ARRAY, TEXTURE_MIN_FILTER, (int)NEAREST);
        glTexParameteri(TEXTURE_2D_ARRAY, TEXTURE_MAG_FILTER, (int)NEAREST);
        return texture;
    }

    /// <summary>A renderbuffer with the paths' samples per pixel.</summary>
    private static uint CreateRenderbuffer(uint format, int width, int height)
    {
        uint renderbuffer;
        glGenRenderbuffers(1, &renderbuffer);
        glBindRenderbuffer(RENDERBUFFER, renderbuffer);
        glRenderbufferStorageMultisample(RENDERBUFFER, Shaders.PathSampleCount, format, width, height);
        glBindRenderbuffer(RENDERBUFFER, 0);
        return renderbuffer;
    }

    /// <summary>Attaches a multisampled colour renderbuffer and the paths' depth-stencil renderbuffer to a framebuffer.</summary>
    private void AttachPathTarget(uint framebuffer, uint samples, string pass)
    {
        glBindFramebuffer(FRAMEBUFFER, framebuffer);
        glFramebufferRenderbuffer(FRAMEBUFFER, COLOR_ATTACHMENT0, RENDERBUFFER, samples);
        glFramebufferRenderbuffer(FRAMEBUFFER, DEPTH_STENCIL_ATTACHMENT, RENDERBUFFER, _pathStencil);
        if (glCheckFramebufferStatus(FRAMEBUFFER) != FRAMEBUFFER_COMPLETE)
            throw new InvalidOperationException("The WebGL 2 path " + pass + " framebuffer is incomplete.");
        glBindFramebuffer(FRAMEBUFFER, 0);
    }

    private void DeletePathTargets()
    {
        DeleteTexture(ref _pathCoverage);
        DeleteTexture(ref _pathBlur);
        DeleteTexture(ref _pathColor);
        DeleteRenderbuffer(ref _pathSamples);
        DeleteRenderbuffer(ref _pathColorSamples);
        DeleteRenderbuffer(ref _pathStencil);
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = _pathBlurLayers = _pathColorLayers = 0;
    }

    /// <summary>Deletes every object of the paths.</summary>
    private void DeletePathObjects()
    {
        DeletePathTargets();
        DeleteTexture(ref _pathDummyCoverage);
        DeleteTexture(ref _paths.Handle);
        DeleteFramebuffer(ref _pathFramebuffer);
        DeleteFramebuffer(ref _pathColorFramebuffer);
        DeleteFramebuffer(ref _pathResolveFramebuffer);
        DeleteBuffer(ref _pathVertexBuffer);
        DeleteBuffer(ref _pathPaintBuffer);
        uint vertexArray = _pathVertexArray;
        glDeleteVertexArrays(1, &vertexArray);
        _pathVertexArray = 0;
        glDeleteProgram(_pathProgram.Handle);
        glDeleteProgram(_pathStencilProgram.Handle);
        glDeleteProgram(_pathCoverProgram.Handle);
        glDeleteProgram(_pathBlurProgram.Handle);
        glDeleteProgram(_pathPaintProgram.Handle);
    }

    /// <summary>Forgets every object of the paths after a context loss.</summary>
    private void ForgetPathObjects()
    {
        _pathProgram = _pathStencilProgram = _pathCoverProgram = _pathBlurProgram = _pathPaintProgram = default;
        _paths = default;
        _pathVertexArray = _pathVertexBuffer = _pathPaintBuffer = 0;
        _pathFramebuffer = _pathColorFramebuffer = _pathResolveFramebuffer = 0;
        _pathSamples = _pathColorSamples = _pathStencil = _pathCoverage = _pathDummyCoverage = _pathBlur = _pathColor = 0;
        _pathVertexCapacity = _pathPaintCapacity = 0;
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = _pathBlurLayers = _pathColorLayers = 0;
    }

    private static void DeleteRenderbuffer(ref uint handle)
    {
        if (handle == 0)
            return;
        uint renderbuffer = handle;
        glDeleteRenderbuffers(1, &renderbuffer);
        handle = 0;
    }
}
