using Fuju.Fluent;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class PersonPictureTests
{
    [TestMethod]
    public void InitialsAreWholeCharacters()
    {
        const string family = "\U0001F468\u200D\U0001F469\u200D\U0001F467";
        Assert.AreEqual("AL", PersonPictureNode.ExtractInitials("ada lovelace"));
        Assert.AreEqual("\U00010400\U00010401", PersonPictureNode.ExtractInitials("\U00010428x \U00010429y"), "a letter outside the BMP, upper-cased");
        Assert.AreEqual("E\u0301L", PersonPictureNode.ExtractInitials("e\u0301mile laurent"), "a letter keeps its accent");
        Assert.AreEqual(family, PersonPictureNode.ExtractInitials(family), "an emoji sequence whole");
    }
}
