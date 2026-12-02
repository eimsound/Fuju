using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Direct3D;

/// <summary>
/// The coverage pass of a frame's paths (see the "Paths" section of <c>Fuju.hlsl</c>): before anything else is drawn,
/// every piece of every path is filled into a 4x multisampled R8 texture with a stencil, inside the rectangle
/// <see cref="PathCoverageLayout"/> gave the path, one pass per layer of the coverage array texture the path batches
/// read, each resolved into its layer.
/// </summary>
/// <remarks>
/// The multisampled targets use the standard sample positions (<c>D3D11_STANDARD_MULTISAMPLE_PATTERN</c>), which every
/// renderer and the software renderer of <c>Fuju.Testing</c> share; quality level 0 would leave them to the vendor.
/// Direct3D 11 has no stencil-only format, so the stencil is the stencil of a <c>D24_UNORM_S8_UINT</c> target whose depth
/// is never used. The targets and the coverage texture grow by powers of two, are never shrunk, are created once a
/// scene has a path, and go with the device: after a device loss they are created again, empty, by the next frame with
/// a path.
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

    /// <summary>The number of samples per pixel of the coverage pass.</summary>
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
    private int _pathTargetWidth;
    private int _pathTargetHeight;
    private int _pathTargetLayers;

    /// <summary>
    /// Lays out the scene's paths, copies them into their instance buffer with the layer and offset of each one's
    /// coverage, and fills the coverage texture, layer by layer. Leaves no render target or stencil state bound.
    /// </summary>
    private void DrawPathCoverage(Scene scene, PixelSize size, ReadOnlySpan<PixelRect> damage)
    {
        PathCoverageLayout paths = _pathLayout;
        paths.Build(scene, size, MaxTextureSize, damage);
        UploadPaths(scene.PathFills);
        // The path batches read the coverage texture even when no path is drawn: it exists once a scene has a path.
        EnsurePathTargets(paths.Width, paths.Height, paths.LayerCount);
        ReadOnlySpan<PathCoverageDraw> draws = paths.Draws;
        if (draws.IsEmpty)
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

        // The other passes bind no depth-stencil view; the state goes back to the default all the same.
        context->OMSetDepthStencilState(null, 0);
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

    /// <summary>Copies the scene's paths into their buffer, each with the layer and offset of its coverage.</summary>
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
    /// <paramref name="layers"/> layers, and the multisampled colour and stencil targets each layer is resolved from:
    /// grown by powers of two, never shrunk.
    /// </summary>
    private void EnsurePathTargets(int width, int height, int layers)
    {
        int h = 64;
        while (h < height && h < MaxTextureSize)
            h *= 2;
        int l = 1;
        while (l < layers)
            l *= 2;
        if (_pathCoverage != null && _pathTargetWidth >= width && _pathTargetHeight >= h && _pathTargetLayers >= l)
            return;

        width = Math.Max(width, _pathTargetWidth);
        h = Math.Max(h, _pathTargetHeight);
        l = Math.Max(l, _pathTargetLayers);
        ReleasePathTargets();

        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)width,
            Height = (uint)h,
            MipLevels = 1,
            ArraySize = (uint)l,
            Format = D3D.DXGI_FORMAT_R8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_SHADER_RESOURCE,
        };
        void* texture = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(path coverage)");
        _pathCoverage = texture;

        // An array view even of one layer: the shader reads a Texture2DArray.
        D3D11_SHADER_RESOURCE_VIEW_DESC viewDesc = new()
        {
            Format = D3D.DXGI_FORMAT_R8_UNORM,
            ViewDimension = D3D.D3D11_SRV_DIMENSION_TEXTURE2DARRAY,
            Texture2DArrayMostDetailedMip = 0,
            Texture2DArrayMipLevels = 1,
            Texture2DArrayFirstArraySlice = 0,
            Texture2DArrayArraySize = (uint)l,
        };
        void* view = null;
        CheckDevice(_context.Device->CreateShaderResourceView(texture, &viewDesc, &view), "CreateShaderResourceView(path coverage)");
        _pathCoverageView = view;

        desc.ArraySize = 1;
        desc.SampleDesc = new DXGI_SAMPLE_DESC { Count = PathSampleCount, Quality = D3D.D3D11_STANDARD_MULTISAMPLE_PATTERN };
        desc.BindFlags = D3D.D3D11_BIND_RENDER_TARGET;
        texture = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(path samples)");
        _pathSamples = texture;
        view = null;
        CheckDevice(_context.Device->CreateRenderTargetView(texture, null, &view), "CreateRenderTargetView(path samples)");
        _pathSampleView = view;

        desc.Format = D3D.DXGI_FORMAT_D24_UNORM_S8_UINT;
        desc.BindFlags = D3D.D3D11_BIND_DEPTH_STENCIL;
        texture = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(path stencil)");
        _pathStencil = texture;
        view = null;
        CheckDevice(_context.Device->CreateDepthStencilView(texture, null, &view), "CreateDepthStencilView(path stencil)");
        _pathStencilView = view;

        _pathTargetWidth = width;
        _pathTargetHeight = h;
        _pathTargetLayers = l;
    }

    /// <summary>Releases the coverage texture and its targets, after a device loss or on disposal.</summary>
    private void ReleasePathTargets()
    {
        Com.Release(ref _pathStencilView);
        Com.Release(ref _pathStencil);
        Com.Release(ref _pathSampleView);
        Com.Release(ref _pathSamples);
        Com.Release(ref _pathCoverageView);
        Com.Release(ref _pathCoverage);
        _pathTargetWidth = _pathTargetHeight = _pathTargetLayers = 0;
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
