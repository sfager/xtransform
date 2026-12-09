using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Views;

/// <summary>The table of repeating elements. Its columns come from the model, so they are created here in code.</summary>
internal sealed partial class XmlGridView : System.Windows.Controls.UserControl
{
    private XmlGridViewModel? _model;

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
        }

        _model = e.NewValue as XmlGridViewModel;
        if (_model is not null)
        {
            _model.ColumnsChanged += OnColumnsChanged;
        }

        BuildColumns();
    }

    private void OnColumnsChanged(object? sender, EventArgs e) => BuildColumns();

    private void BuildColumns()
    {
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
                Binding = new Binding("Cells[" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "].Text") { Mode = BindingMode.OneWay },
                IsReadOnly = true,
                MaxWidth = 400,
            });
        }
    }

    // A summary cell opens the element it stands for; any other cell shows its row in the text.
    private void OnTableDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_model is null || Table.CurrentCell.Item is not GridRowViewModel row)
        {
            return;
        }

        int column = Table.Columns.IndexOf(Table.CurrentCell.Column);
        GridCellViewModel? cell = column >= 0 && column < row.Cells.Count ? row.Cells[column] : null;
        if (cell?.DrillTarget is not null)
        {
            _model.DrillDownCommand.Execute(cell);
        }
        else
        {
            _model.GoToRow(row);
        }
    }
}
