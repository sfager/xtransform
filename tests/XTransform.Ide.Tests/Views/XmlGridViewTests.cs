using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;
using XTransform.Ide.Views;

namespace XTransform.Ide.Tests.Views;

// The grid's keyboard editing runs through WPF's own DataGrid, so it is tested in a real window on an STA thread.
[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class XmlGridViewTests
{
    private const string Records = "<inv>\n  <item id=\"1\"><name>A</name></item>\n  <item id=\"2\"><qty>5</qty></item>\n</inv>";

    private FakeWorkScheduler _scheduler = null!;
    private XmlDocumentViewModel _document = null!;
    private MainWindow _window = null!;
    private DataGrid _table = null!;

    [SetUp]
    public void SetUp()
    {
        _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        _scheduler = new FakeWorkScheduler();
        MainViewModel main = new MainViewModel(new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(),
            new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());
        main.NewXmlCommand.Execute(null);
        _document = (XmlDocumentViewModel)main.ActiveDocument!;
        _document.Text = Records;
        _document.SetCaret(2, 5);
        _window = new MainWindow { DataContext = main, Width = 1000, Height = 500 };
        _window.Show();
        _document.ViewMode = DocumentViewMode.Grid;
        _scheduler.Flush();
        Pump();
        _table = Find<DataGrid>(_window)!;
    }

    [TearDown]
    public void TearDown() => _window.Close();

    private static void Pump()
    {
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
    }

    private static T? Find<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T hit)
            {
                return hit;
            }

            T? deeper = Find<T>(child);
            if (deeper is not null)
            {
                return deeper;
            }
        }

        return null;
    }

    private void SelectCell(int row, int column)
    {
        _table.CurrentCell = new DataGridCellInfo(_table.Items[row], _table.Columns[column]);
        _table.SelectedCells.Clear();
        _table.SelectedCells.Add(_table.CurrentCell);
    }

    private static void PressEnter(UIElement target)
    {
        KeyEventArgs args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(args);
    }


    private Button ButtonNamed(string automationName)
    {
        Button? found = null;
        void Search(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root) && found is null; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is Button b && System.Windows.Automation.AutomationProperties.GetName(b) == automationName)
                {
                    found = b;
                }
                else
                {
                    Search(child);
                }
            }
        }

        Search(_window);
        return found!;
    }

    [Test]
    public void RowButtons_FollowTheCurrentRow_AndDuplicateKeepsTheSelectionOnTheNewRow()
    {
        // Arrange
        SelectCell(0, 0);
        Pump();
        Button duplicate = ButtonNamed("Duplicate the current row");
        Button up = ButtonNamed("Move the current row up");
        Button down = ButtonNamed("Move the current row down");

        // Assert: the first row cannot move up, the last cannot move down.
        Assert.That(duplicate.IsEnabled, Is.True);
        Assert.That(up.IsEnabled, Is.False);
        Assert.That(down.IsEnabled, Is.True);

        // Act
        duplicate.Command.Execute(duplicate.CommandParameter);
        _scheduler.Flush();
        Pump();
        Pump();

        // Assert
        Assert.That(_document.Text, Does.Contain("<item id=\"1\"><name>A</name></item>\n  <item id=\"1\"><name>A</name></item>"));
        Assert.That(_table.Items.IndexOf(_table.CurrentCell.Item), Is.EqualTo(1));
    }
    [Test]
    public void Enter_OnACell_StartsEditingAndEnterAgainCommitsIntoTheDocument()
    {
        // Arrange
        SelectCell(0, 1);

        // Act
        PressEnter(_table);
        Pump();
        TextBox editor = Find<TextBox>(_table)!;
        editor.Text = "Zed";
        PressEnter(editor);
        _scheduler.Flush();
        Pump();

        // Assert
        Assert.That(_document.Text, Does.Contain("<name>Zed</name>"));
        Assert.That(Find<TextBox>(_table), Is.Null);
    }

    [Test]
    public void Enter_AfterAnEditHasRebuiltTheTable_DoesNotFail()
    {
        // Arrange: edit a cell with Enter, let the table rebuild, then use Enter on the same place again (it crashed the DataGrid).
        SelectCell(0, 1);
        PressEnter(_table);
        Pump();
        Find<TextBox>(_table)!.Text = "Zed";
        PressEnter(Find<TextBox>(_table)!);
        _scheduler.Flush();
        Pump();

        // Act / Assert
        Assert.DoesNotThrow(() =>
        {
            PressEnter(_table);
            Pump();
            PressEnter(Find<TextBox>(_table) ?? (UIElement)_table);
            _scheduler.Flush();
            Pump();
        });
    }

    [Test]
    public void Enter_OnACellThatCannotBeEdited_DoesNotOpenAnEditor()
    {
        // Arrange: a document whose second column holds a count.
        _document.Text = "<inv><item><p><a/><b/></p></item><item><p><a/></p></item></inv>";
        _scheduler.Flush();
        Pump();
        SelectCell(0, 0);

        // Act
        PressEnter(_table);
        Pump();

        // Assert
        Assert.That(Find<TextBox>(_table), Is.Null);
    }
}
