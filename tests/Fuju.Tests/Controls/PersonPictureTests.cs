using Fuju.Fluent;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class PersonPictureTests
{
    [TestMethod]
    public void InitialsAreWholeCodePoints()
    {
        Assert.AreEqual("AL", PersonPictureNode.ExtractInitials("ada lovelace"));
        Assert.AreEqual("\U00010400\U00010401", PersonPictureNode.ExtractInitials("\U00010428x \U00010429y"), "a letter outside the BMP, whole and upper-cased");
        Assert.AreEqual("\U0001F468", PersonPictureNode.ExtractInitials("\U0001F468‍\U0001F469"), "an emoji's first code point, no lone surrogate");
    }
}
