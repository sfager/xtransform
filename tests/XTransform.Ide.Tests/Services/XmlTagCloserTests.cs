using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class XmlTagCloserTests
{
    [TestCase("<item", "</item>")]
    [TestCase("<root><item id=\"1\"", "</item>")]
    [TestCase("<xsl:template match=\"/\"", "</xsl:template>")]
    [TestCase("<a-b.c", "</a-b.c>")]
    [TestCase("text <p class='x'", "</p>")]
    public void GetClosingTag_StartTag_ReturnsMatchingEndTag(string before, string expected)
    {
        // Arrange / Act
        string? result = XmlTagCloser.GetClosingTag(before);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("</item")]
    [TestCase("<item/")]
    [TestCase("<br /")]
    [TestCase("<!-- comment")]
    [TestCase("<?xml version=\"1.0\"?")]
    [TestCase("<!DOCTYPE a")]
    [TestCase("<a href=\"x>y")]
    [TestCase("<a href='x")]
    [TestCase("no tag here")]
    [TestCase("<")]
    [TestCase("")]
    public void GetClosingTag_NotAStartTag_ReturnsNull(string before)
    {
        // Arrange / Act
        string? result = XmlTagCloser.GetClosingTag(before);

        // Assert
        Assert.That(result, Is.Null);
    }
}
