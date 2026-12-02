using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary><c>CGPoint</c>: two <c>CGFloat</c>s, which are doubles on every supported system.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CGPoint
{
    public double X;
    public double Y;

    public CGPoint(double x, double y)
    {
        X = x;
        Y = y;
    }
}

/// <summary><c>CGSize</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CGSize
{
    public double Width;
    public double Height;

    public CGSize(double width, double height)
    {
        Width = width;
        Height = height;
    }
}

/// <summary><c>CGRect</c>. Four doubles: passed and returned in floating-point registers on arm64.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CGRect
{
    public CGPoint Origin;
    public CGSize Size;

    public CGRect(double x, double y, double width, double height)
    {
        Origin = new CGPoint(x, y);
        Size = new CGSize(width, height);
    }
}
