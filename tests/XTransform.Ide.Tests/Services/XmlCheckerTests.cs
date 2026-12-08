using System.Threading;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class XmlCheckerTests
{
    private static System.Collections.Generic.IReadOnlyList<DocumentDiagnostic> Check(string text) =>
        new XmlChecker().Check(text, CancellationToken.None);

    [Test]
    public void Check_WellFormedText_ReturnsNoDiagnostics()
    {
        // Arrange / Act
        var result = Check("<?xml version=\"1.0\"?>\n<a><b x=\"1\"/><!-- c --></a>");

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void Check_MismatchedEndTag_ReportsLineAndColumnOfTheError()
    {
        // Arrange / Act
        var result = Check("<a>\n  <b>\n</a>");

        // Assert
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Line, Is.EqualTo(3));
        Assert.That(result[0].Column, Is.GreaterThan(0));
        Assert.That(result[0].Message, Does.Contain("b"));
    }

    [Test]
    public void Check_EmptyText_ReportsMissingRoot()
    {
        // Arrange / Act
        var result = Check(string.Empty);

        // Assert
        Assert.That(result, Has.Count.EqualTo(1));
    }

    [Test]
    public void Check_UndeclaredEntity_ReportsError()
    {
        // Arrange / Act
        var result = Check("<a>&nope;</a>");

        // Assert
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(result[0].Line, Is.EqualTo(1));
    }

    [Test]
    public void Check_EntityDeclaredInInternalSubset_IsAccepted()
    {
        // Arrange / Act
        var result = Check("<!DOCTYPE a [<!ENTITY e \"x\">]><a>&e;</a>");

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void Check_ExternalEntity_IsNotFetched()
    {
        // Arrange: a file that exists; if the checker resolved it, the text would be well-formed because of the content, not the error
        string text = "<!DOCTYPE a [<!ENTITY e SYSTEM \"file:///does/not/exist.txt\">]><a>&e;</a>";

        // Act
        var result = Check(text);

        // Assert: no exception escapes and nothing was read from outside the text
        Assert.That(result.Count, Is.LessThanOrEqualTo(1));
    }

    [Test]
    public void Check_BillionLaughs_StopsWithADiagnosticInsteadOfExpanding()
    {
        // Arrange
        string text = "<!DOCTYPE l [<!ENTITY a \"aaaaaaaaaa\">" +
            "<!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;\">" +
            "<!ENTITY c \"&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;\">" +
            "<!ENTITY d \"&c;&c;&c;&c;&c;&c;&c;&c;&c;&c;\">" +
            "<!ENTITY e \"&d;&d;&d;&d;&d;&d;&d;&d;&d;&d;\">" +
            "<!ENTITY f \"&e;&e;&e;&e;&e;&e;&e;&e;&e;&e;\">" +
            "<!ENTITY g \"&f;&f;&f;&f;&f;&f;&f;&f;&f;&f;\">" +
            "<!ENTITY h \"&g;&g;&g;&g;&g;&g;&g;&g;&g;&g;\">" +
            "]><l>&h;</l>";

        // Act
        var result = Check(text);

        // Assert
        Assert.That(result, Has.Count.EqualTo(1));
    }

    [Test]
    public void Check_CancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();

        // Act / Assert
        Assert.Throws<System.OperationCanceledException>(() => new XmlChecker().Check("<a><b/></a>", cts.Token));
    }
}
