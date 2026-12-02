using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>
/// The Objective-C runtime: class and selector lookup, classes defined at run time, and reference
/// counting. Message sends go through <see cref="Msg"/>.
/// </summary>
/// <remarks>
/// Shared by the macOS and iOS code and by the Metal renderer. Nothing here depends on AppKit.
/// </remarks>
internal static unsafe partial class ObjC
{
    [LibraryImport(Libraries.ObjC)]
    private static partial nint objc_getClass(byte* name);

    [LibraryImport(Libraries.ObjC)]
    private static partial nint sel_registerName(byte* name);

    [LibraryImport(Libraries.ObjC)]
    private static partial nint objc_allocateClassPair(nint superclass, byte* name, nuint extraBytes);

    [LibraryImport(Libraries.ObjC)]
    private static partial void objc_registerClassPair(nint cls);

    [LibraryImport(Libraries.ObjC)]
    private static partial byte class_addMethod(nint cls, nint name, void* imp, byte* types);

    [LibraryImport(Libraries.ObjC)]
    private static partial byte class_addIvar(nint cls, byte* name, nuint size, byte alignment, byte* types);

    [LibraryImport(Libraries.ObjC)]
    private static partial nint class_getInstanceVariable(nint cls, byte* name);

    [LibraryImport(Libraries.ObjC)]
    private static partial nint ivar_getOffset(nint ivar);

    [LibraryImport(Libraries.ObjC)]
    private static partial byte class_addProtocol(nint cls, nint protocol);

    [LibraryImport(Libraries.ObjC)]
    internal static partial nint objc_getProtocol(byte* name);

    [LibraryImport(Libraries.ObjC)]
    internal static partial nint class_getInstanceMethod(nint cls, nint sel);

    [LibraryImport(Libraries.ObjC)]
    internal static partial nint class_getClassMethod(nint cls, nint sel);

    [LibraryImport(Libraries.ObjC)]
    internal static partial byte* method_getTypeEncoding(nint method);

    [LibraryImport(Libraries.ObjC)]
    internal static partial nint class_getSuperclass(nint cls);

    [LibraryImport(Libraries.ObjC)]
    internal static partial nint object_getClass(nint obj);

    [LibraryImport(Libraries.ObjC)]
    internal static partial nint objc_autoreleasePoolPush();

    [LibraryImport(Libraries.ObjC)]
    internal static partial void objc_autoreleasePoolPop(nint pool);

    [LibraryImport(Libraries.ObjC)]
    internal static partial nint objc_retain(nint obj);

    [LibraryImport(Libraries.ObjC)]
    internal static partial void objc_release(nint obj);

    /// <summary>Looks up a class by its NUL-terminated name; throws if it does not exist.</summary>
    internal static nint Class(ReadOnlySpan<byte> nullTerminatedName)
    {
        nint cls;
        fixed (byte* name = nullTerminatedName)
            cls = objc_getClass(name);
        if (cls == 0)
            throw new InvalidOperationException("Objective-C class not found: " + Utf8.ToString(nullTerminatedName));
        return cls;
    }

    /// <summary>Looks up a class by its NUL-terminated name; zero if it does not exist.</summary>
    internal static nint TryClass(ReadOnlySpan<byte> nullTerminatedName)
    {
        fixed (byte* name = nullTerminatedName)
            return objc_getClass(name);
    }

    /// <summary>Registers (or finds) a selector by its NUL-terminated name.</summary>
    internal static nint Sel(ReadOnlySpan<byte> nullTerminatedName)
    {
        fixed (byte* name = nullTerminatedName)
            return sel_registerName(name);
    }

    /// <summary>Releases an object if the handle is not zero.</summary>
    internal static void Release(nint obj)
    {
        if (obj != 0)
            objc_release(obj);
    }

    /// <summary>Retains an object and returns it.</summary>
    internal static nint Retain(nint obj) => obj == 0 ? 0 : objc_retain(obj);

    /// <summary>Adds an instance method to a class that is already registered (the accessibility methods, added when first needed).</summary>
    internal static void AddMethod(nint cls, nint selector, void* implementation, ReadOnlySpan<byte> nullTerminatedTypes) =>
        new ClassBuilder(cls).AddMethod(selector, implementation, nullTerminatedTypes);

    /// <summary>Begins defining a class at run time.</summary>
    /// <param name="superclass">The superclass.</param>
    /// <param name="nullTerminatedName">The class name, unique in the process.</param>
    internal static ClassBuilder DefineClass(nint superclass, ReadOnlySpan<byte> nullTerminatedName)
    {
        nint cls;
        fixed (byte* name = nullTerminatedName)
            cls = objc_allocateClassPair(superclass, name, 0);
        if (cls == 0)
            throw new InvalidOperationException("Could not define Objective-C class " + Utf8.ToString(nullTerminatedName));
        return new ClassBuilder(cls);
    }

    /// <summary>Adds methods and instance variables to a class being defined, then registers it.</summary>
    internal readonly ref struct ClassBuilder
    {
        internal ClassBuilder(nint cls) => Handle = cls;

        /// <summary>The class being defined.</summary>
        internal nint Handle { get; }

        /// <summary>Adds an instance method. The type encoding must match the implementation's signature.</summary>
        internal void AddMethod(nint selector, void* implementation, ReadOnlySpan<byte> nullTerminatedTypes)
        {
            byte added;
            fixed (byte* types = nullTerminatedTypes)
                added = class_addMethod(Handle, selector, implementation, types);
            if (added == 0)
                throw new InvalidOperationException("class_addMethod failed for " + Utf8.ToString(nullTerminatedTypes));
        }

        /// <summary>Adds a pointer-sized instance variable.</summary>
        internal void AddPointerIvar(ReadOnlySpan<byte> nullTerminatedName)
        {
            byte added;
            fixed (byte* name = nullTerminatedName)
            fixed (byte* types = "^v"u8)
                added = class_addIvar(Handle, name, (nuint)sizeof(nint), 3, types);
            if (added == 0)
                throw new InvalidOperationException("class_addIvar failed");
        }

        /// <summary>Declares that the class adopts a protocol, which some frameworks check with <c>conformsToProtocol:</c>.</summary>
        internal void AddProtocol(ReadOnlySpan<byte> nullTerminatedName)
        {
            nint protocol;
            fixed (byte* name = nullTerminatedName)
                protocol = objc_getProtocol(name);
            if (protocol == 0 || class_addProtocol(Handle, protocol) == 0)
                throw new InvalidOperationException("Could not adopt protocol " + Utf8.ToString(nullTerminatedName));
        }

        /// <summary>Registers the class; returns its handle.</summary>
        internal nint Register()
        {
            objc_registerClassPair(Handle);
            return Handle;
        }
    }

    /// <summary>The byte offset of an instance variable of a registered class.</summary>
    internal static nint IvarOffset(nint cls, ReadOnlySpan<byte> nullTerminatedName)
    {
        nint ivar;
        fixed (byte* name = nullTerminatedName)
            ivar = class_getInstanceVariable(cls, name);
        if (ivar == 0)
            throw new InvalidOperationException("Instance variable not found: " + Utf8.ToString(nullTerminatedName));
        return ivar_getOffset(ivar);
    }

    /// <summary>An autorelease pool scope: <c>using var pool = ObjC.AutoreleasePool();</c>.</summary>
    internal static AutoreleasePoolScope AutoreleasePool() => new(objc_autoreleasePoolPush());

    /// <summary>Pops an autorelease pool when disposed.</summary>
    internal readonly ref struct AutoreleasePoolScope
    {
        private readonly nint _pool;

        internal AutoreleasePoolScope(nint pool) => _pool = pool;

        /// <summary>Pops the pool.</summary>
        public void Dispose() => objc_autoreleasePoolPop(_pool);
    }
}
