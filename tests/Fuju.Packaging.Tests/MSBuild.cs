using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Fuju.Packaging.Tests;

/// <summary>Evaluates projects with <c>dotnet msbuild -getProperty -getItem</c> and returns what they hold.</summary>
internal static class MSBuild
{
    /// <summary>The repository's root: the directory above the test binaries that holds Fuju.slnx.</summary>
    public static string Root { get; } = FindRoot();

    /// <summary>A directory outside the repository for scratch projects, removed when the process ends.</summary>
    public static string Scratch { get; } = CreateScratch();

    private static int s_scratchId;

    /// <summary>
    /// An application of this repository that declares nothing of its own (no name, identifier or version): the core,
    /// Fluent and the platform the build targets, as the Gallery references them. Written under artifacts/, inside the
    /// repository, so that the repository's build files apply to it.
    /// </summary>
    public static string RepositoryApp { get; } = WriteRepositoryApp();

    private static string WriteRepositoryApp()
    {
        string src = Path.Combine(Root, "src");
        string directory = Path.Combine(Root, "artifacts", "packaging-tests", "App");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "App.csproj");
        File.WriteAllText(path, "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
            + "  <PropertyGroup><OutputType>WinExe</OutputType><PublishAot>true</PublishAot></PropertyGroup>\n"
            + "  <ItemGroup>\n"
            + "    <ProjectReference Include=\"" + Path.Combine(src, "Fuju", "Fuju.csproj") + "\" />\n"
            + "    <ProjectReference Include=\"" + Path.Combine(src, "Fuju.Fluent", "Fuju.Fluent.csproj") + "\" />\n"
            + "  </ItemGroup>\n"
            + "  <Import Project=\"" + Path.Combine(src, "Fuju.Platform.targets") + "\" />\n"
            + "</Project>\n");
        return path;
    }

    /// <summary>Creates a fresh per-call subdirectory inside <see cref="Scratch"/> for parallel tests.</summary>
    public static string UniqueDirectory(string name)
    {
        string directory = Path.Combine(Scratch, name + "-" + Interlocked.Increment(ref s_scratchId).ToString(System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <param name="target">A target to run first; the properties are then read after it (for those set in targets).</param>
    /// <param name="restore">Whether to restore first, for a project with references.</param>
    public static Evaluation Evaluate(string project, IReadOnlyDictionary<string, string>? properties, string[] propertyNames, string[]? itemTypes = null, string? target = null, bool restore = false)
    {
        var arguments = new StringBuilder("msbuild \"").Append(project).Append("\" -nologo");
        if (restore)
            arguments.Append(" -restore");
        if (target is not null)
            arguments.Append(" -t:").Append(target);
        // Two names at least, so that the output is always JSON.
        foreach (string name in propertyNames.Length == 1 ? [propertyNames[0], "MSBuildProjectName"] : propertyNames)
            arguments.Append(" -getProperty:").Append(name);
        foreach (string item in itemTypes ?? [])
            arguments.Append(" -getItem:").Append(item);
        foreach (KeyValuePair<string, string> property in properties ?? new Dictionary<string, string>())
            arguments.Append(" \"-p:").Append(property.Key).Append('=').Append(property.Value).Append('"');

        var start = new ProcessStartInfo("dotnet", arguments.ToString())
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(project)!,
        };
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["DOTNET_NOLOGO"] = "1";
        // Each evaluation in a process of its own: the tests run several at once, and the MSBuild server and the nodes
        // a build in the same session left behind are shared.
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("dotnet " + arguments + " failed with " + process.ExitCode + ":\n" + output + error);
        int json = output.IndexOf('{');
        return new Evaluation(JsonDocument.Parse(output[json..]));
    }

    // The binaries usually lie in the repository's artifacts directory; where they do not (a container build with its
    // own ArtifactsPath), this source file's own path, fixed at compile time, leads to the repository.
    private static string FindRoot([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        foreach (string? start in new[] { AppContext.BaseDirectory, Path.GetDirectoryName(source) })
        {
            for (string? directory = start; directory is not null; directory = Path.GetDirectoryName(directory))
            {
                if (File.Exists(Path.Combine(directory, "Fuju.slnx")))
                    return directory;
            }
        }

        throw new InvalidOperationException("The repository was not found above the test binaries or the test sources.");
    }

    private static string CreateScratch()
    {
        string directory = Path.Combine(Path.GetTempPath(), "fuju-packaging-tests-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        // macOS links /var to /private/var. MSBuild and NuGet resolve the link, so start from the path they report.
        if (directory.StartsWith("/var/", StringComparison.Ordinal) && Directory.Exists("/private/var"))
            directory = "/private" + directory;
        Directory.CreateDirectory(directory);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
            }
        };
        return directory;
    }
}

internal sealed class Evaluation(JsonDocument document)
{
    public string Property(string name) =>
        document.RootElement.GetProperty("Properties").GetProperty(name).GetString() ?? "";

    /// <summary>The identities of the items of a type, each with the metadata asked for ("Include|Version").</summary>
    public List<string> Items(string type, string? metadata = null)
    {
        var result = new List<string>();
        foreach (JsonElement item in document.RootElement.GetProperty("Items").GetProperty(type).EnumerateArray())
        {
            string identity = item.GetProperty("Identity").GetString() ?? "";
            result.Add(metadata is null ? identity : identity + "|" + (item.TryGetProperty(metadata, out JsonElement value) ? value.GetString() : ""));
        }

        return result;
    }
}
