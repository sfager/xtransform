using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

// These run the real engine: TransformService is a thin layer over it, and its job is exactly the mapping of engine results to the IDE's.
[TestFixture]
internal sealed class TransformServiceTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static readonly TransformSeverity[] s_messageThenError = { TransformSeverity.Message, TransformSeverity.Error };

    private string _directory = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "xtide-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    private static TransformResult Run(string source, string stylesheet, string? stylesheetPath = null, string? sourcePath = null) =>
        new TransformService().RunAsync(new TransformRequest(source, sourcePath, stylesheet, stylesheetPath), CancellationToken.None).GetAwaiter().GetResult();

    [Test]
    public void RunAsync_SimpleStylesheet_ReturnsSerializedOutputAndMethod()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:output method=\"xml\" omit-xml-declaration=\"yes\"/>" +
            "<xsl:template match=\"/\"><r><xsl:value-of select=\"count(//i)\"/></r></xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a><i/><i/></a>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.True);
        Assert.That(result.Output, Is.EqualTo("<r>2</r>"));
        Assert.That(result.Method, Is.EqualTo("xml"));
        Assert.That(result.Diagnostics, Is.Empty);
    }

    [Test]
    public void RunAsync_ProfileRequested_ReportsTemplatesAndFunctionsWithTheirPositions()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + " xmlns:my=\"urn:my\">\n<xsl:output omit-xml-declaration=\"yes\"/>\n" +
            "<xsl:template match=\"/\"><xsl:apply-templates select=\"//i\"/></xsl:template>\n" +
            "<xsl:template match=\"i\"><xsl:value-of select=\"my:f()\"/></xsl:template>\n" +
            "<xsl:function name=\"my:f\"><xsl:sequence select=\"1\"/></xsl:function></xsl:stylesheet>";

        // Act
        TransformResult result = new TransformService().RunAsync(
            new TransformRequest("<a><i/><i/></a>", null, stylesheet, null, Profile: true), CancellationToken.None).GetAwaiter().GetResult();

        // Assert
        Assert.That(result.Success, Is.True);
        ProfileEntry item = result.Profile!.Entries.Single(e => e.Name == "match=\"i\"");
        Assert.That(item.Calls, Is.EqualTo(2));
        Assert.That(item.Line, Is.EqualTo(4));
        Assert.That(item.ModuleUri, Is.Null, "the principal stylesheet has no module of its own");
        ProfileEntry function = result.Profile.Entries.Single(e => e.IsFunction);
        Assert.That((function.Calls, function.Line), Is.EqualTo((2, 5)));
    }

    [Test]
    public void RunAsync_ProfileNotRequested_ReportsNoProfile()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:template match=\"/\"/></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Profile, Is.Null);
    }

    [Test]
    public void RunAsync_TextMethod_ReportsTextMethod()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:output method=\"text\"/>" +
            "<xsl:template match=\"/\">hello</xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Method, Is.EqualTo("text"));
        Assert.That(result.Output, Is.EqualTo("hello"));
    }

    [Test]
    public void RunAsync_XslMessage_IsReportedWithItsPosition()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + ">\n<xsl:template match=\"/\">\n  <xsl:message>hello message</xsl:message><r/>\n</xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.True);
        TransformDiagnostic message = result.Diagnostics.Single();
        Assert.That(message.Severity, Is.EqualTo(TransformSeverity.Message));
        Assert.That(message.Text, Does.Contain("hello message"));
        Assert.That(message.Origin, Is.EqualTo(TransformOrigin.Stylesheet));
        Assert.That(message.Line, Is.EqualTo(3));
    }

    [Test]
    public void RunAsync_ResultDocument_IsCapturedInMemoryOnItsOwnEntry()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:template match=\"/\"><main/>" +
            "<xsl:result-document href=\"extra/page.html\" method=\"html\"><html><body>hi</body></html></xsl:result-document>" +
            "</xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.True);
        ResultDocument document = result.ResultDocuments.Single();
        Assert.That(document.Title, Is.EqualTo("extra/page.html"));
        Assert.That(document.Method, Is.EqualTo("html"));
        Assert.That(document.Text, Does.Contain("<body>hi</body>"));
        Assert.That(Directory.Exists(Path.Combine(Path.GetPathRoot(Path.GetTempPath())!, "xtransform-ide-results")), Is.False);
    }

    [Test]
    public void RunAsync_StaticError_ReportsCodeAndPositionOfEveryErrorAndNoOutput()
    {
        // Arrange: an unknown instruction on line 3
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + ">\n<xsl:template match=\"/\">\n<xsl:bogus/>\n</xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.False);
        Assert.That(result.Output, Is.Empty);
        TransformDiagnostic error = result.Diagnostics.First(d => d.Severity == TransformSeverity.Error);
        Assert.That(error.Code, Is.EqualTo("XTSE0010"));
        Assert.That(error.Line, Is.EqualTo(3));
        Assert.That(error.Origin, Is.EqualTo(TransformOrigin.Stylesheet));
        Assert.That(error.ModuleUri, Is.Null);
    }

    [Test]
    public void RunAsync_StylesheetNotWellFormed_ReportsXTSE0010WithPosition()
    {
        // Arrange / Act
        TransformResult result = Run("<a/>", "<xsl:stylesheet version=\"2.0\" " + Xsl + ">\n<xsl:template match=\"/\">\n</xsl:stylesheet>");

        // Assert
        Assert.That(result.Success, Is.False);
        Assert.That(result.Diagnostics.Single().Code, Is.EqualTo("XTSE0010"));
        Assert.That(result.Diagnostics.Single().Line, Is.GreaterThan(0));
    }

    [Test]
    public void RunAsync_SourceNotWellFormed_ReportsErrorInTheSourceNotTheStylesheet()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:template match=\"/\"><r/></xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a>\n<b></a>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.False);
        TransformDiagnostic error = result.Diagnostics.Single();
        Assert.That(error.Origin, Is.EqualTo(TransformOrigin.Source));
        Assert.That(error.Line, Is.EqualTo(2));
    }

    [Test]
    public void RunAsync_DynamicError_ReportsItsCodeAndTheStylesheetPosition()
    {
        // Arrange: a type error at run time on line 3
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + ">\n<xsl:template match=\"/\">\n<xsl:value-of select=\"'a' + 1\"/>\n</xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.False);
        TransformDiagnostic error = result.Diagnostics[result.Diagnostics.Count - 1];
        Assert.That(error.Code, Is.EqualTo("XPTY0004"));
        Assert.That(error.Line, Is.EqualTo(3));
        Assert.That(error.Origin, Is.EqualTo(TransformOrigin.Stylesheet));
    }

    [Test]
    public void RunAsync_TerminatingMessage_ReportsTheMessageThenXTMM9000()
    {
        // Arrange
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:template match=\"/\"><xsl:message terminate=\"yes\">stop</xsl:message></xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.False);
        Assert.That(result.Diagnostics.Select(d => d.Severity), Is.EqualTo(s_messageThenError));
        Assert.That(result.Diagnostics[result.Diagnostics.Count - 1].Code, Is.EqualTo("XTMM9000"));
    }

    [Test]
    public void RunAsync_IncludedModuleError_ReportsTheModuleSoTheErrorCanBeShownThere()
    {
        // Arrange: the included file has the error, the principal stylesheet is saved next to it
        string module = Path.Combine(_directory, "lib.xsl");
        File.WriteAllText(module, "<xsl:stylesheet version=\"2.0\" " + Xsl + ">\n<xsl:bogus/>\n</xsl:stylesheet>");
        string principalPath = Path.Combine(_directory, "main.xsl");
        string principal = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:include href=\"lib.xsl\"/><xsl:template match=\"/\"><r/></xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", principal, principalPath);

        // Assert
        Assert.That(result.Success, Is.False);
        TransformDiagnostic error = result.Diagnostics.First(d => d.Severity == TransformSeverity.Error);
        Assert.That(error.ModuleUri, Is.Not.Null);
        Assert.That(Path.GetFileName(new Uri(error.ModuleUri!).LocalPath), Is.EqualTo("lib.xsl"));
        Assert.That(error.Line, Is.EqualTo(2));
    }

    [Test]
    public void RunAsync_IncludeRelativeToSavedStylesheet_Works()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_directory, "lib.xsl"),
            "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:template name=\"t\"><lib/></xsl:template></xsl:stylesheet>");
        string principal = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:include href=\"lib.xsl\"/><xsl:output omit-xml-declaration=\"yes\"/>" +
            "<xsl:template match=\"/\"><xsl:call-template name=\"t\"/></xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", principal, Path.Combine(_directory, "main.xsl"));

        // Assert
        Assert.That(result.Success, Is.True);
        Assert.That(result.Output, Is.EqualTo("<lib />").Or.EqualTo("<lib/>"));
    }

    [Test]
    public void RunAsync_CancelledWhileRunning_ReturnsCancelledResultPromptly()
    {
        // Arrange: a loop that would run for a very long time
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:template match=\"/\"><xsl:for-each select=\"1 to 2000000000\"><xsl:value-of select=\".\"/></xsl:for-each></xsl:template></xsl:stylesheet>";
        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(150));

        // Act
        Task<TransformResult> task = new TransformService().RunAsync(new TransformRequest("<a/>", null, stylesheet, null), cts.Token);
        bool finished = task.Wait(TimeSpan.FromSeconds(30));

        // Assert
        Assert.That(finished, Is.True, "cancelling must stop the run");
        Assert.That(task.Result.Cancelled, Is.True);
        Assert.That(task.Result.Success, Is.False);
    }

    [Test]
    public void RunAsync_RecursiveTemplateDeepButWithinTheLimit_DoesNotOverflowTheStack()
    {
        // Arrange: recursion 5,000 deep
        string stylesheet = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:output method=\"text\"/>" +
            "<xsl:template match=\"/\"><xsl:call-template name=\"down\"><xsl:with-param name=\"n\" select=\"5000\"/></xsl:call-template></xsl:template>" +
            "<xsl:template name=\"down\"><xsl:param name=\"n\"/><xsl:if test=\"$n &gt; 0\"><xsl:call-template name=\"down\"><xsl:with-param name=\"n\" select=\"$n - 1\"/></xsl:call-template></xsl:if>done</xsl:template></xsl:stylesheet>";

        // Act
        TransformResult result = Run("<a/>", stylesheet);

        // Assert
        Assert.That(result.Success, Is.True);
        Assert.That(result.Output, Does.StartWith("done"));
    }
}
