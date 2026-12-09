using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class SchemaValidationTests
{
    private static readonly string[] s_xsdA = { "C:/x/a.xsd" };
    private static readonly string[] s_xsdPlain = { "a.xsd" };
    private static readonly string[] s_xsdOrder = { "C:/s/order.xsd" };

    private FakeWorkScheduler _scheduler = null!;
    private FakeXmlValidator _validator = null!;
    private DocumentServices _services = null!;

    [SetUp]
    public void SetUp()
    {
        _scheduler = new FakeWorkScheduler();
        _validator = new FakeXmlValidator();
        _services = new DocumentServices(new XmlChecker(), _scheduler, _validator);
    }

    private XmlDocumentViewModel CreateXml(string text) => new XmlDocumentViewModel("Untitled 1", null, text, new UTF8Encoding(false), _services);

    [Test]
    public void Check_WellFormedAndValid_SummaryNamesTheSchema()
    {
        // Arrange
        _validator.Outcome = new ValidationOutcome(true, "order.xsd", Array.Empty<DocumentDiagnostic>());
        XmlDocumentViewModel document = CreateXml("<a/>");

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(document.ValidationSummary, Is.EqualTo("Valid against order.xsd"));
        Assert.That(document.Diagnostics, Is.Empty);
    }

    [Test]
    public void Check_SchemaErrors_ShownInProblemsAndCounted()
    {
        // Arrange
        _validator.Outcome = new ValidationOutcome(true, "order.xsd", new[] { new DocumentDiagnostic("bad", 2, 3), new DocumentDiagnostic("worse", 4, 1) });
        XmlDocumentViewModel document = CreateXml("<a/>");

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(document.Diagnostics, Has.Count.EqualTo(2));
        Assert.That(document.ValidationSummary, Is.EqualTo("2 errors"));
    }

    [Test]
    public void Check_OnlyWarnings_StillValidWithWarningCount()
    {
        // Arrange
        _validator.Outcome = new ValidationOutcome(true, "order.xsd", new[] { new DocumentDiagnostic("hmm", 1, 1, DiagnosticSeverity.Warning) });
        XmlDocumentViewModel document = CreateXml("<a/>");

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(document.ValidationSummary, Is.EqualTo("Valid against order.xsd (1 warning)"));
    }

    [Test]
    public void Check_NoSchemaApplies_SaysWellFormedWithNoSchema()
    {
        // Arrange
        _validator.Outcome = new ValidationOutcome(false, string.Empty, Array.Empty<DocumentDiagnostic>());
        XmlDocumentViewModel document = CreateXml("<a/>");

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(document.ValidationSummary, Is.EqualTo("Well-formed (no schema)"));
    }

    [Test]
    public void Check_NotWellFormed_DoesNotValidate()
    {
        // Arrange
        XmlDocumentViewModel document = CreateXml("<a><b></a>");

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(_validator.Calls, Is.Zero);
        Assert.That(document.ValidationSummary, Is.EqualTo("1 error"));
    }

    [Test]
    public void Check_XsltDocument_IsNotValidated()
    {
        // Arrange
        XsltDocumentViewModel document = new XsltDocumentViewModel("s", null, "<xsl:stylesheet xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" version=\"2.0\"/>", new UTF8Encoding(false), _services);

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(_validator.Calls, Is.Zero);
        Assert.That(document.ValidationSummary, Is.EqualTo("Well-formed"));
    }

    [Test]
    public void AssignSchemas_ChecksAgainWithTheChosenSchema()
    {
        // Arrange
        XmlDocumentViewModel document = CreateXml("<a/>");
        _scheduler.Flush();

        // Act
        document.AssignSchemas(s_xsdA);
        Assert.That(_scheduler.LastDelay, Is.EqualTo(TimeSpan.Zero));
        _scheduler.Flush();

        // Assert
        Assert.That(_validator.LastSource!.SchemaFiles, Is.EqualTo(s_xsdA));
        Assert.That(document.SchemaPaths, Has.Count.EqualTo(1));
    }

    [Test]
    public void ClearSchemas_ReturnsToTheDocumentsOwnHints()
    {
        // Arrange
        XmlDocumentViewModel document = CreateXml("<a/>");
        document.AssignSchemas(s_xsdPlain);
        _scheduler.Flush();

        // Act
        document.ClearSchemas();
        _scheduler.Flush();

        // Assert
        Assert.That(_validator.LastSource!.SchemaFiles, Is.Empty);
        Assert.That(document.SchemaPaths, Is.Empty);
    }

    [Test]
    public void ValidateNow_RunsImmediatelyRatherThanAfterTheTypingDelay()
    {
        // Arrange
        XmlDocumentViewModel document = CreateXml("<a/>");
        _scheduler.Flush();
        document.Text = "<a><b/></a>";
        Assert.That(_scheduler.LastDelay, Is.EqualTo(DocumentViewModel.ValidationDelay));

        // Act
        document.ValidateNow();

        // Assert
        Assert.That(_scheduler.LastDelay, Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void AssignSchemaCommand_UserPicksFile_AssignsItToTheActiveDocument()
    {
        // Arrange
        FakeFileDialogService dialogs = new FakeFileDialogService();
        dialogs.SchemaAnswers.Enqueue("C:/s/order.xsd");
        MainViewModel main = new MainViewModel(new FakeFileService(), dialogs, new FakeMessageService(), _services, new FakeTransformService(), new FakeXPathService());
        main.NewXmlCommand.Execute(null);

        // Act
        main.AssignSchemaCommand.Execute(null);

        // Assert
        Assert.That(main.ActiveDocument!.SchemaPaths, Is.EqualTo(s_xsdOrder));
    }

    [Test]
    public void AssignSchemaCommand_UserCancels_ChangesNothing()
    {
        // Arrange
        MainViewModel main = new MainViewModel(new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(), _services, new FakeTransformService(), new FakeXPathService());
        main.NewXmlCommand.Execute(null);

        // Act
        main.AssignSchemaCommand.Execute(null);

        // Assert
        Assert.That(main.ActiveDocument!.SchemaPaths, Is.Empty);
    }

    [Test]
    public void SchemaCommands_StylesheetActive_CannotExecute()
    {
        // Arrange
        MainViewModel main = new MainViewModel(new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(), _services, new FakeTransformService(), new FakeXPathService());
        main.NewXsltCommand.Execute(null);

        // Act / Assert
        Assert.That(main.AssignSchemaCommand.CanExecute(null), Is.False);
        Assert.That(main.ValidateCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void SchemaCommands_XmlActive_CanExecute()
    {
        // Arrange
        MainViewModel main = new MainViewModel(new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(), _services, new FakeTransformService(), new FakeXPathService());
        main.NewXmlCommand.Execute(null);

        // Act / Assert
        Assert.That(main.ValidateCommand.CanExecute(null), Is.True);
        Assert.That(main.ClearSchemaCommand.CanExecute(null), Is.True);
    }

    private sealed class FakeXmlValidator : IXmlValidator
    {
        public ValidationOutcome Outcome { get; set; } = new ValidationOutcome(true, "s.xsd", Array.Empty<DocumentDiagnostic>());

        public int Calls { get; private set; }

        public SchemaSource? LastSource { get; private set; }

        public ValidationOutcome Validate(string text, SchemaSource source, CancellationToken cancellationToken)
        {
            Calls++;
            LastSource = source;
            return Outcome;
        }
    }
}
