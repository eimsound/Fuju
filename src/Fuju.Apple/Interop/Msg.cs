using System.Runtime.CompilerServices;

namespace Fuju.Apple.Interop;

/// <summary>
/// Typed entry points to <c>objc_msgSend</c>, one per C signature.
/// </summary>
/// <remarks>
/// <para>
/// <c>objc_msgSend</c> has no signature of its own: every call must use the exact C signature of the
/// method it reaches, because arm64 passes arguments in registers by type (a variadic declaration
/// would put them on the stack). Each method here casts the one resolved address to a function
/// pointer of a single signature. The comment on each gives the C signature and its Objective-C type
/// encoding without frame offsets; <c>SignatureTests</c> in <c>Fuju.Apple.Tests</c> checks the selectors
/// it lists, one line each, against the encoding the runtime reports for them.
/// </para>
/// <para>
/// On arm64 structures are returned through the normal convention, so the <c>_stret</c> and
/// <c>_fpret</c> variants are neither needed nor present. <c>BOOL</c> is a one-byte <c>bool</c>,
/// passed here as <see cref="byte"/>. Object, class, selector and pointer arguments are all
/// <see cref="nint"/>.
/// </para>
/// </remarks>
internal static unsafe partial class Msg
{
    private static readonly void* s_send = LibSystem.Symbol("objc_msgSend"u8);
    private static readonly void* s_sendSuper = LibSystem.Symbol("objc_msgSendSuper"u8);

    /// <summary><c>struct objc_super</c>: the receiver and the class whose superclass to start at.</summary>
    internal struct Super
    {
        public nint Receiver;
        public nint SuperClass;
    }

    // ---- Returning an object or pointer ----------------------------------------------------------

    /// <summary><c>id (void)</c> — <c>@@:</c>. Also any pointer-returning getter (<c>^v@:</c>, <c>r*@:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, nint>)s_send)(self, sel);

    /// <summary><c>id (id)</c> — <c>@@:@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nint a) =>
        ((delegate* unmanaged<nint, nint, nint, nint>)s_send)(self, sel, a);

    /// <summary><c>id (CGFloat, CGFloat, CGFloat, CGFloat)</c> — <c>@@:dddd</c> (<c>colorWithSRGBRed:green:blue:alpha:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, double a, double b, double c, double d) =>
        ((delegate* unmanaged<nint, nint, double, double, double, double, nint>)s_send)(self, sel, a, b, c, d);

    /// <summary><c>id (NSInteger)</c> — <c>@@:q</c> (<c>itemAtIndex:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, long a) =>
        ((delegate* unmanaged<nint, nint, long, nint>)s_send)(self, sel, a);

    /// <summary><c>id (CGPoint)</c> — <c>@@:{CGPoint=dd}</c> (<c>hitTest:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, CGPoint a) =>
        ((delegate* unmanaged<nint, nint, CGPoint, nint>)s_send)(self, sel, a);

    /// <summary><c>id (id, id)</c>, <c>id (id, SEL)</c>, <c>id (id, id *)</c> — <c>@@:@@</c>, <c>@@:@:</c>, <c>@@:@^@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nint a, nint b) =>
        ((delegate* unmanaged<nint, nint, nint, nint, nint>)s_send)(self, sel, a, b);

    /// <summary><c>id (id, id, id *)</c>, <c>id (id, SEL, id)</c> — <c>@@:@@^@</c>, <c>@@:@:@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nint a, nint b, nint c) =>
        ((delegate* unmanaged<nint, nint, nint, nint, nint, nint>)s_send)(self, sel, a, b, c);

    /// <summary>
    /// <c>id (id, id, id, id *)</c>, <c>id (id, id, id, NSUInteger)</c> — <c>@@:@@@^@</c>, <c>@@:@@@Q</c>.
    /// </summary>
    internal static nint Id(nint self, nint sel, nint a, nint b, nint c, nint d) =>
        ((delegate* unmanaged<nint, nint, nint, nint, nint, nint, nint>)s_send)(self, sel, a, b, c, d);

    /// <summary><c>id (FourCharCode)</c> — <c>@@:I</c> (<c>attributeDescriptorForKeyword:</c>).</summary>
    internal static nint IdForCode(nint self, nint sel, uint a) =>
        ((delegate* unmanaged<nint, nint, uint, nint>)s_send)(self, sel, a);

    /// <summary><c>FourCharCode (void)</c> — <c>I@:</c> (<c>enumCodeValue</c>).</summary>
    internal static uint Code(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, uint>)s_send)(self, sel);

    /// <summary><c>id (NSUInteger)</c> — <c>@@:Q</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nuint a) =>
        ((delegate* unmanaged<nint, nint, nuint, nint>)s_send)(self, sel, a);

    /// <summary><c>id (id, NSUInteger)</c> — <c>@@:@Q</c> (<c>initWithBase64EncodedString:options:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nint a, nuint b) =>
        ((delegate* unmanaged<nint, nint, nint, nuint, nint>)s_send)(self, sel, a, b);

    /// <summary><c>id (NSUInteger, id, id, id *)</c> — <c>@@:Q@@^@</c> (<c>bookmarkDataWithOptions:includingResourceValuesForKeys:relativeToURL:error:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nuint a, nint b, nint c, nint* d) =>
        ((delegate* unmanaged<nint, nint, nuint, nint, nint, nint*, nint>)s_send)(self, sel, a, b, c, d);

    /// <summary><c>id (id, NSUInteger, id, BOOL *, id *)</c> — <c>@@:@Q@^B^@</c> (<c>URLByResolvingBookmarkData:options:relativeToURL:bookmarkDataIsStale:error:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nint a, nuint b, nint c, byte* d, nint* e) =>
        ((delegate* unmanaged<nint, nint, nint, nuint, nint, byte*, nint*, nint>)s_send)(self, sel, a, b, c, d, e);

    /// <summary><c>id (NSUInteger, NSUInteger)</c> — <c>@@:QQ</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nuint a, nuint b) =>
        ((delegate* unmanaged<nint, nint, nuint, nuint, nint>)s_send)(self, sel, a, b);

    /// <summary><c>id (const unichar *, NSUInteger)</c> — <c>@@:r^SQ</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, char* a, nuint b) =>
        ((delegate* unmanaged<nint, nint, char*, nuint, nint>)s_send)(self, sel, a, b);

    /// <summary><c>id (NSUInteger, NSUInteger, NSUInteger, BOOL)</c> — <c>@@:QQQB</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, nuint a, nuint b, nuint c, byte d) =>
        ((delegate* unmanaged<nint, nint, nuint, nuint, nuint, byte, nint>)s_send)(self, sel, a, b, c, d);

    /// <summary><c>id (CGRect)</c> — <c>@@:{CGRect={CGPoint=dd}{CGSize=dd}}</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, CGRect a) =>
        ((delegate* unmanaged<nint, nint, CGRect, nint>)s_send)(self, sel, a);

    /// <summary><c>id (CGRect, NSUInteger, NSUInteger, BOOL)</c> — <c>@@:{CGRect=…}QQB</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, CGRect a, nuint b, nuint c, byte d) =>
        ((delegate* unmanaged<nint, nint, CGRect, nuint, nuint, byte, nint>)s_send)(self, sel, a, b, c, d);

    /// <summary><c>id (CGRect, NSUInteger, id, id)</c> — <c>@@:{CGRect=…}Q@@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nint Id(nint self, nint sel, CGRect a, nuint b, nint c, nint d) =>
        ((delegate* unmanaged<nint, nint, CGRect, nuint, nint, nint, nint>)s_send)(self, sel, a, b, c, d);

    /// <summary>
    /// <c>id (NSUInteger, CGPoint, NSUInteger, double, NSInteger, id, short, NSInteger, NSInteger)</c> —
    /// <c>@@:Q{CGPoint=dd}Qdq@sqq</c> (<c>+[NSEvent otherEventWithType:…]</c>).
    /// </summary>
    internal static nint Id(nint self, nint sel, nuint a, CGPoint b, nuint c, double d, nint e, nint f, short g, nint h, nint i) =>
        ((delegate* unmanaged<nint, nint, nuint, CGPoint, nuint, double, nint, nint, short, nint, nint, nint>)s_send)(self, sel, a, b, c, d, e, f, g, h, i);

    // ---- Returning nothing -----------------------------------------------------------------------

    /// <summary><c>void (void)</c> — <c>v@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, void>)s_send)(self, sel);

    /// <summary><c>void (id)</c>, <c>void (SEL)</c>, <c>void (const void *)</c> — <c>v@:@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a) =>
        ((delegate* unmanaged<nint, nint, nint, void>)s_send)(self, sel, a);

    /// <summary><c>void (id, id)</c> — <c>v@:@@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a, nint b) =>
        ((delegate* unmanaged<nint, nint, nint, nint, void>)s_send)(self, sel, a, b);

    /// <summary><c>void (id, SEL, id, id)</c> — <c>v@:@:@@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a, nint b, nint c, nint d) =>
        ((delegate* unmanaged<nint, nint, nint, nint, nint, nint, void>)s_send)(self, sel, a, b, c, d);

    /// <summary><c>void (BOOL)</c> — <c>v@:B</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, byte a) =>
        ((delegate* unmanaged<nint, nint, byte, void>)s_send)(self, sel, a);

    /// <summary><c>void (id, BOOL)</c> — <c>v@:@B</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a, byte b) =>
        ((delegate* unmanaged<nint, nint, nint, byte, void>)s_send)(self, sel, a, b);

    /// <summary><c>void (NSUInteger)</c> — <c>v@:Q</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nuint a) =>
        ((delegate* unmanaged<nint, nint, nuint, void>)s_send)(self, sel, a);

    /// <summary><c>void (uint32_t)</c> — <c>v@:I</c> (the stencil masks, <c>setClearStencil:</c>, <c>setStencilReferenceValue:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, uint a) =>
        ((delegate* unmanaged<nint, nint, uint, void>)s_send)(self, sel, a);

    /// <summary><c>void (NSUInteger, NSUInteger)</c> — <c>v@:QQ</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nuint a, nuint b) =>
        ((delegate* unmanaged<nint, nint, nuint, nuint, void>)s_send)(self, sel, a, b);

    /// <summary><c>void (NSInteger)</c> — <c>v@:q</c> (<c>setLevel:</c>, <c>setMaterial:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, long a) =>
        ((delegate* unmanaged<nint, nint, long, void>)s_send)(self, sel, a);

    /// <summary><c>void (CGPoint)</c> — <c>v@:{CGPoint=dd}</c> (<c>setFrameTopLeftPoint:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, CGPoint a) =>
        ((delegate* unmanaged<nint, nint, CGPoint, void>)s_send)(self, sel, a);

    /// <summary><c>void (NSInteger, id)</c> — <c>v@:q@</c> (<c>setInteger:forKey:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, long a, nint b) =>
        ((delegate* unmanaged<nint, nint, long, nint, void>)s_send)(self, sel, a, b);

    /// <summary><c>NSInteger (id)</c> — <c>q@:@</c> (<c>integerForKey:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static long Int(nint self, nint sel, nint a) =>
        ((delegate* unmanaged<nint, nint, nint, long>)s_send)(self, sel, a);

    /// <summary><c>void (id, NSInteger)</c> — <c>v@:@q</c> (<c>addChildWindow:ordered:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a, long b) =>
        ((delegate* unmanaged<nint, nint, nint, long, void>)s_send)(self, sel, a, b);

    /// <summary><c>void (CGRect, BOOL)</c> — <c>v@:{CGRect={CGPoint=dd}{CGSize=dd}}B</c> (<c>setFrame:display:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, CGRect a, byte b) =>
        ((delegate* unmanaged<nint, nint, CGRect, byte, void>)s_send)(self, sel, a, b);

    /// <summary><c>void (CGRect)</c> — <c>v@:{CGRect={CGPoint=dd}{CGSize=dd}}</c> (<c>setFrame:</c> of a view).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, CGRect a) =>
        ((delegate* unmanaged<nint, nint, CGRect, void>)s_send)(self, sel, a);

    /// <summary><c>void (double)</c> — <c>v@:d</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, double a) =>
        ((delegate* unmanaged<nint, nint, double, void>)s_send)(self, sel, a);

    /// <summary><c>void (CGSize)</c> — <c>v@:{CGSize=dd}</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, CGSize a) =>
        ((delegate* unmanaged<nint, nint, CGSize, void>)s_send)(self, sel, a);

    /// <summary><c>void (SEL, id, double)</c> — <c>v@::@d</c> (<c>performSelector:withObject:afterDelay:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, nint a, nint b, double c) =>
        ((delegate* unmanaged<nint, nint, nint, nint, double, void>)s_send)(self, sel, a, b, c);

    /// <summary><c>void (unichar *, NSRange)</c> — <c>v@:^S{_NSRange=QQ}</c> (<c>getCharacters:range:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Void(nint self, nint sel, char* a, NSRange b) =>
        ((delegate* unmanaged<nint, nint, char*, NSRange, void>)s_send)(self, sel, a, b);

    /// <summary><c>void (id)</c> sent to the superclass implementation — <c>v@:@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void SuperVoid(Super* super, nint sel, nint a) =>
        ((delegate* unmanaged<Super*, nint, nint, void>)s_sendSuper)(super, sel, a);

    /// <summary><c>void (void)</c> sent to the superclass implementation — <c>v@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void SuperVoid(Super* super, nint sel) =>
        ((delegate* unmanaged<Super*, nint, void>)s_sendSuper)(super, sel);

    /// <summary><c>void (CGSize)</c> sent to the superclass implementation — <c>v@:{CGSize=dd}</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void SuperVoid(Super* super, nint sel, CGSize a) =>
        ((delegate* unmanaged<Super*, nint, CGSize, void>)s_sendSuper)(super, sel, a);

    // ---- Returning a scalar or a structure -------------------------------------------------------

    /// <summary><c>BOOL (void)</c> — <c>B@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static byte Bool(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, byte>)s_send)(self, sel);

    /// <summary><c>BOOL (id)</c>, <c>BOOL (Class)</c> — <c>B@:@</c>, <c>B@:#</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static byte Bool(nint self, nint sel, nint a) =>
        ((delegate* unmanaged<nint, nint, nint, byte>)s_send)(self, sel, a);

    /// <summary><c>BOOL (id, id)</c> — <c>B@:@@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static byte Bool(nint self, nint sel, nint a, nint b) =>
        ((delegate* unmanaged<nint, nint, nint, nint, byte>)s_send)(self, sel, a, b);

    /// <summary><c>BOOL (id, CGPoint, id)</c> — <c>B@:@{CGPoint=dd}@</c> (<c>popUpMenuPositioningItem:atLocation:inView:</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static byte Bool(nint self, nint sel, nint a, CGPoint b, nint c) =>
        ((delegate* unmanaged<nint, nint, nint, CGPoint, nint, byte>)s_send)(self, sel, a, b, c);

    /// <summary><c>unsigned short (void)</c> — <c>S@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ushort UShort(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, ushort>)s_send)(self, sel);

    /// <summary><c>unichar (NSUInteger)</c> — <c>S@:Q</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ushort UShort(nint self, nint sel, nuint a) =>
        ((delegate* unmanaged<nint, nint, nuint, ushort>)s_send)(self, sel, a);

    /// <summary><c>BOOL (NSInteger)</c> — <c>B@:q</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static byte Bool(nint self, nint sel, long a) =>
        ((delegate* unmanaged<nint, nint, long, byte>)s_send)(self, sel, a);

    /// <summary><c>NSUInteger (void)</c> — <c>Q@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static nuint UInt(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, nuint>)s_send)(self, sel);

    /// <summary><c>NSInteger (void)</c> — <c>q@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static long Int(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, long>)s_send)(self, sel);

    /// <summary><c>double (void)</c> — <c>d@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static double Double(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, double>)s_send)(self, sel);

    /// <summary><c>float (void)</c> — <c>f@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float Float(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, float>)s_send)(self, sel);

    /// <summary><c>CGRect (void)</c> — <c>{CGRect=…}@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CGRect Rect(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, CGRect>)s_send)(self, sel);

    /// <summary><c>CGRect (CGRect)</c> — <c>{CGRect=…}@:{CGRect=…}</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CGRect Rect(nint self, nint sel, CGRect a) =>
        ((delegate* unmanaged<nint, nint, CGRect, CGRect>)s_send)(self, sel, a);

    /// <summary><c>CGRect (CGRect, id)</c> — <c>{CGRect=…}@:{CGRect=…}@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CGRect Rect(nint self, nint sel, CGRect a, nint b) =>
        ((delegate* unmanaged<nint, nint, CGRect, nint, CGRect>)s_send)(self, sel, a, b);

    /// <summary><c>CGPoint (void)</c> — <c>{CGPoint=dd}@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CGPoint Point(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, CGPoint>)s_send)(self, sel);

    /// <summary><c>CGPoint (CGPoint, id)</c> — <c>{CGPoint=dd}@:{CGPoint=dd}@</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CGPoint Point(nint self, nint sel, CGPoint a, nint b) =>
        ((delegate* unmanaged<nint, nint, CGPoint, nint, CGPoint>)s_send)(self, sel, a, b);

    /// <summary><c>CGSize (void)</c> — <c>{CGSize=dd}@:</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static CGSize Size(nint self, nint sel) =>
        ((delegate* unmanaged<nint, nint, CGSize>)s_send)(self, sel);
}
