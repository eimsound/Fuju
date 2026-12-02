using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary><c>NSRange</c>: two <c>NSUInteger</c>s, passed in two general registers on arm64.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NSRange
{
    /// <summary><c>NSNotFound</c>, which is <c>NSIntegerMax</c>.</summary>
    public static readonly nuint NotFound = unchecked((nuint)long.MaxValue);

    public nuint Location;
    public nuint Length;

    public NSRange(nuint location, nuint length)
    {
        Location = location;
        Length = length;
    }
}

/// <summary>The few Foundation classes the rest of the assembly needs: strings, errors and the run loop.</summary>
/// <remarks>Shared by the macOS and iOS code and by the Metal renderer.</remarks>
internal static unsafe class Foundation
{
    internal static class Sel
    {
        internal static readonly nint Alloc = ObjC.Sel("alloc"u8);
        internal static readonly nint Init = ObjC.Sel("init"u8);
        internal static readonly nint InitWithCharactersLength = ObjC.Sel("initWithCharacters:length:"u8);
        internal static readonly nint Utf8String = ObjC.Sel("UTF8String"u8);
        internal static readonly nint LocalizedDescription = ObjC.Sel("localizedDescription"u8);
        internal static readonly nint MainRunLoop = ObjC.Sel("mainRunLoop"u8);
        internal static readonly nint Length = ObjC.Sel("length"u8);
        internal static readonly nint GetCharactersRange = ObjC.Sel("getCharacters:range:"u8);
        internal static readonly nint IsKindOfClass = ObjC.Sel("isKindOfClass:"u8);
        internal static readonly nint String = ObjC.Sel("string"u8);
    }

    private static nint s_nsString;
    private static nint s_commonModes;

    /// <summary>Creates an <c>NSString</c> with a +1 reference the caller releases.</summary>
    internal static nint NewString(ReadOnlySpan<char> text)
    {
        if (s_nsString == 0)
            s_nsString = ObjC.Class("NSString"u8);
        fixed (char* chars = text)
            return Msg.Id(Msg.Id(s_nsString, Sel.Alloc), Sel.InitWithCharactersLength, chars, (nuint)text.Length);
    }

    /// <summary>Converts an <c>NSString</c> to a managed string; null for nil.</summary>
    internal static string? ToManaged(nint nsString) =>
        nsString == 0 ? null : Utf8.ToString((byte*)Msg.Id(nsString, Sel.Utf8String));

    /// <summary>
    /// Copies the UTF-16 contents of an <c>NSString</c>, or of an <c>NSAttributedString</c>'s string,
    /// into a buffer that grows as needed and is reused, so reading allocates nothing in steady state.
    /// </summary>
    /// <returns>The number of UTF-16 code units copied; zero for nil.</returns>
    internal static int ReadCharacters(nint stringOrAttributed, ref char[] buffer)
    {
        if (stringOrAttributed == 0)
            return 0;
        if (s_nsAttributedString == 0)
            s_nsAttributedString = ObjC.Class("NSAttributedString"u8);
        nint nsString = Msg.Bool(stringOrAttributed, Sel.IsKindOfClass, s_nsAttributedString) != 0
            ? Msg.Id(stringOrAttributed, Sel.String)
            : stringOrAttributed;
        int length = (int)Msg.UInt(nsString, Sel.Length);
        if (buffer.Length < length)
            buffer = new char[Math.Max(length, buffer.Length * 2)];
        fixed (char* chars = buffer)
            Msg.Void(nsString, Sel.GetCharactersRange, chars, new NSRange(0, (nuint)length));
        return length;
    }

    private static nint s_nsAttributedString;

    /// <summary>The localized description of an <c>NSError</c>, or a fallback when there is none.</summary>
    internal static string Describe(nint nsError) =>
        nsError == 0 ? "no error information" : ToManaged(Msg.Id(nsError, Sel.LocalizedDescription)) ?? "unknown error";

    /// <summary>
    /// The real <c>NSRunLoopCommonModes</c> object. CoreFoundation recognises the common-modes pseudo
    /// mode by pointer identity, so an equal string created here would name a new mode that never runs.
    /// </summary>
    internal static nint RunLoopCommonModes
    {
        get
        {
            if (s_commonModes == 0)
                s_commonModes = LibSystem.PointerSymbol("NSRunLoopCommonModes"u8);
            return s_commonModes;
        }
    }

    /// <summary><c>+[NSRunLoop mainRunLoop]</c>.</summary>
    internal static nint MainRunLoop => Msg.Id(ObjC.Class("NSRunLoop"u8), Sel.MainRunLoop);
}
