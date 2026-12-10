using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>The table of repeating elements. Its columns come from the model, so they are created here in code.</summary>
internal sealed partial class XmlGridView : System.Windows.Controls.UserControl
{
    private XmlGridViewModel? _model;
    private (int Row, int Column)? _restore;
    private int _lastColumn;
    private string[] _columnKeys = Array.Empty<string>();

    /// <summary>Initializes the view.</summary>
    public XmlGridView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_model is not null)
        {
            _model.ColumnsChanged -= OnColumnsChanged;
            _model.Refreshed -= OnRefreshed;
        }

        _model = e.NewValue as XmlGridViewModel;
        if (_model is not null)
        {
            _model.ColumnsChanged += OnColumnsChanged;
            _model.Refreshed += OnRefreshed;
        }

        BuildColumns();
    }

    private void OnColumnsChanged(object? sender, EventArgs e) => BuildColumns();

    // The columns are replaced only when they differ: an edit rebuilds the rows but leaves the columns, and the grid keeps its place.
    private void BuildColumns()
    {
        string[] keys = _model is null ? Array.Empty<string>() : _model.Columns.Select(c => c.Key + "\n" + c.Header).ToArray();
        if (keys.SequenceEqual(_columnKeys, StringComparer.Ordinal))
        {
            return;
        }

        _columnKeys = keys;
        // A current cell that belongs to a column about to be removed would send the grid to a cell that no longer exists.
        Table.CurrentCell = default;
        Table.UnselectAllCells();
        Table.Columns.Clear();
        if (_model is null)
        {
            return;
        }

        for (int i = 0; i < _model.Columns.Count; i++)
        {
            Table.Columns.Add(new DataGridTextColumn
            {
                Header = _model.Columns[i].Header,
                Binding = new Binding("Cells[" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "].Text") { Mode = BindingMode.TwoWay },
                IsReadOnly = false,
                MaxWidth = 400,
            });
        }
    }

    // Enter starts editing the current cell, and commits the edit when one is open; the cell stays selected. The grid's own Enter handling
    // also moves to the next row, which fails (an out-of-range index in its cell panel) once the table has been rebuilt under it.
    private void OnTablePreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter || System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None)
        {
            return;
        }

        e.Handled = true;
        if (e.OriginalSource is TextBox)
        {
            Table.CommitEdit(DataGridEditingUnit.Cell, true);
        }
        else if (Table.CurrentCell.Item is not null)
        {
            Table.BeginEdit();
        }
    }

    // Cells that cannot be edited (a count, an element name, text with comments in it) do not open an editor.
    private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        if (CellOf(e.Row.Item, e.Column) is not { IsEditable: true })
        {
            e.Cancel = true;
        }
    }

    // After an edit the table is rebuilt from the changed text; remember where the user was so the selection can go back there.
    private void OnCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        // Push the typed text into the cell now, so the document changes before the grid goes back to showing values.
        if (e.EditAction == DataGridEditAction.Commit && e.EditingElement is TextBox box)
        {
            BindingOperations.GetBindingExpression(box, TextBox.TextProperty)?.UpdateSource();
        }

        _restore = (Table.Items.IndexOf(e.Row.Item), e.Column.DisplayIndex);
    }

    // The column the user was in, so that after a row command (which rebuilds the rows) the selection stays in that column.
    private void OnCurrentCellChanged(object? sender, EventArgs e)
    {
        if (Table.CurrentCell.Column is { } column && Table.Columns.IndexOf(column) is >= 0 and var index)
        {
            _lastColumn = index;
        }
    }

    // After a rebuild the grid has lost its selection: put it back on the cell that was edited, or on the row a row command asked for.
    private void OnRefreshed(object? sender, EventArgs e)
    {
        (int Row, int Column)? position = _restore;
        _restore = null;
        if (_model?.PendingRowSelection is { } row)
        {
            _model.PendingRowSelection = null;
            position = (row, _lastColumn);
        }

        if (position is not { } target)
        {
            return;
        }

        Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Background,
            new Action(() =>
            {
                if (target.Row >= 0 && target.Row < Table.Items.Count && target.Column >= 0 && target.Column < Table.Columns.Count)
                {
                    Table.CurrentCell = new DataGridCellInfo(Table.Items[target.Row], Table.Columns[target.Column]);
                    Table.SelectedCells.Clear();
                    Table.SelectedCells.Add(Table.CurrentCell);
                }
            }));
    }

    private GridCellViewModel? CellOf(object? item, DataGridColumn column)
    {
        int index = Table.Columns.IndexOf(column);
        return item is GridRowViewModel row && index >= 0 && index < row.Cells.Count ? row.Cells[index] : null;
    }

    // A summary cell opens the element it stands for; a cell that cannot be edited shows its row in the text. An editable cell's double
    // click starts editing, which the grid does by itself.
    private void OnTableDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_model is null || Table.CurrentCell.Item is not GridRowViewModel row)
        {
            return;
        }

        GridCellViewModel? cell = CellOf(row, Table.CurrentCell.Column);
        if (cell?.DrillTarget is not null)
        {
            _model.DrillDownCommand.Execute(cell);
        }
        else if (cell is { IsEditable: false })
        {
            _model.GoToRow(row);
        }
    }
}
