namespace Fuju.Windows.Direct3D;

/// <summary>
/// Vtable slot numbers of the DXGI and Direct3D 11 methods this assembly calls, from the interface
/// declarations of the Windows SDK 10.0.26100.0 headers (dxgi.h, dxgi1_2.h, dxgi1_3.h, d3d11.h, d3d11_3.h, d3d11_4.h).
/// </summary>
/// <remarks>
/// IUnknown takes slots 0 to 2; then come the methods of each base interface in declaration order, then
/// the interface's own. Each name is <c>Interface_Method</c> for the interface that declares the method.
/// </remarks>
internal static class Slots
{
    // IDXGIObject : IUnknown
    public const int IDXGIObject_GetParent = 6;

    // IDXGIFactory : IDXGIObject; IDXGIFactory1; IDXGIFactory2
    public const int IDXGIFactory_MakeWindowAssociation = 8;
    public const int IDXGIFactory2_CreateSwapChainForHwnd = 15;
    public const int IDXGIFactory2_CreateSwapChainForComposition = 24;

    // IDXGIAdapter : IDXGIObject; IDXGIAdapter1
    public const int IDXGIAdapter1_GetDesc1 = 10;

    // IDXGIDevice : IDXGIObject
    public const int IDXGIDevice_GetAdapter = 7;

    // IDXGIKeyedMutex : IDXGIDeviceSubObject : IDXGIObject
    public const int IDXGIKeyedMutex_AcquireSync = 8;
    public const int IDXGIKeyedMutex_ReleaseSync = 9;

    // IDXGISwapChain : IDXGIDeviceSubObject : IDXGIObject; IDXGISwapChain1; IDXGISwapChain2
    public const int IDXGISwapChain_Present = 8;
    public const int IDXGISwapChain_GetBuffer = 9;
    public const int IDXGISwapChain_ResizeBuffers = 13;
    public const int IDXGISwapChain_GetFrameStatistics = 16;
    public const int IDXGISwapChain_GetLastPresentCount = 17;
    public const int IDXGISwapChain1_Present1 = 22;
    public const int IDXGISwapChain2_SetMaximumFrameLatency = 31;
    public const int IDXGISwapChain2_GetFrameLatencyWaitableObject = 33;

    // ID3D11Device : IUnknown
    public const int ID3D11Device_CreateBuffer = 3;
    public const int ID3D11Device_CreateTexture2D = 5;
    public const int ID3D11Device_CreateShaderResourceView = 7;
    public const int ID3D11Device_CreateRenderTargetView = 9;
    public const int ID3D11Device_CreateDepthStencilView = 10;
    public const int ID3D11Device_CreateInputLayout = 11;
    public const int ID3D11Device_CreateVertexShader = 12;
    public const int ID3D11Device_CreatePixelShader = 15;
    public const int ID3D11Device_CreateBlendState = 20;
    public const int ID3D11Device_CreateDepthStencilState = 21;
    public const int ID3D11Device_CreateRasterizerState = 22;
    public const int ID3D11Device_CreateSamplerState = 23;
    public const int ID3D11Device_OpenSharedResource = 28;
    public const int ID3D11Device_GetFeatureLevel = 37;
    public const int ID3D11Device_GetDeviceRemovedReason = 39;
    public const int ID3D11Device_GetImmediateContext = 40;

    // ID3D11Device1 : ID3D11Device : IUnknown
    public const int ID3D11Device1_OpenSharedResource1 = 48;

    // ID3D11Device5 : ID3D11Device4 : ID3D11Device3 : ID3D11Device2 : ID3D11Device1 : ID3D11Device
    public const int ID3D11Device5_OpenSharedFence = 67;

    // ID3D11DeviceContext : ID3D11DeviceChild : IUnknown
    public const int ID3D11DeviceContext_VSSetConstantBuffers = 7;
    public const int ID3D11DeviceContext_PSSetShaderResources = 8;
    public const int ID3D11DeviceContext_PSSetShader = 9;
    public const int ID3D11DeviceContext_PSSetSamplers = 10;
    public const int ID3D11DeviceContext_VSSetShader = 11;
    public const int ID3D11DeviceContext_Draw = 13;
    public const int ID3D11DeviceContext_Map = 14;
    public const int ID3D11DeviceContext_Unmap = 15;
    public const int ID3D11DeviceContext_PSSetConstantBuffers = 16;
    public const int ID3D11DeviceContext_IASetInputLayout = 17;
    public const int ID3D11DeviceContext_IASetVertexBuffers = 18;
    public const int ID3D11DeviceContext_DrawInstanced = 21;
    public const int ID3D11DeviceContext_IASetPrimitiveTopology = 24;
    public const int ID3D11DeviceContext_VSSetShaderResources = 25;
    public const int ID3D11DeviceContext_OMSetRenderTargets = 33;
    public const int ID3D11DeviceContext_OMSetBlendState = 35;
    public const int ID3D11DeviceContext_OMSetDepthStencilState = 36;
    public const int ID3D11DeviceContext_RSSetState = 43;
    public const int ID3D11DeviceContext_RSSetViewports = 44;
    public const int ID3D11DeviceContext_RSSetScissorRects = 45;
    public const int ID3D11DeviceContext_CopySubresourceRegion = 46;
    public const int ID3D11DeviceContext_CopyResource = 47;
    public const int ID3D11DeviceContext_UpdateSubresource = 48;
    public const int ID3D11DeviceContext_ClearRenderTargetView = 50;
    public const int ID3D11DeviceContext_ClearDepthStencilView = 53;
    public const int ID3D11DeviceContext_GenerateMips = 54;
    public const int ID3D11DeviceContext_ResolveSubresource = 57;
    public const int ID3D11DeviceContext_ClearState = 110;
    public const int ID3D11DeviceContext_Flush = 111;

    // ID3D11DeviceContext4 : ID3D11DeviceContext3 : ID3D11DeviceContext2 : ID3D11DeviceContext1 : ID3D11DeviceContext
    public const int ID3D11DeviceContext4_Signal = 147;
    public const int ID3D11DeviceContext4_Wait = 148;

    // IDCompositionDevice : IUnknown (dcomp.h)
    public const int IDCompositionDevice_Commit = 3;
    public const int IDCompositionDevice_CreateTargetForHwnd = 6;
    public const int IDCompositionDevice_CreateVisual = 7;

    // IDCompositionTarget : IUnknown
    public const int IDCompositionTarget_SetRoot = 3;

    // IDCompositionVisual : IUnknown
    public const int IDCompositionVisual_SetContent = 15;
}
