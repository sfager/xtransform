using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class BreakpointFollowTests
{
    private static readonly int[] s_four = { 4 };
    private static readonly int[] s_threeAndFour = { 3, 4 };
    private static readonly int[] s_twoAndFour = { 2, 4 };

    private FakeWorkScheduler _scheduler = null!;

    [SetUp]
    public void SetUp() => _scheduler = new FakeWorkScheduler();

    private XsltDocumentViewModel Create(string text) =>
        new XsltDocumentViewModel("a.xsl", null, text, new UTF8Encoding(false), new DocumentServices(new XmlChecker(), _scheduler));

    [Test]
    public void Text_LineInsertedAbove_BreakpointAndConditionMoveDown()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb\nc\nd");
        sheet.ToggleBreakpoint(3);
        sheet.SetCondition(3, "x = 1");

        // Act
        sheet.Text = "a\nNEW\nb\nc\nd";

        // Assert
        Assert.That(sheet.Breakpoints, Is.EqualTo(s_four));
        Assert.That(sheet.ConditionOf(4), Is.EqualTo("x = 1"));
        Assert.That(sheet.ConditionOf(3), Is.Null);
    }

    [Test]
    public void Text_BreakpointLineDeleted_BreakpointGoesAndTheOthersMove()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb\nc\nd\ne");
        sheet.ToggleBreakpoint(2);
        sheet.ToggleBreakpoint(4);
        sheet.SetCondition(2, "gone");

        // Act
        sheet.Text = "a\nc\nd\ne";

        // Assert
        Assert.That(sheet.Breakpoints, Is.EqualTo(Enumerable.Repeat(3, 1)));
        Assert.That(sheet.ConditionOf(2), Is.Null);
    }

    [Test]
    public void Text_SeveralEditsInARow_KeepTheBreakpointOnItsCode()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb\nc\nd");
        sheet.ToggleBreakpoint(3);

        // Act
        sheet.Text = "a\nb\nc!\nd";
        sheet.Text = "X\na\nb\nc!\nd";
        sheet.Text = "X\nY\na\nb\nc!\nd";
        sheet.Text = "Y\na\nb\nc!\nd";

        // Assert
        Assert.That(sheet.Breakpoints, Is.EqualTo(s_four));
    }

    [Test]
    public void Text_EditThatMovesNothing_RaisesNoEvent()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb\nc");
        sheet.ToggleBreakpoint(2);
        int raised = 0;
        sheet.BreakpointsChanged += (_, _) => raised++;

        // Act
        sheet.Text = "a\nb2\nc";
        sheet.Text = "a\nb2\nc\nd";

        // Assert
        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void Text_EditThatMovesThem_RaisesOneEvent()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb\nc");
        sheet.ToggleBreakpoint(2);
        sheet.ToggleBreakpoint(3);
        int raised = 0;
        sheet.BreakpointsChanged += (_, _) => raised++;

        // Act
        sheet.Text = "X\na\nb\nc";

        // Assert
        Assert.That(raised, Is.EqualTo(1));
        Assert.That(sheet.Breakpoints, Is.EqualTo(s_threeAndFour));
    }

    [Test]
    public void Text_NoBreakpoints_RaisesNothing()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb");
        int raised = 0;
        sheet.BreakpointsChanged += (_, _) => raised++;

        // Act
        sheet.Text = "X\na\nb";

        // Assert
        Assert.That(raised, Is.EqualTo(0));
        Assert.That(sheet.Breakpoints, Is.Empty);
    }

    [Test]
    public void Reload_TextChangedOnDisk_MovesTheBreakpoints()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb\nc");
        sheet.ToggleBreakpoint(3);

        // Act
        sheet.Reload("new\na\nb\nc");

        // Assert
        Assert.That(sheet.Breakpoints, Is.EqualTo(s_four));
    }

    [Test]
    public void CheckExternalChanges_Reloaded_RemembersTheMovedBreakpoints()
    {
        // Arrange
        FakeFileService files = new FakeFileService();
        FakeMessageService messages = new FakeMessageService { ConfirmAnswer = true };
        MainViewModel main = new MainViewModel(files, new FakeFileDialogService(), messages, new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());
        string path = Path.GetFullPath("sheet.xsl");
        files.ChangeExternally(path, "<xsl:stylesheet/>\n<!-- 2 -->\n<!-- 3 -->");
        main.OpenRecentCommand.Execute(path);
        XsltDocumentViewModel sheet = (XsltDocumentViewModel)main.ActiveDocument!;
        sheet.ToggleBreakpoint(3);
        files.ChangeExternally(path, "<xsl:stylesheet/>\n<!-- new -->\n<!-- 2 -->\n<!-- 3 -->");

        // Act
        main.CheckExternalChanges();
        AppSettings captured = main.CaptureSettings();

        // Assert
        Assert.That(sheet.Breakpoints, Is.EqualTo(s_four));
        Assert.That(captured.BreakpointSets.Single().Lines, Is.EqualTo(s_four));
    }

    [Test]
    public void RestoreBreakpoints_AfterTheTextIsSet_AreNotShifted()
    {
        // Arrange
        XsltDocumentViewModel sheet = Create("a\nb\nc\nd");

        // Act
        sheet.RestoreBreakpoints(s_twoAndFour);

        // Assert
        Assert.That(sheet.Breakpoints, Is.EqualTo(s_twoAndFour));
    }
}
