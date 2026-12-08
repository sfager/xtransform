using System;
using System.Text;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class DocumentValidationTests
{
    private FakeWorkScheduler _scheduler = null!;
    private DocumentServices _services = null!;

    [SetUp]
    public void SetUp()
    {
        _scheduler = new FakeWorkScheduler();
        _services = new DocumentServices(new XmlChecker(), _scheduler);
    }

    private XmlDocumentViewModel Create(string text) => new XmlDocumentViewModel("Untitled 1", null, text, new UTF8Encoding(false), _services);

    [Test]
    public void Constructor_NewDocument_ChecksStraightAwayWithoutMarkingItDirty()
    {
        // Arrange / Act
        XmlDocumentViewModel document = Create("<a><b></a>");
        Assert.That(document.ValidationSummary, Is.EqualTo("Checking..."));
        Assert.That(_scheduler.LastDelay, Is.EqualTo(TimeSpan.Zero));
        _scheduler.Flush();

        // Assert
        Assert.That(document.IsDirty, Is.False);
        Assert.That(document.Diagnostics, Has.Count.EqualTo(1));
        Assert.That(document.ValidationSummary, Is.EqualTo("1 error"));
    }

    [Test]
    public void Text_WellFormed_ReportsWellFormedAndNoDiagnostics()
    {
        // Arrange
        XmlDocumentViewModel document = Create("<a/>");

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(document.Diagnostics, Is.Empty);
        Assert.That(document.ValidationSummary, Is.EqualTo("Well-formed"));
    }

    [Test]
    public void Text_EditedAfterErrors_ClearsDiagnosticsOnceTheNewCheckRuns()
    {
        // Arrange
        XmlDocumentViewModel document = Create("<a><b></a>");
        _scheduler.Flush();

        // Act
        document.Text = "<a><b/></a>";
        Assert.That(document.Diagnostics, Has.Count.EqualTo(1), "the old diagnostics stay until the new check has run");
        _scheduler.Flush();

        // Assert
        Assert.That(document.Diagnostics, Is.Empty);
        Assert.That(document.ValidationSummary, Is.EqualTo("Well-formed"));
    }

    [Test]
    public void Text_EditedRepeatedly_CancelsEarlierChecksAndChecksOnlyTheLatestText()
    {
        // Arrange
        XmlDocumentViewModel document = Create("<a/>");
        _scheduler.Flush();
        int cancelledBefore = _scheduler.CancelledCount;

        // Act
        document.Text = "<a";
        document.Text = "<a><";
        document.Text = "<a><b/></a>";
        _scheduler.Flush();

        // Assert
        Assert.That(_scheduler.CancelledCount - cancelledBefore, Is.EqualTo(2));
        Assert.That(_scheduler.LastDelay, Is.EqualTo(DocumentViewModel.ValidationDelay));
        Assert.That(document.Diagnostics, Is.Empty);
    }

    [Test]
    public void Dispose_CheckPending_CancelsItSoNothingIsDelivered()
    {
        // Arrange
        XmlDocumentViewModel document = Create("<a><b></a>");

        // Act
        document.Dispose();
        _scheduler.Flush();

        // Assert
        Assert.That(document.Diagnostics, Is.Empty);
    }

    [Test]
    public void Text_LargerThanLimit_SkipsTheCheckAndSaysSo()
    {
        // Arrange
        XmlDocumentViewModel document = Create("<a/>");
        _scheduler.Flush();
        int scheduled = _scheduler.ScheduledCount;

        // Act
        document.Text = "<a>" + new string('x', DocumentViewModel.LargeDocumentCharacters) + "</a>";

        // Assert
        Assert.That(document.IsLarge, Is.True);
        Assert.That(_scheduler.ScheduledCount, Is.EqualTo(scheduled));
        Assert.That(document.Diagnostics, Is.Empty);
        Assert.That(document.ValidationSummary, Does.Contain("Large file"));
    }

    [Test]
    public void RequestNavigation_Called_RaisesNavigationRequestedWithThePosition()
    {
        // Arrange
        XmlDocumentViewModel document = Create("<a/>");
        NavigationRequestedEventArgs? received = null;
        document.NavigationRequested += (_, e) => received = e;

        // Act
        document.RequestNavigation(7, 3);

        // Assert
        Assert.That(received, Is.Not.Null);
        Assert.That(received!.Line, Is.EqualTo(7));
        Assert.That(received.Column, Is.EqualTo(3));
    }

    [Test]
    public void XsltDocument_IsCheckedLikeAnyOtherXml()
    {
        // Arrange
        XsltDocumentViewModel document = new XsltDocumentViewModel("s", null, "<xsl:stylesheet", new UTF8Encoding(false), _services);

        // Act
        _scheduler.Flush();

        // Assert
        Assert.That(document.Diagnostics, Has.Count.EqualTo(1));
    }
}
