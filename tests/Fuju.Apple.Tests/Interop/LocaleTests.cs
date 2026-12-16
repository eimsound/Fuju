using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.Typography.Interop;

namespace Fuju.Apple.Tests.Interop;

[TestClass]
public sealed unsafe partial class LocaleTests
{
    [TestMethod]
    public void TheBundlesDevelopmentLanguageDoesNotGiveAChineseRegionAmericanDates()
    {
        // The same user's regional locale can be zh_CN in a tool and en_CN in a packaged application.
        void* identifier = CF.CreateString("en_CN");
        void* current = CFLocaleCreate(null, identifier);
        try
        {
            Assert.IsTrue(current != null);
            UiLocale locale = AppleLocale.Read(current, ["zh-Hans-CN", "en"]);
            var day = new DateOnly(2026, 4, 3);
            Assert.AreEqual("2026年4月3日", locale.Dates.LongDate(day));
            Assert.AreEqual("2026/4/3", locale.Dates.ShortDate(day));
            Assert.AreEqual("2026/4/3", locale.WithLanguage("en").Dates.ShortDate(day));
            Assert.AreEqual("03/04/2026", locale.WithRegion("en-GB").Dates.ShortDate(day));
        }
        finally
        {
            if (current != null)
                CoreFoundation.CFRelease(current);
            CoreFoundation.CFRelease(identifier);
        }
    }

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void* CFLocaleCreate(void* allocator, void* identifier);
}
