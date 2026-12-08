using System.Xml;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class XmlFormatterTests
{
    [Test]
    public void Format_FlatText_IndentsNestedElementsByTwoSpaces()
    {
        // Arrange / Act
        string result = XmlFormatter.Format("<a><b><c/></b></a>");

        // Assert
        Assert.That(result.Replace("\r\n", "\n"), Is.EqualTo("<a>\n  <b>\n    <c />\n  </b>\n</a>"));
    }

    [Test]
    public void Format_Declaration_IsKeptOnItsOwnLine()
    {
        // Arrange / Act
        string result = XmlFormatter.Format("<?xml version=\"1.0\" encoding=\"UTF-8\"?><a><b/></a>");

        // Assert
        Assert.That(result, Does.StartWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>"));
        Assert.That(result.Replace("\r\n", "\n"), Does.Contain("\n<a>"));
    }

    [Test]
    public void Format_CommentsAndProcessingInstructions_AreKept()
    {
        // Arrange / Act
        string result = XmlFormatter.Format("<a><!-- note --><?pi data?><b/></a>");

        // Assert
        Assert.That(result, Does.Contain("<!-- note -->"));
        Assert.That(result, Does.Contain("<?pi data?>"));
    }

    [Test]
    public void Format_MixedContent_KeepsTheText()
    {
        // Arrange / Act
        string result = XmlFormatter.Format("<p>Hello <b>world</b>!</p>");

        // Assert
        Assert.That(result, Does.Contain("Hello "));
        Assert.That(result, Does.Contain("world"));
    }

    [Test]
    public void Format_AlreadyFormattedText_IsUnchanged()
    {
        // Arrange
        string once = XmlFormatter.Format("<a><b/><c/></a>");

        // Act
        string twice = XmlFormatter.Format(once);

        // Assert
        Assert.That(twice, Is.EqualTo(once));
    }

    [Test]
    public void Format_MalformedText_ThrowsXmlException()
    {
        // Arrange / Act / Assert
        Assert.Throws<XmlException>(() => XmlFormatter.Format("<a><b></a>"));
    }
}
