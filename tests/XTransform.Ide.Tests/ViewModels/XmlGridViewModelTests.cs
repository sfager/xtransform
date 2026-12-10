using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class XmlGridViewModelTests
{
    private static string[] L(params string[] values) => values;

    private const string Doc = "<inv>\n  <items>\n    <item id=\"1\"><name>A</name><parts><part>p</part><part>q</part></parts></item>\n    <item id=\"2\"><name>B</name></item>\n  </items>\n  <note>n</note>\n</inv>";

    private FakeWorkScheduler _scheduler = null!;
    private MainViewModel _main = null!;
    private XmlDocumentViewModel _document = null!;

    [SetUp]
    public void SetUp()
    {
        _scheduler = new FakeWorkScheduler();
        _main = new MainViewModel(new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(),
            new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());
        _main.NewXmlCommand.Execute(null);
        _document = (XmlDocumentViewModel)_main.ActiveDocument!;
        _document.Text = Doc;
        _scheduler.Flush();
    }

    private XmlGridViewModel Grid => _document.Grid;

    private void ShowGrid(int line = 1, int column = 1)
    {
        _document.SetCaret(line, column);
        _document.ViewMode = DocumentViewMode.Grid;
        _scheduler.Flush();
    }

    [Test]
    public void ViewMode_TextByDefault_GridIsIdleAndEmpty()
    {
        // Arrange / Act / Assert
        Assert.That(_document.ViewMode, Is.EqualTo(DocumentViewMode.Text));
        Assert.That(Grid.IsActive, Is.False);
        Assert.That(Grid.Rows, Is.Empty);
    }

    [Test]
    public void ViewMode_Grid_BuildsTheTableForTheElementAtTheCaret()
    {
        // Arrange / Act: the caret is on the first <item> (line 3).
        ShowGrid(3, 10);

        // Assert
        Assert.That(Grid.ContextText, Is.EqualTo("/inv/items"));
        Assert.That(Grid.Rows, Has.Count.EqualTo(2));
        Assert.That(Grid.Columns.Select(c => c.Header), Is.EqualTo(L("@id", "name", "parts")));
        Assert.That(Grid.Status, Is.EqualTo("2 rows"));
    }

    [Test]
    public void ViewMode_CaretInTheRoot_ChoosesTheNearestElementWithChildren()
    {
        // Arrange / Act
        ShowGrid(1, 1);

        // Assert: <inv> has no repeated child, so its two children are the rows.
        Assert.That(Grid.ContextText, Is.EqualTo("/inv"));
        Assert.That(Grid.Rows.Select(r => r.Cells[0].Text), Is.EqualTo(L("items", "note")));
    }

    [Test]
    public void DrillDown_SummaryCell_ShowsThatElementAndUpGoesBack()
    {
        // Arrange
        ShowGrid(3, 10);
        GridCellViewModel parts = Grid.Rows[0].Cells[2];

        // Act
        Grid.DrillDownCommand.Execute(parts);

        // Assert
        Assert.That(Grid.ContextText, Is.EqualTo("/inv/items/item[1]/parts"));
        Assert.That(Grid.Rows, Has.Count.EqualTo(2));
        Assert.That(Grid.CanGoUp, Is.True);

        // Act
        Grid.UpCommand.Execute(null);

        // Assert
        Assert.That(Grid.ContextText, Is.EqualTo("/inv/items/item[1]"));
    }

    [Test]
    public void Up_AtTheRoot_IsNotAvailable()
    {
        // Arrange / Act
        ShowGrid(1, 1);

        // Assert
        Assert.That(Grid.CanGoUp, Is.False);
        Assert.That(Grid.UpCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void Text_EditedWhileShowingGrid_RebuildsAfterThePauseKeepingTheContext()
    {
        // Arrange
        ShowGrid(3, 10);
        Grid.DrillDownCommand.Execute(Grid.Rows[0].Cells[2]);

        // Act
        _document.Text = Doc.Replace("<part>p</part>", "<part>pp</part>");
        Assert.That(_scheduler.LastDelay, Is.EqualTo(XmlGridViewModel.RebuildDelay));
        _scheduler.Flush();

        // Assert
        Assert.That(Grid.ContextText, Is.EqualTo("/inv/items/item[1]/parts"));
        Assert.That(Grid.Rows[0].Cells[0].Text, Is.EqualTo("pp"));
    }

    [Test]
    public void Text_BecomesNotWellFormed_KeepsTheLastGoodGridAndSaysSo()
    {
        // Arrange
        ShowGrid(3, 10);

        // Act
        _document.Text = Doc + "<";
        _scheduler.Flush();

        // Assert
        Assert.That(Grid.Rows, Has.Count.EqualTo(2));
        Assert.That(Grid.Status, Does.StartWith("Not well-formed"));
    }

    [Test]
    public void Caret_MovesToAnotherPlace_GridFollowsAfterThePause()
    {
        // Arrange
        ShowGrid(3, 10);

        // Act: the caret goes to <note> (line 6).
        _document.SetCaret(6, 4);
        _scheduler.Flush();

        // Assert
        Assert.That(Grid.ContextText, Is.EqualTo("/inv"));
    }

    [Test]
    public void GoToRow_ShowsTheRowInTheEditorWithoutChangingTheContext()
    {
        // Arrange
        ShowGrid(3, 10);
        (int Line, int Column, bool Focus)? requested = null;
        _document.NavigationRequested += (_, e) => requested = (e.Line, e.Column, e.TakeFocus);
        GridRowViewModel row = Grid.Rows[1];

        // Act: the editor moves its caret there, and the grid is told.
        Grid.GoToRow(row);
        _document.SetCaret(row.Line, row.Column);
        _scheduler.Flush();

        // Assert
        Assert.That(requested, Is.EqualTo((4, 6, false)));
        Assert.That(Grid.ContextText, Is.EqualTo("/inv/items"));
    }

    [Test]
    public void ViewMode_BackToText_StopsTheGridFollowingTheDocument()
    {
        // Arrange
        ShowGrid(3, 10);
        _document.ViewMode = DocumentViewMode.Text;

        // Act
        _document.Text = Doc.Replace("<name>A</name>", "<name>Z</name>");
        _scheduler.Flush();

        // Assert
        Assert.That(Grid.IsActive, Is.False);
        Assert.That(Grid.Rows[0].Cells[1].Text, Is.EqualTo("A"));
    }

    [Test]
    public void ViewMode_VeryLargeDocument_HasNoGrid()
    {
        // Arrange
        _document.Text = "<r>" + new string('x', XmlTreeViewModel.MaxChars) + "</r>";
        _scheduler.Flush();

        // Act
        _document.ViewMode = DocumentViewMode.Grid;

        // Assert
        Assert.That(Grid.Rows, Is.Empty);
        Assert.That(Grid.Status, Does.Contain("not shown"));
    }

    [Test]
    public void ToggleGridCommand_XmlDocument_SwitchesBetweenTextAndGrid()
    {
        // Arrange / Act
        _main.ToggleGridCommand.Execute(null);
        Assert.That(_document.ViewMode, Is.EqualTo(DocumentViewMode.Grid));
        _main.ToggleGridCommand.Execute(null);

        // Assert
        Assert.That(_document.ViewMode, Is.EqualTo(DocumentViewMode.Text));
    }

    [Test]
    public void ToggleGridCommand_StylesheetActive_CannotExecute()
    {
        // Arrange
        _main.NewXsltCommand.Execute(null);

        // Act / Assert
        Assert.That(_main.ToggleGridCommand.CanExecute(null), Is.False);
    }

    // ── Row operations ────────────────────────────────────────────────────────

    private const string Three = "<inv>\n  <item id=\"1\"/>\n  <item id=\"2\"/>\n  <item id=\"3\"/>\n</inv>";

    private static string Ids(string text) => string.Join(",", System.Xml.Linq.XDocument.Parse(text).Root!.Elements("item").Select(e => (string?)e.Attribute("id") ?? "-"));

    [Test]
    public void DeleteRow_MiddleRow_RemovesItAndSelectsTheNextOne()
    {
        // Arrange
        ShowRecords(Three);

        // Act
        Grid.DeleteRowCommand.Execute(Grid.Rows[1]);

        // Assert
        Assert.That(_document.Text, Is.EqualTo("<inv>\n  <item id=\"1\"/>\n  <item id=\"3\"/>\n</inv>"));
        Assert.That(Grid.PendingRowSelection, Is.EqualTo(1));
        _scheduler.Flush();
        Assert.That(Grid.Rows, Has.Count.EqualTo(2));
    }

    [Test]
    public void DeleteRow_LastRow_SelectsThePreviousOne()
    {
        // Arrange
        ShowRecords(Three);

        // Act
        Grid.DeleteRowCommand.Execute(Grid.Rows[2]);

        // Assert
        Assert.That(Ids(_document.Text), Is.EqualTo("1,2"));
        Assert.That(Grid.PendingRowSelection, Is.EqualTo(1));
    }

    [Test]
    public void DuplicateRow_FirstRow_AddsACopyBelowItAndSelectsIt()
    {
        // Arrange
        ShowRecords(Three);

        // Act
        Grid.DuplicateRowCommand.Execute(Grid.Rows[0]);
        _scheduler.Flush();

        // Assert
        Assert.That(Ids(_document.Text), Is.EqualTo("1,1,2,3"));
        Assert.That(Grid.PendingRowSelection, Is.EqualTo(1));
        Assert.That(Grid.Rows, Has.Count.EqualTo(4));
    }

    [Test]
    public void AddRow_AfterARow_AddsAnEmptyElementOfTheSameName()
    {
        // Arrange
        ShowRecords(Three);

        // Act
        Grid.AddRowCommand.Execute(Grid.Rows[1]);

        // Assert
        Assert.That(Ids(_document.Text), Is.EqualTo("1,2,-,3"));
        Assert.That(Grid.PendingRowSelection, Is.EqualTo(2));
    }

    [Test]
    public void AddRow_NoRowChosen_GoesAfterTheLastRow()
    {
        // Arrange
        ShowRecords(Three);

        // Act
        Grid.AddRowCommand.Execute(null);

        // Assert
        Assert.That(Ids(_document.Text), Is.EqualTo("1,2,3,-"));
    }

    [Test]
    public void MoveRowUp_SecondRow_SwapsItWithTheFirst()
    {
        // Arrange
        ShowRecords(Three);

        // Act
        Grid.MoveRowUpCommand.Execute(Grid.Rows[1]);

        // Assert
        Assert.That(_document.Text, Is.EqualTo("<inv>\n  <item id=\"2\"/>\n  <item id=\"1\"/>\n  <item id=\"3\"/>\n</inv>"));
        Assert.That(Grid.PendingRowSelection, Is.EqualTo(0));
    }

    [Test]
    public void MoveRowDown_SecondRow_SwapsItWithTheThird()
    {
        // Arrange
        ShowRecords(Three);

        // Act
        Grid.MoveRowDownCommand.Execute(Grid.Rows[1]);

        // Assert
        Assert.That(Ids(_document.Text), Is.EqualTo("1,3,2"));
        Assert.That(Grid.PendingRowSelection, Is.EqualTo(2));
    }

    [Test]
    public void MoveRow_AtTheEnds_CannotExecute()
    {
        // Arrange
        ShowRecords(Three);

        // Act / Assert
        Assert.That(Grid.MoveRowUpCommand.CanExecute(Grid.Rows[0]), Is.False);
        Assert.That(Grid.MoveRowDownCommand.CanExecute(Grid.Rows[2]), Is.False);
        Assert.That(Grid.MoveRowUpCommand.CanExecute(Grid.Rows[2]), Is.True);
        Assert.That(Grid.MoveRowDownCommand.CanExecute(Grid.Rows[0]), Is.True);
        Assert.That(Grid.DeleteRowCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void MoveRow_RowsWithOtherElementsBetween_LeavesThoseWhereTheyWere()
    {
        // Arrange
        ShowRecords("<inv>\n  <item id=\"1\"/>\n  <other/>\n  <item id=\"2\"/>\n</inv>");

        // Act
        Grid.MoveRowDownCommand.Execute(Grid.Rows[0]);

        // Assert
        Assert.That(_document.Text, Is.EqualTo("<inv>\n  <item id=\"2\"/>\n  <other/>\n  <item id=\"1\"/>\n</inv>"));
    }

    [Test]
    public void RowCommands_TextChangedSinceTheGridWasBuilt_AreRefused()
    {
        // Arrange
        ShowRecords(Three);
        GridRowViewModel row = Grid.Rows[0];
        _document.Text = Three + "\n";

        // Act
        Grid.DeleteRowCommand.Execute(row);

        // Assert
        Assert.That(_document.Text, Is.EqualTo(Three + "\n"));
        Assert.That(Grid.PendingRowSelection, Is.Null);
        Assert.That(Grid.Status, Does.Contain("changed"));
    }

    [Test]
    public void RowCommands_EditedRows_AreOneChangeOfTheTextEach()
    {
        // Arrange
        ShowRecords(Three);
        int changes = 0;
        _document.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(DocumentViewModel.Text) ? 1 : 0;

        // Act
        Grid.DuplicateRowCommand.Execute(Grid.Rows[0]);

        // Assert
        Assert.That(changes, Is.EqualTo(1));
    }

    [Test]
    public void Choose_NoRepeatsAnywhere_FallsBackToTheNearestElementWithChildren()
    {
        // Arrange
        System.Xml.Linq.XElement leaf = System.Xml.Linq.XDocument.Parse("<a><b><c/></b></a>").Root!.Element("b")!.Element("c")!;

        // Act
        System.Xml.Linq.XElement chosen = XmlGridViewModel.Choose(leaf);

        // Assert
        Assert.That(chosen.Name.LocalName, Is.EqualTo("b"));
    }

    // ── Editing ───────────────────────────────────────────────────────────────

    private const string Records = "<inv>\n  <item id=\"1\"><name>A</name></item>\n  <item id=\"2\"><qty>5</qty></item>\n</inv>";

    private void ShowRecords(string text = Records)
    {
        _document.Text = text;
        _scheduler.Flush();
        _document.SetCaret(2, 5);
        _document.ViewMode = DocumentViewMode.Grid;
        _scheduler.Flush();
    }

    [Test]
    public void CellEdit_Attribute_ChangesOnlyThatValueInTheDocumentAndRebuilds()
    {
        // Arrange
        ShowRecords();
        GridCellViewModel cell = Grid.Rows[0].Cells[0];

        // Act
        cell.Text = "9";
        _scheduler.Flush();

        // Assert
        Assert.That(_document.Text, Is.EqualTo(Records.Replace("id=\"1\"", "id=\"9\"", System.StringComparison.Ordinal)));
        Assert.That(_document.IsDirty, Is.True);
        Assert.That(Grid.Rows[0].Cells[0].Text, Is.EqualTo("9"));
    }

    [Test]
    public void CellEdit_ChildElementText_IsWrittenIntoTheElement()
    {
        // Arrange
        ShowRecords();

        // Act
        Grid.Rows[0].Cells[1].Text = "Zed & Co";
        _scheduler.Flush();

        // Assert
        Assert.That(_document.Text, Does.Contain("<name>Zed &amp; Co</name>"));
        Assert.That(Grid.Rows[0].Cells[1].Text, Is.EqualTo("Zed & Co"));
    }

    [Test]
    public void CellEdit_MissingChild_AddsTheElementToTheRow()
    {
        // Arrange
        ShowRecords();
        GridCellViewModel gap = Grid.Rows[0].Cells[2];
        Assert.That(gap.Kind, Is.EqualTo(GridCellKind.Missing));
        Assert.That(gap.IsEditable, Is.True);

        // Act
        gap.Text = "7";
        _scheduler.Flush();

        // Assert
        Assert.That(_document.Text, Does.Contain("<item id=\"1\"><name>A</name><qty>7</qty></item>"));
        Assert.That(Grid.Rows[0].Cells[2].Kind, Is.EqualTo(GridCellKind.Element));
    }

    [Test]
    public void CellEdit_MissingAttribute_AddsItToTheRow()
    {
        // Arrange
        ShowRecords("<inv>\n  <item id=\"1\" flag=\"y\"/>\n  <item id=\"2\"/>\n</inv>");

        // Act
        Grid.Rows[1].Cells[1].Text = "n";
        _scheduler.Flush();

        // Assert
        Assert.That(_document.Text, Does.Contain("<item id=\"2\" flag=\"n\"/>"));
    }

    [Test]
    public void CellEdit_EmptyValueInAGap_ChangesNothing()
    {
        // Arrange
        ShowRecords();
        string before = _document.Text;

        // Act
        Grid.Rows[0].Cells[2].Text = string.Empty;

        // Assert: nothing to add.
        Assert.That(_document.Text, Is.EqualTo(before));
    }

    [Test]
    public void CellEdit_SummaryCell_IsNotEditable()
    {
        // Arrange
        ShowGrid(3, 10);
        GridCellViewModel parts = Grid.Rows[0].Cells[2];
        string before = _document.Text;

        // Act
        parts.Text = "x";

        // Assert
        Assert.That(parts.IsEditable, Is.False);
        Assert.That(parts.Text, Is.EqualTo("{2 children}"));
        Assert.That(_document.Text, Is.EqualTo(before));
    }

    [Test]
    public void CellEdit_TextChangedSinceTheGridWasBuilt_IsRefusedAndTheCellShowsTheOldValue()
    {
        // Arrange
        ShowRecords();
        GridCellViewModel cell = Grid.Rows[0].Cells[0];
        _document.Text = Records + "\n";

        // Act
        cell.Text = "9";

        // Assert
        Assert.That(cell.Text, Is.EqualTo("1"));
        Assert.That(_document.Text, Is.EqualTo(Records + "\n"));
        Assert.That(Grid.Status, Does.Contain("changed"));
    }

    [Test]
    public void CellEdit_TextNotWellFormedSinceTheGridWasBuilt_IsRefused()
    {
        // Arrange
        ShowRecords();
        GridCellViewModel cell = Grid.Rows[0].Cells[0];
        _document.Text = Records + "<";
        _scheduler.Flush();

        // Act
        cell.Text = "9";

        // Assert
        Assert.That(cell.Text, Is.EqualTo("1"));
        Assert.That(_document.Text, Is.EqualTo(Records + "<"));
    }

    [Test]
    public void CellEdit_MissingChildOfANamespacedColumn_IsNotEditable()
    {
        // Arrange
        ShowRecords("<inv xmlns:p=\"urn:p\">\n  <item id=\"1\"><p:name>A</p:name></item>\n  <item id=\"2\"/>\n</inv>");

        // Act / Assert
        Assert.That(Grid.Rows[1].Cells[1].Kind, Is.EqualTo(GridCellKind.Missing));
        Assert.That(Grid.Rows[1].Cells[1].IsEditable, Is.False);
    }

    [Test]
    public void CellEdit_ElementWithAComment_IsNotEditable()
    {
        // Arrange
        ShowRecords("<inv><item><name>A<!--c-->B</name></item><item><name>C</name></item></inv>");

        // Act / Assert
        Assert.That(Grid.Rows[0].Cells[0].IsEditable, Is.False);
        Assert.That(Grid.Rows[1].Cells[0].IsEditable, Is.True);
    }

    [Test]
    public void CellEdit_RowOfSimpleValues_EditsTheRowsOwnText()
    {
        // Arrange
        ShowRecords("<r><tag>a</tag><tag>b</tag></r>");

        // Act
        Grid.Rows[1].Cells[0].Text = "z";
        _scheduler.Flush();

        // Assert
        Assert.That(_document.Text, Is.EqualTo("<r><tag>a</tag><tag>z</tag></r>"));
    }


}
