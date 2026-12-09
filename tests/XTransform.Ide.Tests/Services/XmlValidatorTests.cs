using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class XmlValidatorTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="order">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="qty" type="xs:integer" maxOccurs="unbounded"/>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private static readonly string[] s_none = Array.Empty<string>();

    private string _dir = null!;
    private XmlValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        _dir = Path.Combine(Path.GetTempPath(), "xt-ide-xsd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _validator = new XmlValidator();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_dir, recursive: true);

    private string Write(string name, string text)
    {
        string path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    private ValidationOutcome Validate(string xml, string? documentPath, params string[] schemas) =>
        _validator.Validate(xml, new SchemaSource(documentPath, schemas), CancellationToken.None);

    [Test]
    public void Validate_NoSchemaNamedOrChosen_ReportsNoSchemaApplied()
    {
        // Arrange / Act
        ValidationOutcome outcome = Validate("<order><qty>1</qty></order>", null);

        // Assert
        Assert.That(outcome.SchemaApplied, Is.False);
        Assert.That(outcome.Diagnostics, Is.Empty);
    }

    [Test]
    public void Validate_ChosenSchemaAndValidDocument_IsValid()
    {
        // Arrange
        string xsd = Write("order.xsd", Schema);

        // Act
        ValidationOutcome outcome = Validate("<order><qty>1</qty><qty>2</qty></order>", null, xsd);

        // Assert
        Assert.That(outcome.SchemaApplied, Is.True);
        Assert.That(outcome.SchemaName, Is.EqualTo("order.xsd"));
        Assert.That(outcome.Diagnostics, Is.Empty);
    }

    [Test]
    public void Validate_InvalidValue_ReportsErrorAtItsLineAndColumn()
    {
        // Arrange
        string xsd = Write("order.xsd", Schema);
        string xml = "<order>\n  <qty>abc</qty>\n</order>";

        // Act
        ValidationOutcome outcome = Validate(xml, null, xsd);

        // Assert
        Assert.That(outcome.Diagnostics, Has.Count.EqualTo(1));
        DocumentDiagnostic problem = outcome.Diagnostics[0];
        Assert.That(problem.Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(problem.Line, Is.EqualTo(2));
        Assert.That(problem.Column, Is.GreaterThan(0));
        Assert.That(problem.Message, Does.Contain("abc"));
    }

    [Test]
    public void Validate_UnexpectedElement_ReportsError()
    {
        // Arrange
        string xsd = Write("order.xsd", Schema);

        // Act
        ValidationOutcome outcome = Validate("<order><qty>1</qty><price>2</price></order>", null, xsd);

        // Assert
        Assert.That(outcome.Diagnostics, Has.Count.GreaterThan(0));
        Assert.That(outcome.Diagnostics[0].Message, Does.Contain("price"));
    }

    [Test]
    public void Validate_NoNamespaceSchemaLocationHint_ResolvesRelativeToTheDocument()
    {
        // Arrange
        Write("order.xsd", Schema);
        string doc = Path.Combine(_dir, "doc.xml");
        string xml = "<order xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"order.xsd\"><qty>x</qty></order>";

        // Act
        ValidationOutcome outcome = Validate(xml, doc);

        // Assert
        Assert.That(outcome.SchemaApplied, Is.True);
        Assert.That(outcome.Diagnostics, Has.Count.EqualTo(1));
        Assert.That(outcome.Diagnostics[0].Line, Is.EqualTo(1));
    }

    [Test]
    public void Validate_HintedSchemaAndValidDocument_IsValid()
    {
        // Arrange
        Write("order.xsd", Schema);
        string doc = Path.Combine(_dir, "doc.xml");
        string xml = "<order xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"order.xsd\"><qty>7</qty></order>";

        // Act
        ValidationOutcome outcome = Validate(xml, doc);

        // Assert
        Assert.That(outcome.SchemaApplied, Is.True);
        Assert.That(outcome.Diagnostics, Is.Empty);
    }

    [Test]
    public void Validate_ChosenSchemaAndHint_ChosenSchemaWins()
    {
        // Arrange: the hint names a schema that would reject the document; the chosen one accepts it.
        Write("strict.xsd", Schema.Replace("xs:integer", "xs:boolean", StringComparison.Ordinal));
        string lenient = Write("lenient.xsd", Schema);
        string doc = Path.Combine(_dir, "doc.xml");
        string xml = "<order xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"strict.xsd\"><qty>5</qty></order>";

        // Act
        ValidationOutcome outcome = Validate(xml, doc, lenient);

        // Assert
        Assert.That(outcome.Diagnostics, Is.Empty);
        Assert.That(outcome.SchemaName, Is.EqualTo("lenient.xsd"));
    }

    [Test]
    public void Validate_RemoteSchemaLocation_IsNotFetchedAndIsNotAnError()
    {
        // Arrange: a URL that would hang or fail if it were fetched.
        string xml = "<order xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"http://127.0.0.1:1/order.xsd\"><qty>1</qty></order>";

        // Act
        ValidationOutcome outcome = Validate(xml, null);

        // Assert
        Assert.That(outcome.Diagnostics, Has.None.Matches<DocumentDiagnostic>(d => d.Severity == DiagnosticSeverity.Error && d.Line > 0 && d.Message.Contains("127.0.0.1", StringComparison.Ordinal)));
    }

    [Test]
    public void Validate_ChosenSchemaMissing_ReportsPositionlessSchemaError()
    {
        // Arrange
        string missing = Path.Combine(_dir, "nope.xsd");

        // Act
        ValidationOutcome outcome = Validate("<order/>", null, missing);

        // Assert
        Assert.That(outcome.Diagnostics, Has.Count.GreaterThan(0));
        Assert.That(outcome.Diagnostics[0].Line, Is.EqualTo(0));
        Assert.That(outcome.Diagnostics[0].Message, Does.StartWith("nope.xsd:"));
    }

    [Test]
    public void Validate_ChosenSchemaBroken_ReportsPositionlessSchemaError()
    {
        // Arrange
        string bad = Write("bad.xsd", "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element name=\"a\" type=\"missing\"/></xs:schema>");

        // Act
        ValidationOutcome outcome = Validate("<a/>", null, bad);

        // Assert
        Assert.That(outcome.Diagnostics, Has.Some.Matches<DocumentDiagnostic>(d => d.Line == 0 && d.Message.StartsWith("bad.xsd:", StringComparison.Ordinal)));
    }

    [Test]
    public void Validate_ManyErrors_StopsAtTheCap()
    {
        // Arrange
        string xsd = Write("order.xsd", Schema);
        string xml = "<order>" + new string('x', 0) + string.Concat(System.Linq.Enumerable.Repeat("<qty>bad</qty>", 500)) + "</order>";

        // Act
        ValidationOutcome outcome = Validate(xml, null, xsd);

        // Assert
        Assert.That(outcome.Diagnostics, Has.Count.LessThanOrEqualTo(XmlValidator.MaxDiagnostics));
        Assert.That(outcome.Diagnostics, Has.Count.GreaterThan(100));
    }

    [Test]
    public void Validate_Cancelled_ThrowsOperationCanceled()
    {
        // Arrange
        string xsd = Write("order.xsd", Schema);
        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();

        // Act / Assert
        Assert.Throws<OperationCanceledException>(() => _validator.Validate("<order><qty>1</qty></order>", new SchemaSource(null, new List<string> { xsd }), cts.Token));
    }

    [Test]
    public void Validate_SchemaFileChangedBetweenRuns_UsesTheNewSchema()
    {
        // Arrange
        string xsd = Write("order.xsd", Schema);
        Assert.That(Validate("<order><qty>abc</qty></order>", null, xsd).Diagnostics, Is.Not.Empty);
        File.WriteAllText(xsd, Schema.Replace("xs:integer", "xs:string", StringComparison.Ordinal));
        File.SetLastWriteTimeUtc(xsd, DateTime.UtcNow.AddMinutes(5));

        // Act
        ValidationOutcome outcome = Validate("<order><qty>abc</qty></order>", null, xsd);

        // Assert
        Assert.That(outcome.Diagnostics, Is.Empty);
    }
}
