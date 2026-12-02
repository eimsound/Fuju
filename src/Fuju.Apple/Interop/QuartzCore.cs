using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>QuartzCore's C functions.</summary>
internal static partial class QuartzCore
{
    /// <summary>The current host time in seconds, on the same monotonic clock as display-link timestamps.</summary>
    [LibraryImport(Libraries.QuartzCore)]
    internal static partial double CACurrentMediaTime();
}
