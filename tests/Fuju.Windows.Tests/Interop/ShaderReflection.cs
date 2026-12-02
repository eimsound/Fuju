using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static Fuju.Windows.Tests.Interop.ReflectionSlots;

namespace Fuju.Windows.Tests.Interop;

// Shader reflection (d3d11shader.h), used only by the tests to read the layouts fxc produced. The
// reflection interfaces other than ID3D11ShaderReflection do not derive from IUnknown: their methods
// start at slot 0. Slots, the IID and the struct layouts are checked by the ABI probe like those of the
// renderer.

#pragma warning disable CS0649 // The vtable pointers are written by the native side; the structs are only used through pointers.

/// <summary>Vtable slots of the shader reflection interfaces (d3d11shader.h).</summary>
internal static class ReflectionSlots
{
    public const int ID3D11ShaderReflection_GetConstantBufferByName = 5;
    public const int ID3D11ShaderReflection_GetResourceBindingDescByName = 11;
    public const int ID3D11ShaderReflectionConstantBuffer_GetDesc = 0;
    public const int ID3D11ShaderReflectionConstantBuffer_GetVariableByIndex = 1;
    public const int ID3D11ShaderReflectionVariable_GetDesc = 0;
    public const int ID3D11ShaderReflectionVariable_GetType = 1;
    public const int ID3D11ShaderReflectionType_GetDesc = 0;
    public const int ID3D11ShaderReflectionType_GetMemberTypeByIndex = 1;
    public const int ID3D11ShaderReflectionType_GetMemberTypeName = 3;
}

/// <summary>Interface identifiers of shader reflection.</summary>
internal static class ReflectionIids
{
    public static readonly Guid ID3D11ShaderReflection = new(0x8d536ca1, 0x0cca, 0x4956, 0xa8, 0x37, 0x78, 0x69, 0x63, 0x75, 0x55, 0x84);
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_SHADER_BUFFER_DESC
{
    public byte* Name;
    public uint Type;
    public uint Variables;
    public uint Size;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_SHADER_VARIABLE_DESC
{
    public byte* Name;
    public uint StartOffset;
    public uint Size;
    public uint Flags;
    public void* DefaultValue;
    public uint StartTexture;
    public uint TextureSize;
    public uint StartSampler;
    public uint SamplerSize;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_SHADER_TYPE_DESC
{
    public uint Class;
    public uint Type;
    public uint Rows;
    public uint Columns;
    public uint Elements;
    public uint Members;
    public uint Offset;
    public byte* Name;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_SHADER_INPUT_BIND_DESC
{
    public byte* Name;
    public uint Type;
    public uint BindPoint;
    public uint BindCount;
    public uint Flags;
    public uint ReturnType;
    public uint Dimension;
    public uint NumSamples;
}

internal unsafe struct ID3D11ShaderReflection
{
    public void** Vtbl;

    private ID3D11ShaderReflection* This => (ID3D11ShaderReflection*)Unsafe.AsPointer(ref this);

    public ID3D11ShaderReflectionConstantBuffer* GetConstantBufferByName(byte* name) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflection*, byte*, ID3D11ShaderReflectionConstantBuffer*>)Vtbl[ID3D11ShaderReflection_GetConstantBufferByName])(This, name);

    public int GetResourceBindingDescByName(byte* name, D3D11_SHADER_INPUT_BIND_DESC* desc) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflection*, byte*, D3D11_SHADER_INPUT_BIND_DESC*, int>)Vtbl[ID3D11ShaderReflection_GetResourceBindingDescByName])(This, name, desc);
}

internal unsafe struct ID3D11ShaderReflectionConstantBuffer
{
    public void** Vtbl;

    private ID3D11ShaderReflectionConstantBuffer* This => (ID3D11ShaderReflectionConstantBuffer*)Unsafe.AsPointer(ref this);

    public int GetDesc(D3D11_SHADER_BUFFER_DESC* desc) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflectionConstantBuffer*, D3D11_SHADER_BUFFER_DESC*, int>)Vtbl[ID3D11ShaderReflectionConstantBuffer_GetDesc])(This, desc);

    public ID3D11ShaderReflectionVariable* GetVariableByIndex(uint index) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflectionConstantBuffer*, uint, ID3D11ShaderReflectionVariable*>)Vtbl[ID3D11ShaderReflectionConstantBuffer_GetVariableByIndex])(This, index);
}

internal unsafe struct ID3D11ShaderReflectionVariable
{
    public void** Vtbl;

    private ID3D11ShaderReflectionVariable* This => (ID3D11ShaderReflectionVariable*)Unsafe.AsPointer(ref this);

    public int GetDesc(D3D11_SHADER_VARIABLE_DESC* desc) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflectionVariable*, D3D11_SHADER_VARIABLE_DESC*, int>)Vtbl[ID3D11ShaderReflectionVariable_GetDesc])(This, desc);

    public ID3D11ShaderReflectionType* GetVariableType() =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflectionVariable*, ID3D11ShaderReflectionType*>)Vtbl[ID3D11ShaderReflectionVariable_GetType])(This);
}

internal unsafe struct ID3D11ShaderReflectionType
{
    public void** Vtbl;

    private ID3D11ShaderReflectionType* This => (ID3D11ShaderReflectionType*)Unsafe.AsPointer(ref this);

    public int GetDesc(D3D11_SHADER_TYPE_DESC* desc) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflectionType*, D3D11_SHADER_TYPE_DESC*, int>)Vtbl[ID3D11ShaderReflectionType_GetDesc])(This, desc);

    public ID3D11ShaderReflectionType* GetMemberTypeByIndex(uint index) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflectionType*, uint, ID3D11ShaderReflectionType*>)Vtbl[ID3D11ShaderReflectionType_GetMemberTypeByIndex])(This, index);

    public byte* GetMemberTypeName(uint index) =>
        ((delegate* unmanaged[Stdcall]<ID3D11ShaderReflectionType*, uint, byte*>)Vtbl[ID3D11ShaderReflectionType_GetMemberTypeName])(This, index);
}

/// <summary>
/// <c>D3DReflect</c> from the system's <c>d3dcompiler_47.dll</c>, resolved once at run time and called
/// through a function pointer. Only the tests use it, so the renderer does not import the compiler.
/// </summary>
internal static unsafe partial class ShaderReflectionLibrary
{
    private const uint LoadLibrarySearchSystem32 = 0x00000800;

    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint LoadLibraryExW(string name, nint file, uint flags);

    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void* GetProcAddress(nint module, string name);

    private static delegate* unmanaged[Stdcall]<void*, nuint, Guid*, void**, int> s_reflect;

    /// <summary>Reflects DXBC bytecode; the caller releases the result.</summary>
    public static ID3D11ShaderReflection* Reflect(ReadOnlySpan<byte> bytecode)
    {
        if (s_reflect == null)
        {
            nint module = LoadLibraryExW("d3dcompiler_47.dll", 0, LoadLibrarySearchSystem32);
            if (module == 0)
                throw new DllNotFoundException("d3dcompiler_47.dll could not be loaded.");
            s_reflect = (delegate* unmanaged[Stdcall]<void*, nuint, Guid*, void**, int>)GetProcAddress(module, "D3DReflect");
            if (s_reflect == null)
                throw new EntryPointNotFoundException("D3DReflect");
        }

        Guid iid = ReflectionIids.ID3D11ShaderReflection;
        ID3D11ShaderReflection* reflection = null;
        int hr;
        fixed (byte* code = bytecode)
            hr = s_reflect(code, (nuint)bytecode.Length, &iid, (void**)&reflection);
        if (hr < 0)
            throw new InvalidOperationException("D3DReflect failed with HRESULT 0x" + ((uint)hr).ToString("X8"));
        return reflection;
    }
}
