namespace Fuju.Tests.Async;

/// <summary>
/// Runs around every test in the assembly: each starts with no UI dispatcher, no application error
/// handler and no synchronization context, and with the test's thread as the UI thread, so that the
/// development-time threading check is active in every test.
/// </summary>
[TestClass]
public sealed class TestFixture
{
    [GlobalTestInitialize]
    public static void BeforeEachTest(TestContext context)
    {
        _ = context;
        Reset();
        ThreadAccess.Claim();
    }

    [GlobalTestCleanup]
    public static void AfterEachTest(TestContext context)
    {
        _ = context;
        Reset();
    }

    private static void Reset()
    {
        UIDispatcher.Reset();
        Fuju.Imaging.ImageCache.Reset();
        AsyncErrors.Handler = null;
        ThreadAccess.Restore(0);
        SynchronizationContext.SetSynchronizationContext(null);
    }
}
