using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using static Fuju.Web.Graphics.WebGl.Gl;

namespace Fuju.Web.Graphics.WebGl;

/// <summary>
/// The coverage pass of a frame's paths (see "Paths" in <c>fuju_common.wgsl</c>): before anything else is drawn, every
/// piece of every path is filled into a framebuffer of a 4x multisampled R8 renderbuffer and a 4x multisampled
/// depth-stencil renderbuffer, inside the rectangle <see cref="PathCoverageLayout"/> gave the path, once per layer of
/// the R8 array texture the path batches read; each layer is resolved into its layer with <c>blitFramebuffer</c>.
/// </summary>
/// <remarks>
/// GL counts a target's rows from the bottom. The coverage pass draws with a negative viewport height and its origin
/// at the bottom, so that texel row y of the layout is stored as row y, as in WebGPU: the scissor rectangles are the
/// layout's, and <c>path_fragment</c> fetches the texel the layout names. The positions of a pixel's four samples are
/// the implementation's.
/// </remarks>
internal sealed unsafe partial class WebGlRenderer
{
    private const uint UnitPaths = 9;     // the paths' instance texture (group 0, binding 8)
    private const uint UnitCoverage = 10; // the coverage array texture (group 1, binding 6)

    private readonly PathCoverageLayout _pathLayout = new();
    private byte[] _pathCopy = [];
    private Program _pathProgram;
    private Program _pathStencilProgram;
    private Program _pathCoverProgram;
    private InstanceTexture _paths;
    private uint _pathVertexArray;
    private uint _pathVertexBuffer;
    private int _pathVertexCapacity;
    private uint _pathFramebuffer;
    private uint _pathResolveFramebuffer;
    private uint _pathSamples;
    private uint _pathStencil;
    private uint _pathCoverage;
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;

    private void CreatePathObjects()
    {
        _pathProgram = Link(Shaders.PathVertexGlsl, Shaders.PathFragmentGlsl, scene: true);
        _pathStencilProgram = Link(Shaders.PathCoverageVertexGlsl, Shaders.PathStencilFragmentGlsl, scene: false);
        _pathCoverProgram = Link(Shaders.PathCoverVertexGlsl, Shaders.PathCoverFragmentGlsl, scene: false);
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

        uint framebuffer;
        glGenFramebuffers(1, &framebuffer);
        _pathFramebuffer = framebuffer;
        glGenFramebuffers(1, &framebuffer);
        _pathResolveFramebuffer = framebuffer;
    }

    /// <summary>
    /// Lays out the scene's paths and uploads the renderer's copy of them, with each path's coverage layer and offset
    /// written in (<see cref="PathCoverageLayout.WriteOffsets"/>).
    /// </summary>
    private void UploadPaths(Scene scene, PixelSize size)
    {
        ReadOnlySpan<byte> paths = MemoryMarshal.AsBytes(scene.PathFills);
        if (paths.IsEmpty)
        {
            Upload(ref _paths, UnitPaths, paths, 0);
            return;
        }

        _pathLayout.Build(scene, size, _maxTextureSize);
        if (_pathCopy.Length < paths.Length)
            _pathCopy = new byte[(int)BitOperations.RoundUpToPowerOf2((uint)paths.Length)];
        Span<byte> copy = _pathCopy.AsSpan(0, paths.Length);
        paths.CopyTo(copy);
        _pathLayout.WriteOffsets(copy);
        Upload(ref _paths, UnitPaths, copy, scene.PathFills.Length * Shaders.PathTexels);
    }

    /// <summary>
    /// Draws the coverage of the paths <see cref="UploadPaths"/> laid out, layer by layer, and leaves the GL state as
    /// the scene's passes expect it: no stencil or scissor test, every colour channel written, blending off, the
    /// scene's vertex array bound. The coverage texture exists afterwards even when no path is drawn.
    /// </summary>
    private void DrawPaths(Scene scene)
    {
        PathCoverageLayout paths = _pathLayout;
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        if (draws.IsEmpty)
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

        glBindVertexArray(_pathVertexArray);
        glViewport(0, 0, _pathTargetWidth, _pathTargetHeight);
        glClearColor(0, 0, 0, 0);
        glClearStencil(0);
        glBlendFunc(CONSTANT_COLOR, ONE_MINUS_CONSTANT_COLOR);
        int first = 0;
        while (first < draws.Length)
        {
            int layer = draws[first].Layer, end = first;
            while (end < draws.Length && draws[end].Layer == layer)
                end++;
            DrawPathLayer(draws.Slice(first, end - first), layer, paths.Height);
            first = end;
        }

        glBindVertexArray(_vertexArray);
        glBindFramebuffer(FRAMEBUFFER, 0);
    }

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
            glUseProgram(_pathStencilProgram.Handle);
            glColorMask(0, 0, 0, 0);
            glDisable(BLEND);
            glStencilFunc(ALWAYS, 0, 0xFF);
            if (draw.EvenOdd)
            {
                glStencilOp(KEEP, KEEP, INVERT);
            }
            else
            {
                glStencilOpSeparate(FRONT, KEEP, KEEP, INCR_WRAP);
                glStencilOpSeparate(BACK, KEEP, KEEP, DECR_WRAP);
            }
            glDrawArrays(TRIANGLES, draw.VertexStart, draw.VertexCount);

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

        // The scissor test applies to blits too.
        glDisable(SCISSOR_TEST);
        glDisable(STENCIL_TEST);
        glDisable(BLEND);
        glBindFramebuffer(READ_FRAMEBUFFER, _pathFramebuffer);
        glBindFramebuffer(DRAW_FRAMEBUFFER, _pathResolveFramebuffer);
        glFramebufferTextureLayer(DRAW_FRAMEBUFFER, COLOR_ATTACHMENT0, _pathCoverage, 0, layer);
        glBlitFramebuffer(0, 0, _pathTargetWidth, rows, 0, 0, _pathTargetWidth, rows, COLOR_BUFFER_BIT, NEAREST);
        glBindFramebuffer(READ_FRAMEBUFFER, 0);
        glBindFramebuffer(DRAW_FRAMEBUFFER, 0);
    }

    /// <summary>
    /// The coverage array texture, at least <paramref name="width"/> by <paramref name="height"/> texels by
    /// <paramref name="layers"/> layers, and the multisampled renderbuffers each layer is resolved from: grown by powers
    /// of two, never shrunk.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers)
    {
        int h = 64;
        while (h < height && h < _maxTextureSize)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (_pathCoverage != 0 && _pathTargetWidth >= width && _pathTargetHeight >= h && _pathTargetLayers >= l)
            return;

        width = Math.Max(width, _pathTargetWidth);
        h = Math.Max(h, _pathTargetHeight);
        l = Math.Max(l, _pathTargetLayers);
        DeletePathTargets();

        uint texture;
        glGenTextures(1, &texture);
        glActiveTexture(TEXTURE0 + UnitCoverage);
        glBindTexture(TEXTURE_2D_ARRAY, texture);
        glTexStorage3D(TEXTURE_2D_ARRAY, 1, R8, width, h, l);
        glTexParameteri(TEXTURE_2D_ARRAY, TEXTURE_MIN_FILTER, (int)NEAREST);
        glTexParameteri(TEXTURE_2D_ARRAY, TEXTURE_MAG_FILTER, (int)NEAREST);
        _pathCoverage = texture;

        uint samples, stencil;
        glGenRenderbuffers(1, &samples);
        glBindRenderbuffer(RENDERBUFFER, samples);
        glRenderbufferStorageMultisample(RENDERBUFFER, Shaders.PathSampleCount, R8, width, h);
        glGenRenderbuffers(1, &stencil);
        glBindRenderbuffer(RENDERBUFFER, stencil);
        glRenderbufferStorageMultisample(RENDERBUFFER, Shaders.PathSampleCount, DEPTH24_STENCIL8, width, h);
        glBindRenderbuffer(RENDERBUFFER, 0);
        _pathSamples = samples;
        _pathStencil = stencil;

        glBindFramebuffer(FRAMEBUFFER, _pathFramebuffer);
        glFramebufferRenderbuffer(FRAMEBUFFER, COLOR_ATTACHMENT0, RENDERBUFFER, samples);
        glFramebufferRenderbuffer(FRAMEBUFFER, DEPTH_STENCIL_ATTACHMENT, RENDERBUFFER, stencil);
        if (glCheckFramebufferStatus(FRAMEBUFFER) != FRAMEBUFFER_COMPLETE)
            throw new InvalidOperationException("The WebGL 2 path coverage framebuffer is incomplete.");
        glBindFramebuffer(FRAMEBUFFER, 0);

        _pathTargetWidth = width;
        _pathTargetHeight = h;
        _pathTargetLayers = l;
    }

    private void DeletePathTargets()
    {
        DeleteTexture(ref _pathCoverage);
        DeleteRenderbuffer(ref _pathSamples);
        DeleteRenderbuffer(ref _pathStencil);
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
    }

    /// <summary>Deletes every object of the paths.</summary>
    private void DeletePathObjects()
    {
        DeletePathTargets();
        DeleteTexture(ref _paths.Handle);
        DeleteFramebuffer(ref _pathFramebuffer);
        DeleteFramebuffer(ref _pathResolveFramebuffer);
        DeleteBuffer(ref _pathVertexBuffer);
        uint vertexArray = _pathVertexArray;
        glDeleteVertexArrays(1, &vertexArray);
        _pathVertexArray = 0;
        glDeleteProgram(_pathProgram.Handle);
        glDeleteProgram(_pathStencilProgram.Handle);
        glDeleteProgram(_pathCoverProgram.Handle);
    }

    /// <summary>Forgets every object of the paths after a context loss.</summary>
    private void ForgetPathObjects()
    {
        _pathProgram = _pathStencilProgram = _pathCoverProgram = default;
        _paths = default;
        _pathVertexArray = _pathVertexBuffer = _pathFramebuffer = _pathResolveFramebuffer = 0;
        _pathSamples = _pathStencil = _pathCoverage = 0;
        _pathVertexCapacity = 0;
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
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
