using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Typography.Interop;

/// <summary>
/// An Objective-C autorelease pool scope: <c>using var pool = AutoreleasePool.Push();</c>.
/// </summary>
/// <remarks>
/// <para>
/// Core Text is implemented partly in Objective-C and autoreleases internal objects while it creates and
/// walks lines, even when called only through its C interface: a few malloc blocks per <c>ShapeLine</c> call that
/// are freed only when the thread's autorelease pool drains.
/// The UI thread's run loop drains a pool once per event, but a thread without a run loop (a test runner,
/// a headless renderer) never does, and even on the UI thread a frame that shapes thousands of lines
/// would hold all of them until the event ends. Each text-system call therefore drains its own pool.
/// </para>
/// <para>
/// <c>objc_autoreleasePoolPush</c> and <c>objc_autoreleasePoolPop</c> are the C functions an
/// <c>@autoreleasepool</c> block compiles to. They are not in the SDK's public headers but are a stable part
/// of the runtime ABI, specified in Clang's Objective-C ARC documentation ("Runtime support"):
/// <c>void *objc_autoreleasePoolPush(void)</c> and <c>void objc_autoreleasePoolPop(void *pool)</c>.
/// The probe in the tests links against both.
/// </para>
/// </remarks>
internal readonly unsafe ref partial struct AutoreleasePool
{
    private readonly void* _token;

    private AutoreleasePool(void* token) => _token = token;

    /// <summary>Opens a pool on the current thread; dispose it on the same thread, in LIFO order.</summary>
    public static AutoreleasePool Push() => new(objc_autoreleasePoolPush());

    /// <summary>Releases every object autoreleased since <see cref="Push"/>.</summary>
    public void Dispose()
    {
        if (_token != null)
        {
            objc_autoreleasePoolPop(_token);
        }
    }

    [LibraryImport(Libraries.ObjC)]
    private static partial void* objc_autoreleasePoolPush();

    [LibraryImport(Libraries.ObjC)]
    private static partial void objc_autoreleasePoolPop(void* pool);
}
