using System.Diagnostics;
using Fuju.Linux.Typography;
using Fuju.Linux.Typography.Interop;

namespace Fuju.Linux.Tests.Typography;

[TestClass]
public sealed class FontconfigTests
{
    private const string Child = "FUJU_TEST_FONTCONFIG";

    [TestMethod]
    public void ConcurrentFirstUsePublishesAllSymbolsOrTheLoadError()
    {
        // Other tests may already have opened fontconfig. Each outcome needs a fresh process.
        if (Environment.GetEnvironmentVariable(Child) is not { } mode)
        {
            RunChild(null);
            DirectoryInfo directory = Directory.CreateTempSubdirectory();
            try
            {
                // Shadow the system library with an invalid file so dlopen fails.
                File.WriteAllBytes(Path.Combine(directory.FullName, Fontconfig.Library), []);
                RunChild(directory.FullName);
            }
            finally
            {
                directory.Delete(true);
            }
            return;
        }

        using var start = new Barrier(2);
        string? Open()
        {
            start.SignalAndWait();
            using var text = new LinuxTextSystem();
            if (text.UnavailableReason is null)
                Assert.IsNotEmpty(text.FamilyOf(default));
            return text.UnavailableReason;
        }

        string? other = null;
        var thread = new Thread(() => other = Open());
        thread.Start();
        string? reason = Open();
        thread.Join();

        if (mode == "installed")
            Assert.IsNull(reason);
        else
        {
            Assert.IsNotNull(reason);
            Assert.Contains(Fontconfig.Library, reason);
        }
        Assert.AreSame(reason, other);
        using var later = new LinuxTextSystem();
        Assert.AreSame(reason, later.UnavailableReason);
    }

    private static void RunChild(string? directory)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true };
        if (Path.GetFileName(info.FileName) == "dotnet")
            info.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        info.ArgumentList.Add("--filter");
        info.ArgumentList.Add($"FullyQualifiedName~{nameof(ConcurrentFirstUsePublishesAllSymbolsOrTheLoadError)}");
        info.Environment[Child] = directory is null ? "installed" : "missing";
        if (directory is not null)
        {
            string? path = Environment.GetEnvironmentVariable("LD_LIBRARY_PATH");
            info.Environment["LD_LIBRARY_PATH"] = string.IsNullOrEmpty(path) ? directory : directory + ":" + path;
        }

        using var process = Process.Start(info)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(30_000))
        {
            process.Kill();
            Assert.Fail("Timed out opening fontconfig.");
        }
        Assert.AreEqual(0, process.ExitCode, output.GetAwaiter().GetResult());
    }
}
