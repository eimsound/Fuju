using System.Globalization;

namespace Fuju.Tests.Localization;

[TestClass]
public sealed class TestCultureTests
{
    // CI's x64 run of these tests is built with culture data on and runs under a German locale, to show that Fuju's own
    // formatting and parsing ignore the culture (.github/workflows/build.yml). That run names its culture in
    // FUJU_TESTS_EXPECTED_CULTURE, and this test fails unless the tests really run in it: a run that fell back to the
    // invariant culture would otherwise pass without testing anything. Without the variable, the run is the default
    // one: culture data off, invariant culture.
    [TestMethod]
    public void TheTestsRunInTheCultureTheRunNames()
    {
        string? expected = Environment.GetEnvironmentVariable("FUJU_TESTS_EXPECTED_CULTURE");
        bool invariant = AppContext.TryGetSwitch("System.Globalization.Invariant", out bool on) && on;
        if (expected is null)
        {
            Assert.IsTrue(invariant, "Culture data is on: set FUJU_TESTS_EXPECTED_CULTURE to the culture the run is for.");
            Assert.AreEqual("", CultureInfo.CurrentCulture.Name);
        }
        else
        {
            Assert.IsFalse(invariant, "Culture data is off (InvariantGlobalization), so the run cannot be in " + expected + ".");
            Assert.AreEqual(expected, CultureInfo.CurrentCulture.Name);
        }
    }
}
