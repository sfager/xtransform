using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

// What the preview may read from disk: only images, styles and fonts, only below the stylesheet's or the source's folder.
[TestFixture]
internal sealed class HtmlPreviewLocalFilesTests
{
    private const string Host = "https://xtransform-preview.invalid/";

    private string _root = null!;
    private string _stylesheetFolder = null!;
    private string _sourceFolder = null!;
    private string _outside = null!;
    private List<string> _folders = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "xt-preview-" + Path.GetRandomFileName());
        _stylesheetFolder = Path.Combine(_root, "style");
        _sourceFolder = Path.Combine(_root, "source");
        _outside = Path.Combine(_root, "outside");
        Directory.CreateDirectory(Path.Combine(_stylesheetFolder, "img"));
        Directory.CreateDirectory(_sourceFolder);
        Directory.CreateDirectory(_outside);
        File.WriteAllText(Path.Combine(_stylesheetFolder, "logo.png"), "stylesheet logo");
        File.WriteAllText(Path.Combine(_stylesheetFolder, "site.CSS"), "body{}");
        File.WriteAllText(Path.Combine(_stylesheetFolder, "my pic.jpg"), "pic");
        File.WriteAllText(Path.Combine(_stylesheetFolder, "img", "a.svg"), "<svg/>");
        File.WriteAllText(Path.Combine(_stylesheetFolder, "page.html"), "<html/>");
        File.WriteAllText(Path.Combine(_stylesheetFolder, "script.js"), "x");
        File.WriteAllText(Path.Combine(_stylesheetFolder, "noext"), "x");
        File.WriteAllText(Path.Combine(_sourceFolder, "logo.png"), "source logo");
        File.WriteAllText(Path.Combine(_sourceFolder, "only-here.gif"), "gif");
        File.WriteAllText(Path.Combine(_outside, "secret.png"), "secret");
        _folders = new List<string> { _stylesheetFolder, _sourceFolder };
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    private string? Resolve(string relative) => HtmlPreviewPolicy.ResolveLocalFile(_folders, Host + relative);

    [Test]
    public void ResolveLocalFile_FileInTheFirstFolder_IsFoundThereEvenIfTheSecondHasOneToo()
    {
        // Arrange / Act
        string? path = Resolve("logo.png");

        // Assert
        Assert.That(path, Is.EqualTo(Path.Combine(_stylesheetFolder, "logo.png")));
    }

    [Test]
    public void ResolveLocalFile_FileOnlyInTheSecondFolder_IsFoundThere()
    {
        // Arrange / Act / Assert
        Assert.That(Resolve("only-here.gif"), Is.EqualTo(Path.Combine(_sourceFolder, "only-here.gif")));
    }

    [TestCase("img/a.svg")]
    [TestCase("img%2Fa.svg")]
    [TestCase("my%20pic.jpg")]
    [TestCase("logo.png?x=1")]
    [TestCase("logo.png#frag")]
    [TestCase("site.css")]
    public void ResolveLocalFile_ReasonableAddress_IsFound(string relative)
    {
        // Arrange / Act / Assert
        Assert.That(Resolve(relative), Is.Not.Null);
    }

    [TestCase("../outside/secret.png")]
    [TestCase("%2e%2e/outside/secret.png")]
    [TestCase("..%5Coutside%5Csecret.png")]
    [TestCase("img/../../outside/secret.png")]
    [TestCase("img/%2e%2e/%2e%2e/outside/secret.png")]
    [TestCase("C:/Windows/win.ini")]
    [TestCase("C%3A/x.png")]
    [TestCase("%5C%5Cserver%5Cshare%5Cx.png")]
    [TestCase("a:b.png")]
    [TestCase("logo.png%00.txt")]
    [TestCase("logo.png%00")]
    [TestCase("")]
    [TestCase("img/")]
    [TestCase("nothere.png")]
    public void ResolveLocalFile_AddressThatLeavesTheFolderOrIsOdd_IsRefused(string relative)
    {
        // Arrange / Act / Assert
        Assert.That(Resolve(relative), Is.Null);
    }

    [TestCase("page.html")]
    [TestCase("script.js")]
    [TestCase("noext")]
    public void ResolveLocalFile_KindThatIsNotAnImageStyleOrFont_IsRefused(string relative)
    {
        // Arrange / Act / Assert
        Assert.That(Resolve(relative), Is.Null);
    }

    [TestCase("https://other.example/logo.png")]
    [TestCase("http://xtransform-preview.invalid/logo.png")]
    [TestCase("file:///C:/x.png")]
    [TestCase("not a uri")]
    public void ResolveLocalFile_NotThePrivateAddress_IsRefused(string uri)
    {
        // Arrange / Act / Assert
        Assert.That(HtmlPreviewPolicy.ResolveLocalFile(_folders, uri), Is.Null);
    }

    [Test]
    public void ResolveLocalFile_NoFolders_FindsNothing()
    {
        // Arrange / Act / Assert
        Assert.That(HtmlPreviewPolicy.ResolveLocalFile(new List<string>(), Host + "logo.png"), Is.Null);
    }

    [Test]
    public void ResolveLocalFile_FileOverTheSizeLimit_IsRefused()
    {
        // Arrange
        string big = Path.Combine(_stylesheetFolder, "big.png");
        using (FileStream stream = File.Create(big))
        {
            stream.SetLength(HtmlPreviewPolicy.MaxLocalFileBytes + 1);
        }

        // Act / Assert
        Assert.That(Resolve("big.png"), Is.Null);
    }

    [Test]
    public void ResolveLocalFile_LinkPointingOutsideTheFolder_IsRefused()
    {
        // Arrange
        string link = Path.Combine(_stylesheetFolder, "linked.png");
        string target = Path.Combine(_outside, "secret.png");
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (IOException)
        {
            Assert.Ignore("Symbolic links cannot be created here.");
        }
        catch (System.UnauthorizedAccessException)
        {
            Assert.Ignore("Symbolic links cannot be created here.");
        }

        // Act / Assert
        Assert.That(Resolve("linked.png"), Is.Null);
    }

    [Test]
    public void ResolveLocalFile_LinkedFolderPointingOutside_IsRefused()
    {
        // Arrange
        string link = Path.Combine(_stylesheetFolder, "linkdir");
        try
        {
            Directory.CreateSymbolicLink(link, _outside);
        }
        catch (IOException)
        {
            Assert.Ignore("Symbolic links cannot be created here.");
        }
        catch (System.UnauthorizedAccessException)
        {
            Assert.Ignore("Symbolic links cannot be created here.");
        }

        // Act / Assert
        Assert.That(Resolve("linkdir/secret.png"), Is.Null);
    }

    [TestCase("a.PNG", "image/png")]
    [TestCase("a.jpg", "image/jpeg")]
    [TestCase("a.jpeg", "image/jpeg")]
    [TestCase("a.gif", "image/gif")]
    [TestCase("a.webp", "image/webp")]
    [TestCase("a.svg", "image/svg+xml")]
    [TestCase("a.css", "text/css")]
    [TestCase("a.woff2", "font/woff2")]
    [TestCase("a.ttf", "font/ttf")]
    [TestCase("a.html", null)]
    [TestCase("a.js", null)]
    [TestCase("a.xml", null)]
    [TestCase("a", null)]
    public void MimeTypeOf_File_OnlyImagesStylesAndFontsHaveOne(string name, string? expected)
    {
        // Arrange / Act / Assert
        Assert.That(HtmlPreviewPolicy.MimeTypeOf(name), Is.EqualTo(expected));
    }

    [TestCase("https://xtransform-preview.invalid/", true)]
    [TestCase("https://xtransform-preview.invalid/#top", true)]
    [TestCase("https://xtransform-preview.invalid/logo.png", false)]
    [TestCase("https://xtransform-preview.invalid/?x=1", false)]
    [TestCase("https://xtransform-preview.invalid.evil.example/", false)]
    public void IsNavigationAllowed_PrivateAddress_OnlyThePageItselfPasses(string uri, bool expected)
    {
        // Arrange / Act / Assert
        Assert.That(HtmlPreviewPolicy.IsNavigationAllowed(uri), Is.EqualTo(expected));
    }
}
