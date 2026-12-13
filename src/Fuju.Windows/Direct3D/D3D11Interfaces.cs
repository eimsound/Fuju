using System.Runtime.CompilerServices;
using static Fuju.Windows.Direct3D.Slots;

namespace Fuju.Windows.Direct3D;

// One struct per COM interface. The only field is the vtable pointer; the structs are only used through
// pointers, and each method is one indirect call through the slot from Slots.cs with the interface
// pointer itself as the first argument. Resources, views, shaders and states that are only created,
// bound and released are kept as void*.

internal unsafe struct IDXGIFactory2
{
    public void** Vtbl;

    private IDXGIFactory2* This => (IDXGIFactory2*)Unsafe.AsPointer(ref this);

    public int MakeWindowAssociation(nint window, uint flags) =>
        ((delegate* unmanaged[Stdcall]<IDXGIFactory2*, nint, uint, int>)Vtbl[IDXGIFactory_MakeWindowAssociation])(This, window, flags);

    /// <summary>Creates a swap chain; the result is an <c>IDXGISwapChain1</c>.</summary>
    public int CreateSwapChainForHwnd(void* device, nint window, DXGI_SWAP_CHAIN_DESC1* desc, void* fullscreenDesc, void* restrictToOutput, void** swapChain) =>
        ((delegate* unmanaged[Stdcall]<IDXGIFactory2*, void*, nint, DXGI_SWAP_CHAIN_DESC1*, void*, void*, void**, int>)Vtbl[IDXGIFactory2_CreateSwapChainForHwnd])(
            This, device, window, desc, fullscreenDesc, restrictToOutput, swapChain);

    /// <summary>Creates a swap chain for DirectComposition, without a window; the result is an <c>IDXGISwapChain1</c>.</summary>
    public int CreateSwapChainForComposition(void* device, ref DXGI_SWAP_CHAIN_DESC1 desc, void** swapChain)
    {
        fixed (DXGI_SWAP_CHAIN_DESC1* d = &desc)
            return ((delegate* unmanaged[Stdcall]<IDXGIFactory2*, void*, DXGI_SWAP_CHAIN_DESC1*, void*, void**, int>)Vtbl[IDXGIFactory2_CreateSwapChainForComposition])(This, device, d, null, swapChain);
    }
}

internal unsafe struct IDXGIAdapter1
{
    public void** Vtbl;

    private IDXGIAdapter1* This => (IDXGIAdapter1*)Unsafe.AsPointer(ref this);

    public int GetParent(Guid* iid, void** parent) =>
        ((delegate* unmanaged[Stdcall]<IDXGIAdapter1*, Guid*, void**, int>)Vtbl[IDXGIObject_GetParent])(This, iid, parent);

    public int GetDesc1(DXGI_ADAPTER_DESC1* desc) =>
        ((delegate* unmanaged[Stdcall]<IDXGIAdapter1*, DXGI_ADAPTER_DESC1*, int>)Vtbl[IDXGIAdapter1_GetDesc1])(This, desc);
}

internal unsafe struct IDXGIDevice
{
    public void** Vtbl;

    private IDXGIDevice* This => (IDXGIDevice*)Unsafe.AsPointer(ref this);

    public int GetAdapter(IDXGIAdapter1** adapter) =>
        ((delegate* unmanaged[Stdcall]<IDXGIDevice*, IDXGIAdapter1**, int>)Vtbl[IDXGIDevice_GetAdapter])(This, adapter);
}

/// <summary><c>IDXGISwapChain2</c>, with the methods of <c>IDXGISwapChain</c> and <c>IDXGISwapChain1</c> it inherits.</summary>
internal unsafe struct IDXGISwapChain2
{
    public void** Vtbl;

    private IDXGISwapChain2* This => (IDXGISwapChain2*)Unsafe.AsPointer(ref this);

    /// <summary><c>IDXGISwapChain1::Present1</c>: a present with the rectangles that changed, which the compositor may limit itself to.</summary>
    public int Present1(uint syncInterval, uint flags, DXGI_PRESENT_PARAMETERS* parameters) =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, uint, uint, DXGI_PRESENT_PARAMETERS*, int>)Vtbl[IDXGISwapChain1_Present1])(This, syncInterval, flags, parameters);

    public int Present(uint syncInterval, uint flags) =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, uint, uint, int>)Vtbl[IDXGISwapChain_Present])(This, syncInterval, flags);

    public int GetBuffer(uint index, Guid* iid, void** surface) =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, uint, Guid*, void**, int>)Vtbl[IDXGISwapChain_GetBuffer])(This, index, iid, surface);

    public int ResizeBuffers(uint bufferCount, uint width, uint height, uint format, uint flags) =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, uint, uint, uint, uint, uint, int>)Vtbl[IDXGISwapChain_ResizeBuffers])(This, bufferCount, width, height, format, flags);

    public int GetFrameStatistics(DXGI_FRAME_STATISTICS* statistics) =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, DXGI_FRAME_STATISTICS*, int>)Vtbl[IDXGISwapChain_GetFrameStatistics])(This, statistics);

    public int GetLastPresentCount(uint* count) =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, uint*, int>)Vtbl[IDXGISwapChain_GetLastPresentCount])(This, count);

    public int SetMaximumFrameLatency(uint maxLatency) =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, uint, int>)Vtbl[IDXGISwapChain2_SetMaximumFrameLatency])(This, maxLatency);

    public nint GetFrameLatencyWaitableObject() =>
        ((delegate* unmanaged[Stdcall]<IDXGISwapChain2*, nint>)Vtbl[IDXGISwapChain2_GetFrameLatencyWaitableObject])(This);
}

internal unsafe struct ID3D11Device
{
    public void** Vtbl;

    private ID3D11Device* This => (ID3D11Device*)Unsafe.AsPointer(ref this);

    public int CreateBuffer(D3D11_BUFFER_DESC* desc, D3D11_SUBRESOURCE_DATA* initialData, void** buffer) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, D3D11_BUFFER_DESC*, D3D11_SUBRESOURCE_DATA*, void**, int>)Vtbl[ID3D11Device_CreateBuffer])(This, desc, initialData, buffer);

    public int CreateTexture2D(D3D11_TEXTURE2D_DESC* desc, D3D11_SUBRESOURCE_DATA* initialData, void** texture) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, D3D11_TEXTURE2D_DESC*, D3D11_SUBRESOURCE_DATA*, void**, int>)Vtbl[ID3D11Device_CreateTexture2D])(This, desc, initialData, texture);

    public int CreateShaderResourceView(void* resource, D3D11_SHADER_RESOURCE_VIEW_DESC* desc, void** view) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, void*, D3D11_SHADER_RESOURCE_VIEW_DESC*, void**, int>)Vtbl[ID3D11Device_CreateShaderResourceView])(This, resource, desc, view);

    public int CreateRenderTargetView(void* resource, void* desc, void** view) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, void*, void*, void**, int>)Vtbl[ID3D11Device_CreateRenderTargetView])(This, resource, desc, view);

    public int CreateDepthStencilView(void* resource, void* desc, void** view) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, void*, void*, void**, int>)Vtbl[ID3D11Device_CreateDepthStencilView])(This, resource, desc, view);

    public int CreateInputLayout(D3D11_INPUT_ELEMENT_DESC* elements, uint count, void* bytecode, nuint length, void** layout) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, D3D11_INPUT_ELEMENT_DESC*, uint, void*, nuint, void**, int>)Vtbl[ID3D11Device_CreateInputLayout])(This, elements, count, bytecode, length, layout);

    public int CreateVertexShader(void* bytecode, nuint length, void* linkage, void** shader) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, void*, nuint, void*, void**, int>)Vtbl[ID3D11Device_CreateVertexShader])(This, bytecode, length, linkage, shader);

    public int CreatePixelShader(void* bytecode, nuint length, void* linkage, void** shader) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, void*, nuint, void*, void**, int>)Vtbl[ID3D11Device_CreatePixelShader])(This, bytecode, length, linkage, shader);

    public int CreateBlendState(D3D11_BLEND_DESC* desc, void** state) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, D3D11_BLEND_DESC*, void**, int>)Vtbl[ID3D11Device_CreateBlendState])(This, desc, state);

    public int CreateDepthStencilState(D3D11_DEPTH_STENCIL_DESC* desc, void** state) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, D3D11_DEPTH_STENCIL_DESC*, void**, int>)Vtbl[ID3D11Device_CreateDepthStencilState])(This, desc, state);

    public int CreateRasterizerState(D3D11_RASTERIZER_DESC* desc, void** state) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, D3D11_RASTERIZER_DESC*, void**, int>)Vtbl[ID3D11Device_CreateRasterizerState])(This, desc, state);

    public int CreateSamplerState(D3D11_SAMPLER_DESC* desc, void** state) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, D3D11_SAMPLER_DESC*, void**, int>)Vtbl[ID3D11Device_CreateSamplerState])(This, desc, state);

    public uint GetFeatureLevel() =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, uint>)Vtbl[ID3D11Device_GetFeatureLevel])(This);

    public int OpenSharedResource(nint resource, Guid* returnedInterface, void** resourceObject) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, nint, Guid*, void**, int>)Vtbl[ID3D11Device_OpenSharedResource])(This, resource, returnedInterface, resourceObject);

    public int GetDeviceRemovedReason() =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, int>)Vtbl[ID3D11Device_GetDeviceRemovedReason])(This);

    public void GetImmediateContext(ID3D11DeviceContext** context) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device*, ID3D11DeviceContext**, void>)Vtbl[ID3D11Device_GetImmediateContext])(This, context);
}

internal unsafe struct ID3D11Device1
{
    public void** Vtbl;

    private ID3D11Device1* This => (ID3D11Device1*)Unsafe.AsPointer(ref this);

    public int OpenSharedResource1(nint resource, Guid* returnedInterface, void** resourceObject) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device1*, nint, Guid*, void**, int>)Vtbl[ID3D11Device1_OpenSharedResource1])(This, resource, returnedInterface, resourceObject);
}

internal unsafe struct ID3D11DeviceContext
{
    public void** Vtbl;

    private ID3D11DeviceContext* This => (ID3D11DeviceContext*)Unsafe.AsPointer(ref this);

    public void VSSetConstantBuffers(uint start, uint count, void** buffers) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, void**, void>)Vtbl[ID3D11DeviceContext_VSSetConstantBuffers])(This, start, count, buffers);

    public void PSSetShaderResources(uint start, uint count, void** views) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, void**, void>)Vtbl[ID3D11DeviceContext_PSSetShaderResources])(This, start, count, views);

    public void PSSetShader(void* shader, void** classInstances, uint count) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, void**, uint, void>)Vtbl[ID3D11DeviceContext_PSSetShader])(This, shader, classInstances, count);

    public void PSSetSamplers(uint start, uint count, void** samplers) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, void**, void>)Vtbl[ID3D11DeviceContext_PSSetSamplers])(This, start, count, samplers);

    public void Draw(uint vertexCount, uint startVertex) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, void>)Vtbl[ID3D11DeviceContext_Draw])(This, vertexCount, startVertex);

    public void PSSetConstantBuffers(uint start, uint count, void** buffers) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, void**, void>)Vtbl[ID3D11DeviceContext_PSSetConstantBuffers])(This, start, count, buffers);

    public void VSSetShader(void* shader, void** classInstances, uint count) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, void**, uint, void>)Vtbl[ID3D11DeviceContext_VSSetShader])(This, shader, classInstances, count);

    public int Map(void* resource, uint subresource, uint mapType, uint flags, D3D11_MAPPED_SUBRESOURCE* mapped) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, uint, uint, uint, D3D11_MAPPED_SUBRESOURCE*, int>)Vtbl[ID3D11DeviceContext_Map])(This, resource, subresource, mapType, flags, mapped);

    public void Unmap(void* resource, uint subresource) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, uint, void>)Vtbl[ID3D11DeviceContext_Unmap])(This, resource, subresource);

    public void IASetInputLayout(void* layout) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, void>)Vtbl[ID3D11DeviceContext_IASetInputLayout])(This, layout);

    public void IASetVertexBuffers(uint start, uint count, void** buffers, uint* strides, uint* offsets) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, void**, uint*, uint*, void>)Vtbl[ID3D11DeviceContext_IASetVertexBuffers])(This, start, count, buffers, strides, offsets);

    public void DrawInstanced(uint vertexCountPerInstance, uint instanceCount, uint startVertex, uint startInstance) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, uint, uint, void>)Vtbl[ID3D11DeviceContext_DrawInstanced])(This, vertexCountPerInstance, instanceCount, startVertex, startInstance);

    public void IASetPrimitiveTopology(uint topology) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, void>)Vtbl[ID3D11DeviceContext_IASetPrimitiveTopology])(This, topology);

    public void VSSetShaderResources(uint start, uint count, void** views) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, uint, void**, void>)Vtbl[ID3D11DeviceContext_VSSetShaderResources])(This, start, count, views);

    public void OMSetRenderTargets(uint count, void** views, void* depthStencil) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, void**, void*, void>)Vtbl[ID3D11DeviceContext_OMSetRenderTargets])(This, count, views, depthStencil);

    public void OMSetBlendState(void* state, float* blendFactor, uint sampleMask) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, float*, uint, void>)Vtbl[ID3D11DeviceContext_OMSetBlendState])(This, state, blendFactor, sampleMask);

    public void OMSetDepthStencilState(void* state, uint stencilRef) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, uint, void>)Vtbl[ID3D11DeviceContext_OMSetDepthStencilState])(This, state, stencilRef);

    public void RSSetState(void* state) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, void>)Vtbl[ID3D11DeviceContext_RSSetState])(This, state);

    public void RSSetScissorRects(uint count, D3D11_RECT* rects) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, D3D11_RECT*, void>)Vtbl[ID3D11DeviceContext_RSSetScissorRects])(This, count, rects);

    public void RSSetViewports(uint count, D3D11_VIEWPORT* viewports) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, uint, D3D11_VIEWPORT*, void>)Vtbl[ID3D11DeviceContext_RSSetViewports])(This, count, viewports);

    public void CopySubresourceRegion(void* destination, uint destinationSubresource, uint x, uint y, uint z, void* source, uint sourceSubresource, D3D11_BOX* box) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, uint, uint, uint, uint, void*, uint, D3D11_BOX*, void>)Vtbl[ID3D11DeviceContext_CopySubresourceRegion])(This, destination, destinationSubresource, x, y, z, source, sourceSubresource, box);

    public void CopyResource(void* destination, void* source) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, void*, void>)Vtbl[ID3D11DeviceContext_CopyResource])(This, destination, source);

    public void UpdateSubresource(void* resource, uint subresource, D3D11_BOX* box, void* data, uint rowPitch, uint depthPitch) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, uint, D3D11_BOX*, void*, uint, uint, void>)Vtbl[ID3D11DeviceContext_UpdateSubresource])(This, resource, subresource, box, data, rowPitch, depthPitch);

    public void ClearRenderTargetView(void* view, float* rgba) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, float*, void>)Vtbl[ID3D11DeviceContext_ClearRenderTargetView])(This, view, rgba);

    public void ClearDepthStencilView(void* view, uint clearFlags, float depth, byte stencil) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, uint, float, byte, void>)Vtbl[ID3D11DeviceContext_ClearDepthStencilView])(This, view, clearFlags, depth, stencil);

    public void ResolveSubresource(void* destination, uint destinationSubresource, void* source, uint sourceSubresource, uint format) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, uint, void*, uint, uint, void>)Vtbl[ID3D11DeviceContext_ResolveSubresource])(This, destination, destinationSubresource, source, sourceSubresource, format);

    public void GenerateMips(void* shaderResourceView) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void*, void>)Vtbl[ID3D11DeviceContext_GenerateMips])(This, shaderResourceView);

    public void ClearState() =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void>)Vtbl[ID3D11DeviceContext_ClearState])(This);

    public void Flush() =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext*, void>)Vtbl[ID3D11DeviceContext_Flush])(This);
}

/// <summary><c>IDXGIKeyedMutex</c>: the mutex of a surface created with <c>D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX</c>.</summary>
internal unsafe struct IDXGIKeyedMutex
{
    public void** Vtbl;

    private IDXGIKeyedMutex* This => (IDXGIKeyedMutex*)Unsafe.AsPointer(ref this);

    /// <summary>Waits for the mutex to be released with <paramref name="key"/>; <c>WAIT_TIMEOUT</c> and <c>WAIT_ABANDONED</c> are success codes.</summary>
    public int AcquireSync(ulong key, uint milliseconds) =>
        ((delegate* unmanaged[Stdcall]<IDXGIKeyedMutex*, ulong, uint, int>)Vtbl[IDXGIKeyedMutex_AcquireSync])(This, key, milliseconds);

    public int ReleaseSync(ulong key) =>
        ((delegate* unmanaged[Stdcall]<IDXGIKeyedMutex*, ulong, int>)Vtbl[IDXGIKeyedMutex_ReleaseSync])(This, key);
}

internal unsafe struct ID3D11Device5
{
    public void** Vtbl;

    private ID3D11Device5* This => (ID3D11Device5*)Unsafe.AsPointer(ref this);

    /// <summary>Opens the shared <c>ID3D11Fence</c> a handle names; the result is an <c>ID3D11Fence</c>.</summary>
    public int OpenSharedFence(nint fence, Guid* returnedInterface, void** fenceObject) =>
        ((delegate* unmanaged[Stdcall]<ID3D11Device5*, nint, Guid*, void**, int>)Vtbl[ID3D11Device5_OpenSharedFence])(This, fence, returnedInterface, fenceObject);
}

internal unsafe struct ID3D11DeviceContext4
{
    public void** Vtbl;

    private ID3D11DeviceContext4* This => (ID3D11DeviceContext4*)Unsafe.AsPointer(ref this);

    /// <summary>Queues the fence being set to <paramref name="value"/> after the work queued so far.</summary>
    public int Signal(void* fence, ulong value) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext4*, void*, ulong, int>)Vtbl[ID3D11DeviceContext4_Signal])(This, fence, value);

    /// <summary>Makes the GPU wait, before the work queued after it, for the fence to reach <paramref name="value"/>.</summary>
    public int Wait(void* fence, ulong value) =>
        ((delegate* unmanaged[Stdcall]<ID3D11DeviceContext4*, void*, ulong, int>)Vtbl[ID3D11DeviceContext4_Wait])(This, fence, value);
}
