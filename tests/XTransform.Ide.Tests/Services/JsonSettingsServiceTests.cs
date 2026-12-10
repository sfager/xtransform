using System.IO;
using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class JsonSettingsServiceTests
{
    private static readonly string[] s_onlyA = { "//a" };
    private static readonly string[] s_onlyB = { "b.xsd" };

    private string _directory = null!;
    private string _path = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "xtide-settings-" + Path.GetRandomFileName());
        _path = Path.Combine(_directory, "sub", "settings.json");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void Load_NoFile_ReturnsDefaults()
    {
        // Arrange / Act
        AppSettings settings = new JsonSettingsService(_path).Load();

        // Assert
        Assert.That(settings.RecentFiles, Is.Empty);
        Assert.That(settings.WordWrap, Is.False);
        Assert.That(settings.PreviewHtml, Is.False);
        Assert.That(settings.PreviewLocalFiles, Is.True);
        Assert.That(settings.Window, Is.Null);
    }

    [Test]
    public void SaveThenLoad_RoundTripsEverythingAndCreatesTheFolder()
    {
        // Arrange
        JsonSettingsService service = new JsonSettingsService(_path);
        AppSettings settings = new AppSettings
        {
            WordWrap = true,
            PreviewHtml = true,
            PreviewLocalFiles = false,
            Window = new WindowSettings { Left = 10, Top = 20, Width = 900, Height = 600, Maximized = true },
        };
        settings.RecentFiles.Add("C:\a.xml");
        settings.XPathHistory.Add("//item");

        // Act
        service.Save(settings);
        AppSettings loaded = service.Load();

        // Assert
        Assert.That(loaded.WordWrap, Is.True);
        Assert.That(loaded.PreviewHtml, Is.True);
        Assert.That(loaded.PreviewLocalFiles, Is.False);
        Assert.That(loaded.RecentFiles, Is.EqualTo(settings.RecentFiles));
        Assert.That(loaded.XPathHistory, Is.EqualTo(settings.XPathHistory));
        Assert.That((loaded.Window!.Left, loaded.Window.Top, loaded.Window.Width, loaded.Window.Height, loaded.Window.Maximized), Is.EqualTo((10d, 20d, 900d, 600d, true)));
    }

    [Test]
    public void Save_ExistingFile_ReplacesItAndLeavesNoTempFile()
    {
        // Arrange
        JsonSettingsService service = new JsonSettingsService(_path);
        service.Save(new AppSettings { WordWrap = true });

        // Act
        service.Save(new AppSettings { WordWrap = false });

        // Assert
        Assert.That(service.Load().WordWrap, Is.False);
        Assert.That(File.Exists(_path + ".tmp"), Is.False);
    }

    [TestCase("not json at all")]
    [TestCase("")]
    [TestCase("[1,2,3]")]
    [TestCase("{\"WordWrap\": \"yes\"}")]
    public void Load_DamagedFile_ReturnsDefaultsInsteadOfThrowing(string content)
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, content);

        // Act
        AppSettings settings = new JsonSettingsService(_path).Load();

        // Assert
        Assert.That(settings.RecentFiles, Is.Empty);
    }

    [Test]
    public void Load_NullsAndBlanksInTheFile_AreRepaired()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, "{\"RecentFiles\": null, \"XPathHistory\": [\"//a\", \"\", \"  \"]}");

        // Act
        AppSettings settings = new JsonSettingsService(_path).Load();

        // Assert
        Assert.That(settings.RecentFiles, Is.Empty);
        Assert.That(settings.XPathHistory, Is.EqualTo(s_onlyA));
    }

    [Test]
    public void Load_BrokenSchemaAssignments_AreRepaired()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, "{\"SchemaAssignments\": [null, {\"Document\": \"\", \"Schemas\": [\"a.xsd\"]}, {\"Document\": \"d.xml\", \"Schemas\": null}, {\"Document\": \"e.xml\", \"Schemas\": [\" \", \"b.xsd\"]}]}");

        // Act
        AppSettings settings = new JsonSettingsService(_path).Load();

        // Assert
        Assert.That(settings.SchemaAssignments, Has.Count.EqualTo(1));
        Assert.That(settings.SchemaAssignments[0].Document, Is.EqualTo("e.xml"));
        Assert.That(settings.SchemaAssignments[0].Schemas, Is.EqualTo(s_onlyB));
    }

    [Test]
    public void Load_BrokenBreakpointSets_AreRepaired()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(
            _path,
            "{\"BreakpointSets\": [null, {\"Document\": \"\", \"Lines\": [1], \"TextHash\": \"h\"}, {\"Document\": \"a.xsl\", \"Lines\": null, \"TextHash\": \"h\"}, " +
            "{\"Document\": \"b.xsl\", \"Lines\": [1], \"TextHash\": \"\"}, {\"Document\": \"c.xsl\", \"Lines\": [0, -3], \"TextHash\": \"h\"}, {\"Document\": \"d.xsl\", \"Lines\": [0, 7], \"TextHash\": \"h\"}]}");

        // Act
        AppSettings settings = new JsonSettingsService(_path).Load();

        // Assert
        Assert.That(settings.BreakpointSets, Has.Count.EqualTo(1));
        Assert.That(settings.BreakpointSets[0].Document, Is.EqualTo("d.xsl"));
        Assert.That(settings.BreakpointSets[0].Lines, Is.EqualTo(Enumerable.Repeat(7, 1)));
    }

    [Test]
    public void Load_BreakpointConditions_AreRepaired()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(
            _path,
            "{\"BreakpointSets\": [{\"Document\": \"a.xsl\", \"Lines\": [7, 8], \"TextHash\": \"h\", \"Conditions\": {\"7\": \"a = 1\", \"8\": \"  \", \"9\": \"b\"}}, " +
            "{\"Document\": \"b.xsl\", \"Lines\": [1], \"TextHash\": \"h\", \"Conditions\": null}]}");

        // Act
        AppSettings settings = new JsonSettingsService(_path).Load();

        // Assert
        Assert.That(settings.BreakpointSets[0].Conditions, Has.Count.EqualTo(1));
        Assert.That(settings.BreakpointSets[0].Conditions[7], Is.EqualTo("a = 1"));
        Assert.That(settings.BreakpointSets[1].Conditions, Is.Empty);
    }

    [Test]
    public void Save_UnwritableLocation_DoesNotThrow()
    {
        // Arrange: a file where the folder should be
        Directory.CreateDirectory(_directory);
        string blocker = Path.Combine(_directory, "blocker");
        File.WriteAllText(blocker, "x");

        // Act / Assert
        Assert.DoesNotThrow(() => new JsonSettingsService(Path.Combine(blocker, "settings.json")).Save(new AppSettings()));
    }
}

[TestFixture]
internal sealed class ErrorLogTests
{
    [Test]
    public void Write_Exception_AppendsItsSourceAndStackAndKeepsEarlierEntries()
    {
        // Arrange
        string path = Path.Combine(Path.GetTempPath(), "xtide-log-" + Path.GetRandomFileName(), "error.log");
        ErrorLog log = new ErrorLog(path);

        try
        {
            // Act
            bool first = log.Write("UI", new System.InvalidOperationException("first problem"));
            bool second = log.Write("Task", new System.InvalidOperationException("second problem"));

            // Assert
            string text = File.ReadAllText(path);
            Assert.That(first && second, Is.True);
            Assert.That(text, Does.Contain("[UI]").And.Contain("first problem").And.Contain("[Task]").And.Contain("second problem"));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }

    [Test]
    public void Write_UnwritableLocation_ReturnsFalseInsteadOfThrowing()
    {
        // Arrange: a path whose folder is a file
        string file = Path.GetTempFileName();

        try
        {
            // Act / Assert
            Assert.That(new ErrorLog(Path.Combine(file, "error.log")).Write("UI", new System.InvalidOperationException("x")), Is.False);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
