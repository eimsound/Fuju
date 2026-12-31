using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>
/// Objective-C blocks made from C#, for completion handlers and event monitors: a heap block that captures one
/// <see cref="GCHandle"/> and whose invoke function is an <c>[UnmanagedCallersOnly]</c> method.
/// </summary>
/// <remarks>
/// <para>
/// A block is built as a stack block in native memory (isa <c>_NSConcreteStackBlock</c>, a copy and a dispose helper, a
/// signature) and copied with <c>_Block_copy</c>, which makes the runtime's own heap block, reference counted by the
/// runtime: the frameworks copy and release it as they please, and when the last reference goes the dispose helper
/// frees the handle. The native stack literal is freed at once. Layout and flags follow the Block ABI
/// (<c>Block_private.h</c> of libclosure): <c>BLOCK_HAS_COPY_DISPOSE</c> is bit 25, <c>BLOCK_HAS_SIGNATURE</c> bit 30.
/// </para>
/// <para>
/// The managed callback receives the handle's target and the block's argument; it runs on whatever thread the framework
/// calls the block on (AppKit calls a sheet's completion handler and a local event monitor on the main thread). An
/// exception it throws is reported (<see cref="CallbackErrors"/>), and a block that returns an object then returns its
/// argument.
/// </para>
/// </remarks>
internal static unsafe partial class Blocks
{
    private const int HasCopyDispose = 1 << 25;
    private const int HasSignature = 1 << 30;

    [StructLayout(LayoutKind.Sequential)]
    private struct Literal
    {
        public void* Isa;
        public int Flags;
        public int Reserved;
        public void* Invoke;
        public Descriptor* Descriptor;
        public nint Handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Descriptor
    {
        public nuint Reserved;
        public nuint Size;
        public void* Copy;
        public void* Dispose;
        public byte* Signature;
    }

    [LibraryImport(Libraries.System)]
    private static partial void* _Block_copy(void* block);

    [LibraryImport(Libraries.System)]
    private static partial void _Block_release(void* block);

    private static readonly void* s_stackBlockClass = LibSystem.Symbol("_NSConcreteStackBlock"u8);
    private static Descriptor* s_integerDescriptor;
    private static Descriptor* s_objectDescriptor;
    private static Descriptor* s_booleanDescriptor;
    private static Descriptor* s_objectsDescriptor;

    /// <summary>
    /// A heap block of type <c>void (^)(NSInteger)</c> that calls <paramref name="callback"/> with <paramref name="state"/>.
    /// The caller owns one reference and gives it back with <see cref="Release"/> once it has passed the block on.
    /// </summary>
    public static void* WithInteger(object state, delegate* managed<object, nint, void> callback)
    {
        if (s_integerDescriptor == null)
            s_integerDescriptor = CreateDescriptor("v16@?0q8"u8);
        return Create(new Holder(state, callback), (delegate* unmanaged<Literal*, nint, void>)&InvokeInteger, s_integerDescriptor);
    }

    /// <summary>
    /// A heap block of type <c>id (^)(id)</c> that returns what <paramref name="callback"/> returns for
    /// <paramref name="state"/> and the argument. The caller owns one reference and gives it back with
    /// <see cref="Release"/> once it has passed the block on.
    /// </summary>
    public static void* WithObject(object state, delegate* managed<object, nint, nint> callback)
    {
        if (s_objectDescriptor == null)
            s_objectDescriptor = CreateDescriptor("@16@?0@8"u8);
        return Create(new ObjectHolder(state, callback), (delegate* unmanaged<Literal*, nint, nint>)&InvokeObject, s_objectDescriptor);
    }

    /// <summary>
    /// A heap block of type <c>void (^)(BOOL, id)</c>, as completion handlers that report success and an error are,
    /// that calls <paramref name="callback"/> with <paramref name="state"/>, the flag and the object. The caller owns one
    /// reference and gives it back with <see cref="Release"/> once it has passed the block on.
    /// </summary>
    public static void* WithBoolean(object state, delegate* managed<object, bool, nint, void> callback)
    {
        if (s_booleanDescriptor == null)
            s_booleanDescriptor = CreateDescriptor("v20@?0B8@12"u8);
        return Create(new BooleanHolder(state, callback), (delegate* unmanaged<Literal*, byte, nint, void>)&InvokeBoolean, s_booleanDescriptor);
    }

    /// <summary>
    /// A heap block of type <c>void (^)(id, id)</c>, as completion handlers that report a result or an error are, that
    /// calls <paramref name="callback"/> with <paramref name="state"/> and both objects. The caller owns one reference and
    /// gives it back with <see cref="Release"/> once it has passed the block on.
    /// </summary>
    public static void* WithObjects(object state, delegate* managed<object, nint, nint, void> callback)
    {
        if (s_objectsDescriptor == null)
            s_objectsDescriptor = CreateDescriptor("v24@?0@8@16"u8);
        return Create(new ObjectsHolder(state, callback), (delegate* unmanaged<Literal*, nint, nint, void>)&InvokeObjects, s_objectsDescriptor);
    }

    /// <summary>Calls a block of type <c>void (^)(void)</c> that a framework passed in.</summary>
    public static void Invoke(nint block)
    {
        if (block != 0)
            ((delegate* unmanaged<nint, void>)((Literal*)block)->Invoke)(block);
    }

    /// <summary>Calls a block of type <c>void (^)(NSUInteger)</c> that a framework passed in.</summary>
    public static void Invoke(nint block, nuint argument)
    {
        if (block != 0)
            ((delegate* unmanaged<nint, nuint, void>)((Literal*)block)->Invoke)(block, argument);
    }

    private static void* Create(object holder, void* invoke, Descriptor* descriptor)
    {
        Literal* literal = (Literal*)NativeMemory.Alloc((nuint)sizeof(Literal));
        literal->Isa = s_stackBlockClass;
        literal->Flags = HasCopyDispose | HasSignature;
        literal->Reserved = 0;
        literal->Invoke = invoke;
        literal->Descriptor = descriptor;
        literal->Handle = GCHandle.ToIntPtr(GCHandle.Alloc(holder));
        void* heap = _Block_copy(literal);
        NativeMemory.Free(literal); // The handle now belongs to the heap block, which frees it in its dispose helper.
        return heap;
    }

    /// <summary>Takes another reference to a heap block (<c>_Block_copy</c>), as a framework that keeps it does.</summary>
    public static void* Copy(void* block) => _Block_copy(block);

    /// <summary>Gives back a reference to a block.</summary>
    public static void Release(void* block) => _Block_release(block);

    private sealed class Holder(object state, delegate* managed<object, nint, void> callback)
    {
        public readonly object State = state;
        public readonly delegate* managed<object, nint, void> Callback = callback;
    }

    private sealed class ObjectHolder(object state, delegate* managed<object, nint, nint> callback)
    {
        public readonly object State = state;
        public readonly delegate* managed<object, nint, nint> Callback = callback;
    }

    private sealed class BooleanHolder(object state, delegate* managed<object, bool, nint, void> callback)
    {
        public readonly object State = state;
        public readonly delegate* managed<object, bool, nint, void> Callback = callback;
    }

    private sealed class ObjectsHolder(object state, delegate* managed<object, nint, nint, void> callback)
    {
        public readonly object State = state;
        public readonly delegate* managed<object, nint, nint, void> Callback = callback;
    }

    private static Descriptor* CreateDescriptor(ReadOnlySpan<byte> signature)
    {
        var descriptor = (Descriptor*)NativeMemory.Alloc((nuint)sizeof(Descriptor));
        descriptor->Reserved = 0;
        descriptor->Size = (nuint)sizeof(Literal);
        descriptor->Copy = (delegate* unmanaged<Literal*, Literal*, void>)&Copy;
        descriptor->Dispose = (delegate* unmanaged<Literal*, void>)&Dispose;
        byte* text = (byte*)NativeMemory.Alloc((nuint)signature.Length);
        signature.CopyTo(new Span<byte>(text, signature.Length));
        descriptor->Signature = text;
        return descriptor;
    }

    [UnmanagedCallersOnly]
    private static void Copy(Literal* destination, Literal* source)
    {
        // The runtime has copied the literal byte for byte, the handle included; the heap block owns it from now on.
    }

    [UnmanagedCallersOnly]
    private static void Dispose(Literal* block)
    {
        nint handle = block->Handle;
        block->Handle = 0;
        if (handle != 0)
            GCHandle.FromIntPtr(handle).Free();
    }

    [UnmanagedCallersOnly]
    private static void InvokeInteger(Literal* block, nint argument)
    {
        try
        {
            if (block->Handle != 0 && GCHandle.FromIntPtr(block->Handle).Target is Holder holder)
                holder.Callback(holder.State, argument);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void InvokeBoolean(Literal* block, byte flag, nint argument)
    {
        try
        {
            if (block->Handle != 0 && GCHandle.FromIntPtr(block->Handle).Target is BooleanHolder holder)
                holder.Callback(holder.State, flag != 0, argument);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void InvokeObjects(Literal* block, nint first, nint second)
    {
        try
        {
            if (block->Handle != 0 && GCHandle.FromIntPtr(block->Handle).Target is ObjectsHolder holder)
                holder.Callback(holder.State, first, second);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [UnmanagedCallersOnly]
    private static nint InvokeObject(Literal* block, nint argument)
    {
        try
        {
            if (block->Handle != 0 && GCHandle.FromIntPtr(block->Handle).Target is ObjectHolder holder)
                return holder.Callback(holder.State, argument);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }

        return argument;
    }
}
