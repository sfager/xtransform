using System.IO;
using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class BreakpointPersistenceTests
{
    private static readonly int[] s_two = { 2 };
    private static readonly int[] s_five = { 5 };
    private static readonly int[] s_mixed = { 0, 4, -2, 4, 1 };
    private static readonly int[] s_oneAndFour = { 1, 4 };
    private static readonly int[] s_threeAndFive = { 3, 5 };

    private FakeFileService _files = null!;
    private FakeWorkScheduler _scheduler = null!;
    private MainViewModel _main = null!;
    private string _sheet = null!;

    [SetUp]
    public void SetUp()
    {
        _files = new FakeFileService();
        _scheduler = new FakeWorkScheduler();
        _main = Create();
        _sheet = Path.GetFullPath("sheet.xsl");
        _files.ChangeExternally(_sheet, "<xsl:stylesheet/>\n<!-- 2 -->\n<!-- 3 -->\n<!-- 4 -->\n<!-- 5 -->");
    }

    private MainViewModel Create() => new MainViewModel(
        _files, new FakeFileDialogService(), new FakeMessageService(), new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());

    private XsltDocumentViewModel OpenSheet(MainViewModel main)
    {
        main.OpenRecentCommand.Execute(_sheet);
        return (XsltDocumentViewModel)main.ActiveDocument!;
    }

    [Test]
    public void CaptureSettings_BreakpointsSetInAFile_AreRecordedWithTheirLinesAndATextHash()
    {
        // Arrange
        XsltDocumentViewModel sheet = OpenSheet(_main);

        // Act
        sheet.ToggleBreakpoint(5);
        sheet.ToggleBreakpoint(3);
        AppSettings captured = _main.CaptureSettings();

        // Assert
        BreakpointSet set = captured.BreakpointSets.Single();
        Assert.That(set.Document, Is.EqualTo(_sheet));
        Assert.That(set.Lines, Is.EqualTo(s_threeAndFive));
        Assert.That(set.TextHash, Is.Not.Empty);
    }

    [Test]
    public void OpenFile_AfterApplyingSettings_RestoresTheBreakpoints()
    {
        // Arrange
        OpenSheet(_main).ToggleBreakpoint(3);
        AppSettings captured = _main.CaptureSettings();
        MainViewModel fresh = Create();
        fresh.ApplySettings(captured);

        // Act
        XsltDocumentViewModel reopened = OpenSheet(fresh);

        // Assert
        Assert.That(reopened.Breakpoints, Is.EqualTo(Enumerable.Repeat(3, 1)));
    }

    [Test]
    public void OpenFile_TheFileChangedSinceTheBreakpointsWereSet_StartsWithNone()
    {
        // Arrange
        OpenSheet(_main).ToggleBreakpoint(3);
        AppSettings captured = _main.CaptureSettings();
        _files.ChangeExternally(_sheet, "<xsl:stylesheet/>\n<!-- one more line first -->\n<!-- 3 -->");
        MainViewModel fresh = Create();
        fresh.ApplySettings(captured);

        // Act
        XsltDocumentViewModel reopened = OpenSheet(fresh);

        // Assert
        Assert.That(reopened.Breakpoints, Is.Empty);
    }

    [Test]
    public void ToggleBreakpoint_DocumentHasUnsavedChanges_IsRememberedOnceSaved()
    {
        // Arrange
        XsltDocumentViewModel sheet = OpenSheet(_main);
        sheet.Text += "\n<!-- 6 -->";

        // Act
        sheet.ToggleBreakpoint(2);
        int before = _main.CaptureSettings().BreakpointSets.Count;
        _main.SaveCommand.Execute(null);
        AppSettings captured = _main.CaptureSettings();

        // Assert
        Assert.That(before, Is.EqualTo(0));
        Assert.That(captured.BreakpointSets.Single().Lines, Is.EqualTo(s_two));
    }

    [Test]
    public void ToggleBreakpoint_LastOneCleared_ForgetsTheFile()
    {
        // Arrange
        XsltDocumentViewModel sheet = OpenSheet(_main);
        sheet.ToggleBreakpoint(3);

        // Act
        sheet.ToggleBreakpoint(3);

        // Assert
        Assert.That(_main.CaptureSettings().BreakpointSets, Is.Empty);
    }

    [Test]
    public void ApplySettings_FileNoLongerExists_DropsItsBreakpoints()
    {
        // Arrange
        OpenSheet(_main).ToggleBreakpoint(3);
        AppSettings captured = _main.CaptureSettings();
        _files.DeleteExternally(_sheet);
        MainViewModel fresh = Create();

        // Act
        fresh.ApplySettings(captured);

        // Assert
        Assert.That(fresh.CaptureSettings().BreakpointSets, Is.Empty);
    }

    [Test]
    public void OpenFile_AfterApplyingSettings_RestoresTheConditions()
    {
        // Arrange
        XsltDocumentViewModel sheet = OpenSheet(_main);
        sheet.ToggleBreakpoint(3);
        sheet.ToggleBreakpoint(5);
        sheet.SetCondition(5, " position() = 2 ");
        AppSettings captured = _main.CaptureSettings();
        MainViewModel fresh = Create();
        fresh.ApplySettings(captured);

        // Act
        XsltDocumentViewModel reopened = OpenSheet(fresh);

        // Assert
        Assert.That(captured.BreakpointSets.Single().Conditions, Has.Count.EqualTo(1));
        Assert.That(reopened.ConditionOf(5), Is.EqualTo("position() = 2"));
        Assert.That(reopened.ConditionOf(3), Is.Null);
        Assert.That(reopened.ConditionalBreakpoints, Is.EqualTo(s_five));
    }

    [Test]
    public void SetCondition_Breakpoint_ChangesItOnceAndRaisesTheEvent()
    {
        // Arrange
        XsltDocumentViewModel sheet = OpenSheet(_main);
        sheet.ToggleBreakpoint(2);
        int raised = 0;
        sheet.BreakpointsChanged += (_, _) => raised++;

        // Act
        sheet.SetCondition(2, "a");
        sheet.SetCondition(2, " a ");
        sheet.SetCondition(3, "ignored");

        // Assert
        Assert.That(sheet.ConditionOf(2), Is.EqualTo("a"));
        Assert.That(sheet.ConditionOf(3), Is.Null);
        Assert.That(raised, Is.EqualTo(1));
    }

    [Test]
    public void SetCondition_BlankText_RemovesTheConditionButKeepsTheBreakpoint()
    {
        // Arrange
        XsltDocumentViewModel sheet = OpenSheet(_main);
        sheet.ToggleBreakpoint(2);
        sheet.SetCondition(2, "a");

        // Act
        sheet.SetCondition(2, "  ");

        // Assert
        Assert.That(sheet.ConditionOf(2), Is.Null);
        Assert.That(sheet.Breakpoints, Is.EqualTo(s_two));
    }

    [Test]
    public void ToggleBreakpoint_ClearedAndSetAgain_HasNoConditionLeft()
    {
        // Arrange
        XsltDocumentViewModel sheet = OpenSheet(_main);
        sheet.ToggleBreakpoint(2);
        sheet.SetCondition(2, "a");

        // Act
        sheet.ToggleBreakpoint(2);
        sheet.ToggleBreakpoint(2);

        // Assert
        Assert.That(sheet.ConditionOf(2), Is.Null);
    }

    [Test]
    public void RestoreBreakpoints_ListWithBadLines_KeepsOnlyValidOnes()
    {
        // Arrange
        XsltDocumentViewModel sheet = new XsltDocumentViewModel("a.xsl", null, "<x/>", new System.Text.UTF8Encoding(false), new DocumentServices(new XmlChecker(), _scheduler));
        int raised = 0;
        sheet.BreakpointsChanged += (_, _) => raised++;

        // Act
        sheet.RestoreBreakpoints(s_mixed);

        // Assert
        Assert.That(sheet.BreakpointLines(), Is.EqualTo(s_oneAndFour));
        Assert.That(raised, Is.EqualTo(0));
    }
}
