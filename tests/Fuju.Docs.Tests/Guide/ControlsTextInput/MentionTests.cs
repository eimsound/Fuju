using Fuju;
using Fuju.Testing;

namespace ControlsTextInput.Tests;

[TestClass]
public sealed class MentionTests
{
    [TestMethod]
    public void AStaleSuggestionCannotReplaceALaterQueryAndTheSentNameStillOpensTheProfile()
    {
        long opened = 0;
        Composer composer;
        InlineFragment sent;
        using (var ui = UITest.Mount(() => new Composer(id => opened = id)))
        {
            composer = ui.Find<Composer>();
            ui.Focus(composer.Box);
            ui.Type("Hi @a");
            int version = composer.Draft.Version;
            ui.Type("d");
            var ada = new Person(37, "Ada");
            Assert.IsFalse(composer.Accept(ada, 3, 5, version));
            Assert.IsTrue(composer.Accept(ada, 3, 6, composer.Draft.Version));
            sent = composer.Draft.GetFragment();
            Assert.IsTrue(composer.Draft.TryReset());
            Assert.AreEqual("Hi @Ada", sent.ToPlainText());
            Assert.AreSame(ada, sent.Segments[1].Token!.Value);
        }

        using var message = UITest.Mount(() => composer.Message(sent));
        message.Click(message.FindByText("@Ada"));
        Assert.AreEqual(37L, opened);
    }
}
