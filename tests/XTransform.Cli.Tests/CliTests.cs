using System.IO;
using NUnit.Framework;

namespace XTransform.Cli.Tests;

[TestFixture]
public class CliTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" version=\"2.0\"";

    private string _dir = string.Empty;

    [SetUp]
    public void CreateDirectory()
    {
        _dir = Path.Combine(Path.GetTempPath(), "xtransform-cli-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_dir);
    }

    [TearDown]
    public void DeleteDirectory() => Directory.Delete(_dir, recursive: true);

    private string Write(string name, string content)
    {
        string path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return name;
    }

    private string Sheet(string body, string attributes = "") =>
        Write("style.xsl", "<xsl:stylesheet " + Xsl + " " + attributes + ">" + body + "</xsl:stylesheet>");

    private CliResult Run(string? stdin, params string[] args) => CliProcess.Run(_dir, stdin, args);

    // ── Help, version and the command line ─────────────────────────────────

    [Test]
    public void Run_NoArguments_PrintsUsageToStderrAndExitsWithUsageCode()
    {
        // Act
        CliResult result = Run(null);

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(2));
        Assert.That(result.Stderr, Does.Contain("Usage: xtransform"));
        Assert.That(result.Stdout, Is.Empty);
    }

    [TestCase("--help")]
    [TestCase("-h")]
    [TestCase("-?")]
    public void Run_HelpOption_PrintsUsageToStdoutAndSucceeds(string option)
    {
        // Act
        CliResult result = Run(null, option);

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout, Does.Contain("Usage: xtransform"));
        Assert.That(result.Stdout, Does.Contain("Exit codes"));
        Assert.That(result.Stderr, Is.Empty);
    }

    [Test]
    public void Run_VersionOption_PrintsTheToolVersion()
    {
        // Act
        CliResult result = Run(null, "--version");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout.Trim(), Does.Match(@"^xtransform \d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$"));
    }

    [TestCase("-bogus", "Unknown option '-bogus'")]
    [TestCase("notAParameter", "a stylesheet parameter is written name=value")]
    [TestCase("-s:", "needs a value")]
    public void Run_BadArgument_ExitsWithUsageCodeAndNamesTheArgument(string argument, string expected)
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"/>");

        // Act
        CliResult result = Run(null, "-xsl:style.xsl", argument);

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(2));
        Assert.That(result.Stderr, Does.Contain(expected));
        Assert.That(result.Stdout, Is.Empty);
    }

    [Test]
    public void Run_NoStylesheet_ExitsWithUsageCode()
    {
        // Act
        CliResult result = Run(null, "-s:in.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(2));
        Assert.That(result.Stderr, Does.Contain("-xsl:<file>"));
    }

    [Test]
    public void Run_NeitherSourceNorInitialTemplate_ExitsWithUsageCode()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"/>");

        // Act
        CliResult result = Run(null, "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(2));
        Assert.That(result.Stderr, Does.Contain("-s:<file> or -it:<name>"));
    }

    [Test]
    public void Run_OptionGivenTwice_ExitsWithUsageCode()
    {
        // Act
        CliResult result = Run(null, "-xsl:a.xsl", "-xsl:b.xsl", "-s:in.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(2));
        Assert.That(result.Stderr, Does.Contain("given more than once"));
    }

    // ── Transformations ────────────────────────────────────────────────────

    [Test]
    public void Run_SourceAndStylesheet_WritesTheResultToStdout()
    {
        // Arrange
        Sheet("<xsl:output method=\"text\"/><xsl:template match=\"/\"><xsl:value-of select=\"count(//i)\"/></xsl:template>");
        Write("in.xml", "<r><i/><i/><i/></r>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout, Is.EqualTo("3"));
        Assert.That(result.Stderr, Is.Empty);
    }

    [Test]
    public void Run_OutputOption_WritesTheFileAndNothingToStdout()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"><out><xsl:value-of select=\"name(*)\"/></out></xsl:template>", "");
        Write("in.xml", "<root/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-o:out.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout, Is.Empty);
        Assert.That(File.ReadAllText(Path.Combine(_dir, "out.xml")), Does.Contain("<out>root</out>"));
    }

    [Test]
    public void Run_SourceFromStandardInput_TransformsIt()
    {
        // Arrange
        Sheet("<xsl:output method=\"text\"/><xsl:template match=\"/\"><xsl:value-of select=\"/r/@v\"/></xsl:template>");

        // Act
        CliResult result = Run("<r v=\"from-stdin\"/>", "-s:-", "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout, Is.EqualTo("from-stdin"));
    }

    [Test]
    public void Run_Parameter_IsConvertedToTheDeclaredType()
    {
        // Arrange: the value is untyped, so as="xs:integer" makes 5 + 5 work.
        Sheet(
            "<xsl:param name=\"n\" as=\"xs:integer\" select=\"1\"/><xsl:output method=\"text\"/>" +
            "<xsl:template match=\"/\"><xsl:value-of select=\"$n + 5\"/></xsl:template>",
            "xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "n=5");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout, Is.EqualTo("10"));
    }

    [Test]
    public void Run_ParameterInClarkNotation_SetsTheNamespacedParameter()
    {
        // Arrange
        Sheet(
            "<xsl:param name=\"p:v\" select=\"'default'\"/><xsl:output method=\"text\"/>" +
            "<xsl:template match=\"/\"><xsl:value-of select=\"$p:v\"/></xsl:template>",
            "xmlns:p=\"urn:p\"");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "{urn:p}v=given");

        // Assert
        Assert.That(result.Stdout, Is.EqualTo("given"));
    }

    [Test]
    public void Run_ParameterTheStylesheetDoesNotDeclare_ExitsWithUsageCode()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"/>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "typo=1");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(2));
        Assert.That(result.Stderr, Does.Contain("declares no parameter named 'typo'"));
    }

    [Test]
    public void Run_InitialTemplate_RunsWithoutASourceDocument()
    {
        // Arrange
        Sheet("<xsl:output method=\"text\"/><xsl:template name=\"start\">started</xsl:template>");

        // Act
        CliResult result = Run(null, "-xsl:style.xsl", "-it:start");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout, Is.EqualTo("started"));
    }

    [Test]
    public void Run_InitialTemplateInClarkNotation_FindsTheNamespacedTemplate()
    {
        // Arrange
        Sheet("<xsl:output method=\"text\"/><xsl:template name=\"p:start\">namespaced</xsl:template>", "xmlns:p=\"urn:p\"");

        // Act
        CliResult result = Run(null, "-xsl:style.xsl", "-it:{urn:p}start");

        // Assert
        Assert.That(result.Stdout, Is.EqualTo("namespaced"));
    }

    [Test]
    public void Run_UnknownInitialTemplate_ExitsWithErrorCodeAndTheSpecCode()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"/>");

        // Act
        CliResult result = Run(null, "-xsl:style.xsl", "-it:nope");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(1));
        Assert.That(result.Stderr, Does.Contain("XTDE0040"));
    }

    [Test]
    public void Run_InitialMode_AppliesTemplatesInThatMode()
    {
        // Arrange
        Sheet(
            "<xsl:output method=\"text\"/>" +
            "<xsl:template match=\"/\">default</xsl:template>" +
            "<xsl:template match=\"/\" mode=\"other\">other</xsl:template>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-im:other");

        // Assert
        Assert.That(result.Stdout, Is.EqualTo("other"));
    }

    [Test]
    public void Run_ResultDocument_IsWrittenNextToTheOutputFile()
    {
        // Arrange
        Directory.CreateDirectory(Path.Combine(_dir, "out"));
        Sheet(
            "<xsl:template match=\"/\"><main/><xsl:result-document href=\"second.xml\"><second/></xsl:result-document></xsl:template>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-o:out/main.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(File.ReadAllText(Path.Combine(_dir, "out", "second.xml")), Does.Contain("<second"));
        Assert.That(File.ReadAllText(Path.Combine(_dir, "out", "main.xml")), Does.Contain("<main"));
    }

    [Test]
    public void Run_XslMessage_GoesToStderrAndTheRunSucceeds()
    {
        // Arrange
        Sheet("<xsl:output method=\"text\"/><xsl:template match=\"/\"><xsl:message>careful</xsl:message>done</xsl:template>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stdout, Is.EqualTo("done"));
        Assert.That(result.Stderr, Does.Contain("careful"));
    }

    [Test]
    public void Run_TerminatingMessage_ExitsWithErrorCodeAndWritesNoOutput()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\">before<xsl:message terminate=\"yes\">stop here</xsl:message></xsl:template>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-o:out.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(1));
        Assert.That(result.Stderr, Does.Contain("stop here"));
        Assert.That(result.Stderr, Does.Contain("XTMM9000"));
        Assert.That(File.Exists(Path.Combine(_dir, "out.xml")), Is.False);
    }

    // ── Errors follow the error model ──────────────────────────────────────

    [Test]
    public void Run_StaticError_ListsEachErrorWithFileLineAndCode()
    {
        // Arrange
        Write("style.xsl", "<xsl:stylesheet " + Xsl + ">\n  <xsl:template match=\"/\">\n    <xsl:bogus/>\n  </xsl:template>\n</xsl:stylesheet>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(1));
        Assert.That(result.Stderr, Does.Contain("style.xsl(3,"));
        Assert.That(result.Stderr, Does.Contain("error XTSE0010"));
        Assert.That(result.Stdout, Is.Empty);
    }

    [Test]
    public void Run_DynamicError_ExitsWithErrorCodeAndTheSpecCode()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"><xsl:value-of select=\"xs:integer('abc')\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/></xsl:template>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-o:out.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(1));
        Assert.That(result.Stderr, Does.Contain("error FORG0001"));
        Assert.That(result.Stdout, Is.Empty);
        Assert.That(File.Exists(Path.Combine(_dir, "out.xml")), Is.False);
    }

    [Test]
    public void Run_FailedRun_LeavesAnExistingOutputFileUntouched()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"><xsl:message terminate=\"yes\">no</xsl:message></xsl:template>");
        Write("in.xml", "<r/>");
        Write("out.xml", "previous");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-o:out.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(1));
        Assert.That(File.ReadAllText(Path.Combine(_dir, "out.xml")), Is.EqualTo("previous"));
    }

    [Test]
    public void Run_SourceThatIsNotWellFormed_ExitsWithErrorCode()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"/>");
        Write("in.xml", "<r><unclosed></r>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(1));
        Assert.That(result.Stderr, Does.Contain("error"));
    }

    [Test]
    public void Run_MissingSourceFile_ExitsWithIoCode()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"/>");

        // Act
        CliResult result = Run(null, "-s:absent.xml", "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(3));
        Assert.That(result.Stderr, Does.Contain("absent.xml"));
    }

    [Test]
    public void Run_MissingStylesheetFile_ExitsWithIoCode()
    {
        // Arrange
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:absent.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(3));
        Assert.That(result.Stderr, Does.Contain("absent.xsl"));
    }

    [Test]
    public void Run_UnwritableOutput_ExitsWithIoCode()
    {
        // Arrange
        Sheet("<xsl:template match=\"/\"><x/></xsl:template>");
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-o:no-such-directory/out.xml");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(3));
    }

    // ── Warnings and options ───────────────────────────────────────────────

    private const string WarningBody =
        "<xsl:strip-space elements=\"a\"/><xsl:preserve-space elements=\"a\"/><xsl:template match=\"/\"/>";

    [Test]
    public void Run_CompileWarning_IsWrittenToStderrAndTheRunSucceeds()
    {
        // Arrange
        Sheet(WarningBody);
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stderr, Does.Contain("warning XTRE0270"));
    }

    [Test]
    public void Run_QuietOption_SuppressesWarnings()
    {
        // Arrange
        Sheet(WarningBody);
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-quiet");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(0));
        Assert.That(result.Stderr, Is.Empty);
    }

    [Test]
    public void Run_WarningsAsErrorsOption_FailsOnAWarning()
    {
        // Arrange
        Sheet(WarningBody);
        Write("in.xml", "<r/>");

        // Act
        CliResult result = Run(null, "-s:in.xml", "-xsl:style.xsl", "-wx");

        // Assert
        Assert.That(result.ExitCode, Is.EqualTo(1));
        Assert.That(result.Stderr, Does.Contain("XTRE0270"));
    }

    [Test]
    public void Run_ExternalEntityInStylesheet_IsReadOnlyWithTheOption()
    {
        // Arrange
        Write("text.ent", "from the entity file");
        Write(
            "style.xsl",
            "<!DOCTYPE xsl:stylesheet [<!ENTITY e SYSTEM \"text.ent\">]>\n<xsl:stylesheet " + Xsl + "><xsl:output method=\"text\"/>" +
            "<xsl:template match=\"/\">&e;</xsl:template></xsl:stylesheet>");
        Write("in.xml", "<r/>");

        // Act
        CliResult without = Run(null, "-s:in.xml", "-xsl:style.xsl");
        CliResult with = Run(null, "-s:in.xml", "-xsl:style.xsl", "-ee");

        // Assert
        Assert.That(without.ExitCode, Is.EqualTo(0));
        Assert.That(without.Stdout, Does.Not.Contain("from the entity file"));
        Assert.That(with.ExitCode, Is.EqualTo(0));
        Assert.That(with.Stdout, Is.EqualTo("from the entity file"));
    }
}
