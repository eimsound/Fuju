namespace Fuju.Apple.Tests.Support;

/// <summary>The test executable's entry point; see <see cref="MainThread"/>.</summary>
internal static class Program
{
    public static int Main(string[] args) =>
        MainThread.Run(() => MicrosoftTestingPlatformApplication.RunAsync(args));
}
