namespace Fuju.Generators;

/// <summary>Metadata names of the Fuju types the generators and analyzers look for.</summary>
internal static class KnownNames
{
    public const string StateAttribute = "Fuju.StateAttribute";
    public const string MainAttribute = "Fuju.MainAttribute";
    public const string ModifierAttribute = "Fuju.ModifierAttribute";
    public const string PlatformEntryAttribute = "Fuju.Platform.PlatformEntryAttribute";
    public const string Observable = "Fuju.Observable";
    public const string App = "Fuju.App";
    public const string Node = "Fuju.Node";
    public const string Component = "Fuju.Component";
    public const string Signal = "Fuju.Signal`1";
    public const string StateList = "Fuju.StateList`1";

    /// <summary>The build properties the generators read (passed with <c>CompilerVisibleProperty</c>).</summary>
    public static class Properties
    {
        public const string AppPlatform = "build_property._FujuAppPlatform";
        public const string AppPlatformSource = "build_property._FujuAppPlatformSource";
        public const string RuntimeIdentifier = "build_property.RuntimeIdentifier";
        public const string SdkRuntimeIdentifier = "build_property.NETCoreSdkRuntimeIdentifier";
        public const string TargetPlatformIdentifier = "build_property.TargetPlatformIdentifier";
        public const string OutputType = "build_property.OutputType";
        public const string Platform = "build_property.FujuPlatform";
        public const string GenerateEntryPoint = "build_property.FujuGenerateEntryPoint";
        public const string FrameworkAssembly = "build_property.FujuFrameworkAssembly";
        public const string DocumentMediaTypes = "build_property._FujuDocumentMediaTypes";
    }
}
