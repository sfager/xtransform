using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class HtmlPreviewPolicyTests
{
    [TestCase("about:blank", true)]
    [TestCase("ABOUT:blank", true)]
    [TestCase("data:text/html;charset=utf-8;base64,PGI+", true)]
    [TestCase("https://example.com/", false)]
    [TestCase("http://example.com/", false)]
    [TestCase("file:///C:/secret.txt", false)]
    [TestCase("javascript:alert(1)", false)]
    [TestCase("ftp://example.com/x", false)]
    [TestCase("", false)]
    public void IsNavigationAllowed_Address_OnlyInlineAddressesPass(string uri, bool expected)
    {
        // Arrange / Act
        bool allowed = HtmlPreviewPolicy.IsNavigationAllowed(uri);

        // Assert
        Assert.That(allowed, Is.EqualTo(expected));
    }

    [TestCase("data:image/png;base64,AAAA", true)]
    [TestCase("blob:https://x/1", true)]
    [TestCase("about:blank", true)]
    [TestCase("https://example.com/logo.png", false)]
    [TestCase("file:///C:/img.png", false)]
    [TestCase("http://127.0.0.1:8080/x.css", false)]
    public void IsResourceAllowed_Address_NothingComesFromOutside(string uri, bool expected)
    {
        // Arrange / Act
        bool allowed = HtmlPreviewPolicy.IsResourceAllowed(uri);

        // Assert
        Assert.That(allowed, Is.EqualTo(expected));
    }

    [TestCase("https://example.com/", true)]
    [TestCase("http://example.com/a?b=c", true)]
    [TestCase("file:///C:/x.exe", false)]
    [TestCase("mailto:a@b.c", false)]
    [TestCase("javascript:alert(1)", false)]
    [TestCase("not a uri", false)]
    public void CanOpenExternally_Address_OnlyWebAddresses(string uri, bool expected)
    {
        // Arrange / Act
        bool allowed = HtmlPreviewPolicy.CanOpenExternally(uri);

        // Assert
        Assert.That(allowed, Is.EqualTo(expected));
    }
}
