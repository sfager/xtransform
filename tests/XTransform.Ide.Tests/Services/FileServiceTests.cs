using System.IO;
using System.Text;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class FileServiceTests
{
    private string _directory = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "xtide-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    private static byte[] Bytes(Encoding encoding, string text)
    {
        byte[] preamble = encoding.GetPreamble();
        byte[] body = encoding.GetBytes(text);
        byte[] all = new byte[preamble.Length + body.Length];
        preamble.CopyTo(all, 0);
        body.CopyTo(all, preamble.Length);
        return all;
    }

    [TestCase("utf8bom", true)]
    [TestCase("utf8", false)]
    [TestCase("utf16le", true)]
    [TestCase("utf16be", true)]
    [TestCase("utf32le", true)]
    public void Read_EncodedFile_ReturnsTextWithoutBomAndDetectedEncoding(string kind, bool hasPreamble)
    {
        // Arrange
        Encoding encoding = kind switch
        {
            "utf8bom" => new UTF8Encoding(true),
            "utf8" => new UTF8Encoding(false),
            "utf16le" => new UnicodeEncoding(false, true),
            "utf16be" => new UnicodeEncoding(true, true),
            _ => new UTF32Encoding(false, true),
        };
        string path = Path.Combine(_directory, kind + ".xml");
        File.WriteAllBytes(path, Bytes(encoding, "<r>caf\u00e9 \u20ac</r>"));

        // Act
        FileContent content = new FileService().Read(path);

        // Assert
        Assert.That(content.Text, Is.EqualTo("<r>caf\u00e9 \u20ac</r>"));
        Assert.That(content.Encoding.GetPreamble().Length > 0, Is.EqualTo(hasPreamble));
        Assert.That(content.Encoding.CodePage, Is.EqualTo(encoding.CodePage));
    }

    [Test]
    public void Write_AfterRead_KeepsTheFilesBytesIdentical()
    {
        // Arrange
        string path = Path.Combine(_directory, "roundtrip.xml");
        byte[] original = Bytes(new UTF8Encoding(true), "<r>\u00e9</r>");
        File.WriteAllBytes(path, original);
        FileService service = new FileService();
        FileContent content = service.Read(path);

        // Act
        service.Write(path, content.Text, content.Encoding);

        // Assert
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
    }

    [Test]
    public void Read_MissingFile_ThrowsIOException()
    {
        // Arrange / Act / Assert
        Assert.Throws<FileNotFoundException>(() => new FileService().Read(Path.Combine(_directory, "nope.xml")));
    }
}
