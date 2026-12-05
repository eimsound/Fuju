using Fuju.Input;

namespace Fuju.Tests.Input;

/// <summary>The window of text read for an input method (Android, Windows reconversion, Linux surrounding text) holds whole characters.</summary>
[TestClass]
public sealed class WholeCharactersTests
{
    [TestMethod]
    public void AReadThatCutsASurrogatePairAtEitherEndLeavesTheHalfOut()
    {
        // "a👍b👍c", read from 2 to 5: the low half of the first emoji, "b", and the high half of the second.
        const string text = "a\U0001F44Db\U0001F44Dc";
        Assert.AreEqual((1, 2), WholeCharacters.Trim(text.AsSpan(2, 3), 2, text.Length));
        Assert.AreEqual((0, 7), WholeCharacters.Trim(text, 0, text.Length), "the whole text is kept");
    }
}
