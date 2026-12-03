using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The event loop, <see cref="WindowsPlatform.Quit"/>, <see cref="WindowsPlatform.Post"/>, error handling
/// and threading, without windows. These run in session 0 as well: the platform's message-only window works
/// on any window station.
/// </summary>
[TestClass]
public sealed class PlatformTests
{
    [TestMethod]
    public void QuitFromACallbackEndsRunAndRunCanBeCalledAgain()
    {
        int ready = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Loop.Run(platform, () =>
            {
                ready++;
                platform.Quit();
            });
            Timer? later = null;
            Loop.Run(platform, () =>
            {
                ready++;
                later = Loop.After(platform, 50, platform.Quit);
            });
            later?.Dispose();
        });
        Assert.AreEqual(2, ready);
    }

    [TestMethod]
    public void PostedActionsRunOnTheUiThreadInOrder()
    {
        const int perThread = 500;
        List<int> order = [];
        bool allOnUiThread = true;
        bool ranInline = false;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            int uiThread = Environment.CurrentManagedThreadId;
            int finishedThreads = 0;
            Loop.Run(platform, () =>
            {
                // From the UI thread: deferred, never inline.
                platform.Post(() => ranInline = false);
                ranInline = true;

                // From two background threads: each thread's actions keep their order.
                for (int t = 0; t < 2; t++)
                {
                    int thread = t;
                    new Thread(() =>
                    {
                        for (int i = 0; i < perThread; i++)
                        {
                            int value = thread * perThread + i;
                            platform.Post(() =>
                            {
                                allOnUiThread &= Environment.CurrentManagedThreadId == uiThread;
                                order.Add(value);
                            });
                        }
                        platform.Post(() =>
                        {
                            if (++finishedThreads == 2)
                                platform.Quit();
                        });
                    }).Start();
                }
            });
        });

        Assert.IsFalse(ranInline, "the action posted from the UI thread ran after Post returned");
        Assert.IsTrue(allOnUiThread);
        Assert.HasCount(2 * perThread, order);
        for (int t = 0; t < 2; t++)
        {
            int previous = -1;
            foreach (int value in order)
            {
                if (value / perThread != t)
                    continue;
                Assert.IsTrue(value > previous, "actions from one thread run in the order they were posted");
                previous = value;
            }
        }
    }

    [TestMethod]
    public void ManyActionsPostedAtOnceAllRun()
    {
        // Far more than the 10,000 posted messages a thread's queue may hold: Post sends one message per batch.
        const int count = 50_000;
        int ran = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Loop.Run(platform, () =>
            {
                Thread poster = new(() =>
                {
                    for (int i = 0; i < count; i++)
                        platform.Post(() => ran++);
                    platform.Post(platform.Quit);
                });
                poster.Start();
            });
        });
        Assert.AreEqual(count, ran);
    }
}
