namespace Fuju.Generators.Tests;

/// <summary>Source for stand-ins of platform assemblies, so that entry points can be generated and compiled for any target.</summary>
internal static class Fakes
{
    public const string App = """
        namespace MyApp;
        [Fuju.Main]
        public sealed class TodoApp : Fuju.App
        {
            protected override Fuju.Window MainWindow() => Window("Todo", () => Fuju.UI.Text("hello"));
        }
        """;

    /// <summary>A class implementing <c>IPlatform</c> under the given full name.</summary>
    public static string Platform(string fullName, bool disposable = true, string constructor = "", string extra = "")
    {
        int dot = fullName.LastIndexOf('.');
        string ns = fullName[..dot];
        string name = fullName[(dot + 1)..];
        string dispose = disposable ? ", System.IDisposable" : "";
        string disposeMember = disposable ? "public void Dispose() { }" : "";
        return $$"""
            namespace {{ns}};
            public sealed class {{name}} : Fuju.Platform.IPlatform{{dispose}}
            {
                {{constructor}}
                public Fuju.Typography.ITextSystem TextSystem => throw new System.NotSupportedException();
                public Fuju.Platform.IPlatformWindow CreateWindow(in Fuju.Platform.WindowOptions options, Fuju.Platform.IWindowEvents events) => throw new System.NotSupportedException();
                public void Run(System.Action onReady) { }
                public void Quit() { }
                public void Post(System.Action action) { }
                {{disposeMember}}
                {{extra}}
            }
            """;
    }
}
