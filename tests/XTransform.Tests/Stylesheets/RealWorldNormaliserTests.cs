using NUnit.Framework;

namespace XTransform.Tests.Stylesheets;

[TestFixture]
internal sealed class RealWorldNormaliserTests
{
    private static string Normalise(string text) => RealWorldNormaliser.Normalise(text, renumberGeneratedIds: true);

    [TestCase("<a x=\"1\" y=\"2\"/>", "<a y=\"2\" x=\"1\" />")]
    [TestCase("<a xmlns:p=\"u\" b=\"1\"/>", "<a b=\"1\" xmlns:p=\"u\"/>")]
    [TestCase("<META http-equiv=\"Content-Type\" content=\"text/html; charset=utf-8\">", "<meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\">")]
    [TestCase("<?xml version=\"1.0\" encoding=\"utf-8\"?><r/>", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><r/>")]
    [TestCase("<r>&#8220;a&#x201C;</r>", "<r>\u201Ca\u201C</r>")]
    [TestCase("<r>a\r\nb</r>", "<r>a\nb</r>")]
    public void Normalise_TwoSpellingsOfTheSameOutput_GiveTheSameText(string one, string other)
    {
        // Arrange / Act
        string first = Normalise(one);
        string second = Normalise(other);

        // Assert
        Assert.That(first, Is.EqualTo(second));
    }

    [Test]
    public void Normalise_GeneratedIdsOfTwoProcessors_AreRenamedByFirstOccurrence()
    {
        // Arrange
        string ours = "<a name=\"d1n63\"/><b href=\"#ftn.d1n63\"/><c name=\"d1n66\"/>";
        string reference = "<a name=\"ID0EYB\"/><b href=\"#ftn.ID0EYB\"/><c name=\"ID0E1B\"/>";

        // Act / Assert
        Assert.That(Normalise(ours), Is.EqualTo(Normalise(reference)));
    }
    [Test]
    public void Normalise_IgnoringIndentation_DropsWhitespaceOnlyTextBetweenTags()
    {
        // Arrange / Act
        string indented = RealWorldNormaliser.Normalise("<a>\n  <b/>\n  <!--c-->\n</a>", false, ignoreIndentation: true);
        string compact = RealWorldNormaliser.Normalise("<a><b/><!--c--></a>", false, ignoreIndentation: true);
        string text = RealWorldNormaliser.Normalise("<a> x </a>", false, ignoreIndentation: true);

        // Assert: only whitespace-only text goes; text with content keeps its spaces.
        Assert.That(indented, Is.EqualTo(compact));
        Assert.That(text, Is.EqualTo("<a> x </a>"));
    }


    [TestCase("<a>x</a>", "<a>y</a>")]
    [TestCase("<a b=\"1\"/>", "<a b=\"2\"/>")]
    [TestCase("<a/>", "<b/>")]
    [TestCase("<a name=\"d1n1\"/><b name=\"d1n1\"/>", "<a name=\"d1n1\"/><b name=\"d1n2\"/>")]
    [TestCase("<r>&lt;</r>", "<r>&amp;</r>")]
    public void Normalise_RealDifferences_StayDifferent(string one, string other)
    {
        // Arrange / Act
        string first = Normalise(one);
        string second = Normalise(other);

        // Assert
        Assert.That(first, Is.Not.EqualTo(second));
    }
}
