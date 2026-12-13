using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Direct3D;

/// <summary>
/// The passes of a frame's paths (see the "Paths" section of <c>Fuju.hlsl</c>), before anything else is drawn, inside the
/// rectangles <see cref="PathCoverageLayout"/> gave the paths, one of each per layer of the array textures the path
/// batches read: every piece of every path filled with one colour, and every silhouette of a shadow, into a 4x
/// multisampled R8 texture with a stencil, resolved into the coverage texture; the silhouettes blurred along their rows
/// into the blur texture; and the pictures of the colour paths into a 4x multisampled RGBA8 texture with the same
/// stencil, resolved into the colour texture.
/// </summary>
/// <remarks>
/// The multisampled targets use the standard sample positions (<c>D3D11_STANDARD_MULTISAMPLE_PATTERN</c>), which every
/// renderer and the software renderer of <c>Fuju.Testing</c> share; quality level 0 would leave them to the vendor.
/// Direct3D 11 has no stencil-only format, so the stencil is the stencil of a <c>D24_UNORM_S8_UINT</c> target whose depth
/// is never used. The blur pass draws into one layer of the blur texture through a render target view of that layer.
/// The targets and the textures grow by powers of two, are never shrunk, are created once a scene has a path (the colour
/// and blur textures once it has a colour path or a shadow), and go with the device: after a device loss they are
/// created again, empty, by the next frame with a path.
/// </remarks>
public sealed unsafe partial class D3D11Renderer
{
    /// <summary>Matches <c>cbuffer PathUniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PathUniforms
    {
        public float TargetWidth;
        public float TargetHeight;
        public float Alpha;
        public float Reserved;
    }

    /// <summary>The number of samples per pixel of the coverage and colour passes.</summary>
    private const uint PathSampleCount = 4;

    /// <summary>Smallest number of points allocated for the coverage pass's vertex buffer.</summary>
    private const int MinimumPathVertices = 1024;

    private readonly PathCoverageLayout _pathLayout = new();
    private InstanceBuffer _paths;
    private void* _pathVertices;
    private int _pathVertexCapacity;
    private void* _pathCoverage;
    private void* _pathCoverageView;
    private void* _pathSamples;
    private void* _pathSampleView;
    private void* _pathStencil;
    private void* _pathStencilView;
    private void* _pathColor;
    private void* _pathColorView;
    private void* _pathColorSamples;
    private void* _pathColorSampleView;
    private void* _pathBlur;
    private void* _pathBlurView;

    /// <summary>A render target view of each layer of the blur texture.</summary>
    private void*[] _pathBlurTargets = [];
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;
    private int _pathColorLayers;
    private int _pathBlurLayers;

    /// <summary>
    /// Lays out the scene's paths, copies them into their instance buffer with the layer and offset of each one's
    /// coverage or picture, and fills the coverage, blur and colour textures, layer by layer. Leaves no render target,
    /// stencil state or path texture bound.
    /// </summary>
    private void DrawPathPasses(Scene scene, PixelSize size, ReadOnlySpan<PixelRect> damage)
    {
        PathCoverageLayout paths = _pathLayout;
        paths.Build(scene, size, MaxTextureSize, damage);
        if (!scene.PathFills.IsEmpty)
            UploadPaths(scene.PathFills);
        // The path batches read the coverage texture even when no path is drawn: it exists once a scene has a path.
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount, paths.ColorLayerCount, paths.BlurLayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        ReadOnlySpan<PathBlurDraw> blurDraws = paths.BlurDraws;
        ReadOnlySpan<PathColorDraw> colorDraws = paths.ColorDraws;
        if (draws.IsEmpty && colorDraws.IsEmpty)
            return;

        ID3D11DeviceContext* context = _context.Context;
        UploadPathVertices(MemoryMarshal.AsBytes(paths.Vertices), paths.Vertices.Length);
        void* vertices = _pathVertices;
        uint stride = 2 * sizeof(float);
        uint offset = 0;
        context->IASetInputLayout(_context.PathInputLayout);
        context->IASetVertexBuffers(0, 1, &vertices, &stride, &offset);
        void* uniforms = _context.PathUniformBuffer;
        context->VSSetConstantBuffers(RegisterPathUniforms, 1, &uniforms);
        context->PSSetConstantBuffers(RegisterPathUniforms, 1, &uniforms);
        void* paintUniforms = _context.PathPaintUniformBuffer;
        context->PSSetConstantBuffers(RegisterPathPaintUniforms, 1, &paintUniforms);
        context->RSSetState(_context.PathRasterizerState);
        D3D11_VIEWPORT viewport = new() { Width = _pathTargetWidth, Height = _pathTargetHeight, MaxDepth = 1 };
        context->RSSetViewports(1, &viewport);

        int first = 0;
        while (first < draws.Length)
        {
            int layer = draws[first].Layer, end = first;
            while (end < draws.Length && draws[end].Layer == layer)
                end++;
            DrawPathLayer(context, draws[first..end], layer);
            first = end;
        }

        ReadOnlySpan<PathPaintUniforms> paints = paths.Uniforms;
        first = 0;
        while (first < blurDraws.Length)
        {
            int layer = blurDraws[first].Layer, end = first;
            while (end < blurDraws.Length && blurDraws[end].Layer == layer)
                end++;
            DrawBlurLayer(context, blurDraws[first..end], paints, layer);
            first = end;
        }

        first = 0;
        while (first < colorDraws.Length)
        {
            int layer = colorDraws[first].Layer, end = first;
            while (end < colorDraws.Length && colorDraws[end].Layer == layer)
                end++;
            DrawColorLayer(context, colorDraws[first..end], paints, layer);
            first = end;
        }

        // The other passes bind no depth-stencil view; the state goes back to the default all the same. The textures the
        // blur and colour passes read are unbound, so that the next frame's blur pass can draw into the blur texture.
        context->OMSetDepthStencilState(null, 0);
        void** none = stackalloc void*[3] { null, null, null };
        context->PSSetShaderResources(SlotPathCoverage, 3, none);
    }

    /// <summary>One coverage pass: the draws of one layer into the multisampled targets, resolved into the layer.</summary>
    private void DrawPathLayer(ID3D11DeviceContext* context, ReadOnlySpan<PathCoverageDraw> draws, int layer)
    {
        void* view = _pathSampleView;
        context->OMSetRenderTargets(1, &view, _pathStencilView);
        float* zero = stackalloc float[4] { 0, 0, 0, 0 };
        context->ClearRenderTargetView(view, zero);
        context->ClearDepthStencilView(_pathStencilView, D3D.D3D11_CLEAR_STENCIL, 1, 0);

        for (int i = 0; i < draws.Length; i++)
        {
            PathCoverageDraw draw = draws[i];
            D3D11_RECT scissor = ToRect(draw.Scissor);
            context->RSSetScissorRects(1, &scissor);

            D3D11_MAPPED_SUBRESOURCE mapped;
            CheckDevice(context->Map(_context.PathUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(path uniforms)");
            *(PathUniforms*)mapped.Data = new PathUniforms { TargetWidth = _pathTargetWidth, TargetHeight = _pathTargetHeight, Alpha = draw.Alpha };
            context->Unmap(_context.PathUniformBuffer, 0);

            // The piece's triangles into the stencil, no colour written.
            context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
            context->VSSetShader(_context.PathCoverageVertexShader, null, 0);
            context->PSSetShader(_context.PathStencilPixelShader, null, 0);
            context->OMSetBlendState(_context.PathStencilBlendState, null, 0xFFFFFFFF);
            context->OMSetDepthStencilState(draw.EvenOdd ? _context.PathEvenOddState : _context.PathNonZeroState, 0);
            context->Draw((uint)draw.VertexCount, (uint)draw.VertexStart);

            // Its alpha where the stencil is not zero, which it zeroes for the next piece.
            context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
            context->VSSetShader(_context.PathCoverVertexShader, null, 0);
            context->PSSetShader(_context.PathCoverPixelShader, null, 0);
            context->OMSetBlendState(_context.PathCoverBlendState, null, 0xFFFFFFFF);
            context->OMSetDepthStencilState(_context.PathCoverState, 0);
            context->Draw(4, 0);
        }

        // Unbound before the resolve reads the samples.
        context->OMSetRenderTargets(0, null, null);
        context->ResolveSubresource(_pathCoverage, (uint)layer, _pathSamples, 0, D3D.DXGI_FORMAT_R8_UNORM);
    }

    /// <summary>One blur pass: each silhouette of one layer blurred along its rows into the layer of the blur texture.</summary>
    private void DrawBlurLayer(ID3D11DeviceContext* context, ReadOnlySpan<PathBlurDraw> draws, ReadOnlySpan<PathPaintUniforms> uniforms, int layer)
    {
        void* view = _pathBlurTargets[layer];
        context->OMSetRenderTargets(1, &view, null);
        float* zero = stackalloc float[4] { 0, 0, 0, 0 };
        context->ClearRenderTargetView(view, zero);
        void* coverage = _pathCoverageView;
        context->PSSetShaderResources(SlotPathCoverage, 1, &coverage);
        context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        context->VSSetShader(_context.PathCoverVertexShader, null, 0);
        context->PSSetShader(_context.PathBlurPixelShader, null, 0);
        // The default blend state: the fragment replaces what is there.
        context->OMSetBlendState(null, null, 0xFFFFFFFF);
        context->OMSetDepthStencilState(null, 0);
        foreach (PathBlurDraw draw in draws)
        {
            D3D11_RECT scissor = ToRect(draw.Scissor);
            context->RSSetScissorRects(1, &scissor);
            WritePaintUniforms(context, uniforms[draw.Uniforms]);
            context->Draw(4, 0);
        }

        context->OMSetRenderTargets(0, null, null);
    }

    /// <summary>
    /// One colour pass: each colour path of one layer, piece by piece and paint by paint, into the multisampled colour
    /// target with the stencil of the coverage pass, resolved into the layer of the colour texture.
    /// </summary>
    private void DrawColorLayer(ID3D11DeviceContext* context, ReadOnlySpan<PathColorDraw> draws, ReadOnlySpan<PathPaintUniforms> uniforms, int layer)
    {
        void* view = _pathColorSampleView;
        context->OMSetRenderTargets(1, &view, _pathStencilView);
        float* zero = stackalloc float[4] { 0, 0, 0, 0 };
        context->ClearRenderTargetView(view, zero);
        context->ClearDepthStencilView(_pathStencilView, D3D.D3D11_CLEAR_STENCIL, 1, 0);

        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.PathUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(path uniforms)");
        *(PathUniforms*)mapped.Data = new PathUniforms { TargetWidth = _pathTargetWidth, TargetHeight = _pathTargetHeight };
        context->Unmap(_context.PathUniformBuffer, 0);

        // A shadow reads the blur texture, which exists once a frame has a shadow; a paint reads nothing.
        void* blurred = _pathBlurView;
        context->PSSetShaderResources(SlotPathBlur, 1, &blurred);
        // An image paint reads its own texture; a texture that does not exist reads as zeros, which paint nothing.
        void* boundImage = null;
        context->PSSetShaderResources(SlotImage, 1, &boundImage);
        foreach (PathColorDraw draw in draws)
        {
            D3D11_RECT scissor = ToRect(draw.Scissor);
            context->RSSetScissorRects(1, &scissor);
            switch (draw.Kind)
            {
                case PathColorDrawKind.Stencil:
                    // The piece's triangles into the stencil, no colour written.
                    context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
                    context->VSSetShader(_context.PathCoverageVertexShader, null, 0);
                    context->PSSetShader(_context.PathStencilPixelShader, null, 0);
                    context->OMSetBlendState(_context.PathStencilBlendState, null, 0xFFFFFFFF);
                    context->OMSetDepthStencilState(draw.EvenOdd ? _context.PathEvenOddState : _context.PathNonZeroState, 0);
                    context->Draw((uint)draw.VertexCount, (uint)draw.VertexStart);
                    continue;

                case PathColorDrawKind.ResetStencil:
                    // The stencil zeroed where it is not zero, no colour written.
                    context->PSSetShader(_context.PathStencilPixelShader, null, 0);
                    context->OMSetBlendState(_context.PathStencilBlendState, null, 0xFFFFFFFF);
                    context->OMSetDepthStencilState(_context.PathCoverState, 0);
                    break;

                default:
                    // A paint where the stencil is not zero, zeroing it there if it is the piece's last; a shadow
                    // everywhere in the rectangle. Both blended premultiplied.
                    PathPaintUniforms paint = uniforms[draw.Uniforms];
                    if (paint.Kind == (uint)PathPaintKind.Image)
                    {
                        void* image = LookUpTextureView(draw.Texture);
                        if (image != boundImage)
                        {
                            context->PSSetShaderResources(SlotImage, 1, &image);
                            boundImage = image;
                        }
                    }

                    WritePaintUniforms(context, paint);
                    context->PSSetShader(_context.PathPaintPixelShader, null, 0);
                    context->OMSetBlendState(_context.BlendState, null, 0xFFFFFFFF);
                    context->OMSetDepthStencilState(draw.Kind == PathColorDrawKind.Shadow ? _context.PathShadowState
                        : draw.ZeroStencil ? _context.PathCoverState : _context.PathPaintKeepState, 0);
                    break;
            }

            context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
            context->VSSetShader(_context.PathCoverVertexShader, null, 0);
            context->Draw(4, 0);
        }

        // Unbound before the resolve reads the samples.
        context->OMSetRenderTargets(0, null, null);
        void* noImage = null;
        context->PSSetShaderResources(SlotImage, 1, &noImage);
        context->ResolveSubresource(_pathColor, (uint)layer, _pathColorSamples, 0, D3D.DXGI_FORMAT_R8G8B8A8_UNORM);
    }

    /// <summary>Writes what the fragment of a draw of the blur or colour pass reads.</summary>
    private void WritePaintUniforms(ID3D11DeviceContext* context, in PathPaintUniforms uniforms)
    {
        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(context->Map(_context.PathPaintUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(path paint uniforms)");
        *(PathPaintUniforms*)mapped.Data = uniforms;
        context->Unmap(_context.PathPaintUniformBuffer, 0);
    }

    /// <summary>
    /// Copies the scene's paths into their buffer, each with whether it is a colour path and the layer and offset of its
    /// coverage or picture.
    /// </summary>
    private void UploadPaths(ReadOnlySpan<PathFill> fills)
    {
        if (_paths.Buffer == null || _paths.Capacity < fills.Length)
            Grow(ref _paths, fills.Length, PathStride);

        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(fills);
        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(_context.Context->Map(_paths.Buffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(paths)");
        var copy = new Span<byte>(mapped.Data, bytes.Length);
        bytes.CopyTo(copy);
        _pathLayout.WriteOffsets(copy);
        _context.Context->Unmap(_paths.Buffer, 0);
    }

    /// <summary>Copies the coverage pass's points into its vertex buffer, growing it to the next power of two first if needed.</summary>
    private void UploadPathVertices(ReadOnlySpan<byte> bytes, int count)
    {
        if (_pathVertices == null || _pathVertexCapacity < count)
        {
            int capacity = (int)Math.Max(MinimumPathVertices, System.Numerics.BitOperations.RoundUpToPowerOf2((uint)count));
            D3D11_BUFFER_DESC desc = new()
            {
                ByteWidth = (uint)capacity * 2 * sizeof(float),
                Usage = D3D.D3D11_USAGE_DYNAMIC,
                BindFlags = D3D.D3D11_BIND_VERTEX_BUFFER,
                CPUAccessFlags = D3D.D3D11_CPU_ACCESS_WRITE,
            };
            void* buffer = null;
            CheckDevice(_context.Device->CreateBuffer(&desc, null, &buffer), "CreateBuffer(path vertices)");
            Com.Release(ref _pathVertices);
            _pathVertices = buffer;
            _pathVertexCapacity = capacity;
        }

        D3D11_MAPPED_SUBRESOURCE mapped;
        CheckDevice(_context.Context->Map(_pathVertices, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(path vertices)");
        bytes.CopyTo(new Span<byte>(mapped.Data, bytes.Length));
        _context.Context->Unmap(_pathVertices, 0);
    }

    /// <summary>
    /// The coverage array texture, at least <paramref name="width"/> by <paramref name="height"/> texels by
    /// <paramref name="layers"/> layers, and the multisampled colour and stencil targets each layer is resolved from; the
    /// colour and blur array textures of the same size with the layers they need, the multisampled target the colour
    /// texture is resolved from, and a render target view of each layer of the blur texture: grown by powers of two, never
    /// shrunk. Without colour paths there is no colour texture: the path batches bind none, which no path of theirs reads.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers, int colorLayers, int blurLayers)
    {
        int h = 64;
        while (h < height && h < MaxTextureSize)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (_pathCoverage == null || _pathTargetWidth < width || _pathTargetHeight < h || _pathTargetLayers < l)
        {
            width = Math.Max(width, _pathTargetWidth);
            h = Math.Max(h, _pathTargetHeight);
            l = Math.Max(l, _pathTargetLayers);
            ReleasePathTargets();

            CreatePathArray(D3D.DXGI_FORMAT_R8_UNORM, width, h, l, 0, "path coverage", out _pathCoverage, out _pathCoverageView);
            CreatePathSamples(D3D.DXGI_FORMAT_R8_UNORM, width, h, "path samples", out _pathSamples, out _pathSampleView);

            D3D11_TEXTURE2D_DESC desc = new()
            {
                Width = (uint)width,
                Height = (uint)h,
                MipLevels = 1,
                ArraySize = 1,
                Format = D3D.DXGI_FORMAT_D24_UNORM_S8_UINT,
                SampleDesc = new DXGI_SAMPLE_DESC { Count = PathSampleCount, Quality = D3D.D3D11_STANDARD_MULTISAMPLE_PATTERN },
                Usage = D3D.D3D11_USAGE_DEFAULT,
                BindFlags = D3D.D3D11_BIND_DEPTH_STENCIL,
            };
            void* texture = null;
            int hr = _context.Device->CreateTexture2D(&desc, null, &texture);
            _pathStencil = texture;
            CheckDevice(hr, "CreateTexture2D(path stencil)");
            void* view = null;
            hr = _context.Device->CreateDepthStencilView(texture, null, &view);
            _pathStencilView = view;
            CheckDevice(hr, "CreateDepthStencilView(path stencil)");

            _pathTargetWidth = width;
            _pathTargetHeight = h;
            _pathTargetLayers = l;
        }

        if (colorLayers > _pathColorLayers)
        {
            ReleasePathColor();
            int cl = 1;
            while (cl < colorLayers)
                cl *= 2;
            CreatePathArray(D3D.DXGI_FORMAT_R8G8B8A8_UNORM, _pathTargetWidth, _pathTargetHeight, cl, 0, "path colour", out _pathColor, out _pathColorView);
            CreatePathSamples(D3D.DXGI_FORMAT_R8G8B8A8_UNORM, _pathTargetWidth, _pathTargetHeight, "path colour samples", out _pathColorSamples, out _pathColorSampleView);
            _pathColorLayers = cl;
        }

        if (blurLayers > _pathBlurLayers)
        {
            ReleasePathBlur();
            int bl = 1;
            while (bl < blurLayers)
                bl *= 2;
            CreatePathArray(D3D.DXGI_FORMAT_R8_UNORM, _pathTargetWidth, _pathTargetHeight, bl, D3D.D3D11_BIND_RENDER_TARGET, "path blur", out _pathBlur, out _pathBlurView);
            _pathBlurTargets = new void*[bl];
            for (int i = 0; i < bl; i++)
            {
                D3D11_RENDER_TARGET_VIEW_DESC targetDesc = new()
                {
                    Format = D3D.DXGI_FORMAT_R8_UNORM,
                    ViewDimension = D3D.D3D11_RTV_DIMENSION_TEXTURE2DARRAY,
                    Texture2DArrayMipSlice = 0,
                    Texture2DArrayFirstArraySlice = (uint)i,
                    Texture2DArrayArraySize = 1,
                };
                void* target = null;
                int hr = _context.Device->CreateRenderTargetView(_pathBlur, &targetDesc, &target);
                _pathBlurTargets[i] = target;
                CheckDevice(hr, "CreateRenderTargetView(path blur)");
            }

            _pathBlurLayers = bl;
        }
    }

    /// <summary>
    /// A single-sampled array texture the shaders read, and a view of all its layers (an array view even of one layer:
    /// the shaders read a <c>Texture2DArray</c>). Each is stored before its result is checked, so that the release after
    /// a device loss finds it.
    /// </summary>
    private void CreatePathArray(uint format, int width, int height, int layers, uint bindFlags, string what, out void* texture, out void* view)
    {
        texture = view = null;
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = (uint)layers,
            Format = format,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_SHADER_RESOURCE | bindFlags,
        };
        void* created = null;
        int hr = _context.Device->CreateTexture2D(&desc, null, &created);
        texture = created;
        CheckDevice(hr, "CreateTexture2D(" + what + ")");

        D3D11_SHADER_RESOURCE_VIEW_DESC viewDesc = new()
        {
            Format = format,
            ViewDimension = D3D.D3D11_SRV_DIMENSION_TEXTURE2DARRAY,
            Texture2DArrayMostDetailedMip = 0,
            Texture2DArrayMipLevels = 1,
            Texture2DArrayFirstArraySlice = 0,
            Texture2DArrayArraySize = (uint)layers,
        };
        created = null;
        hr = _context.Device->CreateShaderResourceView(texture, &viewDesc, &created);
        view = created;
        CheckDevice(hr, "CreateShaderResourceView(" + what + ")");
    }

    /// <summary>
    /// A target of four samples per pixel at the standard positions, which is resolved into a layer, and its view; stored
    /// as <see cref="CreatePathArray"/> stores them.
    /// </summary>
    private void CreatePathSamples(uint format, int width, int height, string what, out void* texture, out void* view)
    {
        texture = view = null;
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = format,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = PathSampleCount, Quality = D3D.D3D11_STANDARD_MULTISAMPLE_PATTERN },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_RENDER_TARGET,
        };
        void* created = null;
        int hr = _context.Device->CreateTexture2D(&desc, null, &created);
        texture = created;
        CheckDevice(hr, "CreateTexture2D(" + what + ")");
        created = null;
        hr = _context.Device->CreateRenderTargetView(texture, null, &created);
        view = created;
        CheckDevice(hr, "CreateRenderTargetView(" + what + ")");
    }

    /// <summary>Releases the path textures and their targets, after a device loss or on disposal.</summary>
    private void ReleasePathTargets()
    {
        ReleasePathColor();
        ReleasePathBlur();
        Com.Release(ref _pathStencilView);
        Com.Release(ref _pathStencil);
        Com.Release(ref _pathSampleView);
        Com.Release(ref _pathSamples);
        Com.Release(ref _pathCoverageView);
        Com.Release(ref _pathCoverage);
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
    }

    private void ReleasePathColor()
    {
        Com.Release(ref _pathColorSampleView);
        Com.Release(ref _pathColorSamples);
        Com.Release(ref _pathColorView);
        Com.Release(ref _pathColor);
        _pathColorLayers = 0;
    }

    private void ReleasePathBlur()
    {
        for (int i = 0; i < _pathBlurTargets.Length; i++)
            Com.Release(ref _pathBlurTargets[i]);
        _pathBlurTargets = [];
        Com.Release(ref _pathBlurView);
        Com.Release(ref _pathBlur);
        _pathBlurLayers = 0;
    }

    /// <summary>Releases everything of paths this renderer made on its device.</summary>
    private void ReleasePaths()
    {
        ReleaseBuffer(ref _paths);
        Com.Release(ref _pathVertices);
        _pathVertexCapacity = 0;
        ReleasePathTargets();
    }
}
