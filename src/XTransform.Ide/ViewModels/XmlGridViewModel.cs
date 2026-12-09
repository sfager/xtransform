using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Xml.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>
/// The table view of one XML document. While it is active it is rebuilt (off the UI thread) shortly after typing stops and follows the
/// editor's caret: the context is the nearest element around the caret that has repeating children. Drilling down and going up
/// change the context until the caret moves again.
/// </summary>
internal sealed partial class XmlGridViewModel : ObservableObject
{
    /// <summary>How long editing must pause before the grid is rebuilt.</summary>
    internal static readonly TimeSpan RebuildDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>How long the caret must rest before the grid follows it.</summary>
    internal static readonly TimeSpan FollowDelay = TimeSpan.FromMilliseconds(150);

    /// <summary>The most rows the grid creates.</summary>
    internal const int MaxRows = 5000;

    private readonly IWorkScheduler _scheduler;
    private readonly DocumentViewModel _document;
    private IDisposable? _pendingBuild;
    private IDisposable? _pendingFollow;
    private XDocument? _tree;
    private int[]? _contextPath;
    private (int Line, int Column)? _ownNavigation;
    private string? _builtFrom;
    private bool _active;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private string _contextText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpCommand))]
    private bool _canGoUp;

    /// <summary>Creates the grid for <paramref name="document"/>. It stays idle until <see cref="IsActive"/> is set.</summary>
    /// <param name="scheduler">Delays and backgrounds the rebuild.</param>
    /// <param name="document">The document shown.</param>
    public XmlGridViewModel(IWorkScheduler scheduler, DocumentViewModel document)
    {
        _scheduler = scheduler;
        _document = document;
    }

    /// <summary>Raised when the columns have changed (the view creates its columns again).</summary>
    public event EventHandler? ColumnsChanged;

    /// <summary>Raised each time the table has been rebuilt (the view puts the selection back).</summary>
    public event EventHandler? Refreshed;

    /// <summary>The columns of the current table.</summary>
    public IReadOnlyList<GridColumnViewModel> Columns { get; private set; } = Array.Empty<GridColumnViewModel>();

    /// <summary>The rows of the current table.</summary>
    public ObservableCollection<GridRowViewModel> Rows { get; } = new ObservableCollection<GridRowViewModel>();

    /// <summary>True while the document is shown as a grid; the grid only works then.</summary>
    public bool IsActive
    {
        get => _active;
        set
        {
            if (_active == value)
            {
                return;
            }

            _active = value;
            if (value)
            {
                _document.PropertyChanged += OnDocumentChanged;
                _contextPath = null;
                ScheduleBuild(TimeSpan.Zero);
            }
            else
            {
                _document.PropertyChanged -= OnDocumentChanged;
                _pendingBuild?.Dispose();
                _pendingFollow?.Dispose();
            }
        }
    }

    /// <summary>Opens the element a summary cell stands for as the new context.</summary>
    /// <param name="cell">The cell the user opened.</param>
    [RelayCommand]
    private void DrillDown(GridCellViewModel? cell)
    {
        if (cell?.DrillTarget is { } target && _tree is not null)
        {
            Show(target);
        }
    }

    /// <summary>Makes the context's parent element the context.</summary>
    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private void Up()
    {
        if (_tree is not null && ResolveContext(_tree)?.Parent is { } parent)
        {
            Show(parent);
        }
    }

    /// <summary>Shows a row's element in the text editor (without taking the keyboard focus).</summary>
    /// <param name="row">The row.</param>
    public void GoToRow(GridRowViewModel? row)
    {
        if (row is not null && row.Line > 0)
        {
            // The caret move this causes must not change the context the user is looking at.
            _ownNavigation = (row.Line, row.Column);
            _document.RequestNavigation(row.Line, row.Column, takeFocus: false);
        }
    }

    private void OnDocumentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.Text))
        {
            ScheduleBuild(RebuildDelay);
        }
        else if (e.PropertyName == nameof(DocumentViewModel.CaretPosition))
        {
            _pendingFollow?.Dispose();
            _pendingFollow = _scheduler.Schedule(FollowDelay, _ => 0, _ => FollowCaret());
        }
    }

    // ── Building ──────────────────────────────────────────────────────────────

    private void ScheduleBuild(TimeSpan delay)
    {
        _pendingBuild?.Dispose();
        if (_document.Text.Length > XmlTreeViewModel.MaxChars)
        {
            ClearTable();
            _tree = null;
            Status = "The grid is not shown for documents this large.";
            return;
        }

        string text = _document.Text;
        _pendingBuild = _scheduler.Schedule(
            delay,
            _ => XmlTreeParser.Parse(text),
            parsed =>
            {
                _pendingBuild = null;
                if (_active)
                {
                    Apply(parsed, text);
                }
            });
    }

    private void Apply(XDocument? parsed, string text)
    {
        if (parsed is null)
        {
            Status = _tree is null ? "Not well-formed." : "Not well-formed: showing the last good grid.";
            return;
        }

        _tree = parsed;
        _builtFrom = text;
        XElement? context = ResolveContext(parsed) ?? ContextAtCaret(parsed);
        if (context is null)
        {
            ClearTable();
            Status = "No elements.";
            return;
        }

        Show(context);
    }

    private void Show(XElement context)
    {
        _contextPath = IndexPathOf(context);
        GridData data = XmlGridBuilder.Build(context, MaxRows);
        Columns = data.Columns;
        Rows.Clear();
        foreach (GridRowViewModel row in data.Rows)
        {
            Rows.Add(row);
            foreach (GridCellViewModel cell in row.Cells)
            {
                cell.Commit = CommitCell;
            }
        }

        ContextText = XmlTreeParser.PathOf(context);
        CanGoUp = context.Parent is not null;
        Status = data.TotalRows == 0
            ? "No child elements here."
            : data.TotalRows > MaxRows
                ? "Showing the first " + MaxRows + " of " + data.TotalRows + " rows."
                : data.TotalRows + (data.TotalRows == 1 ? " row" : " rows");
        ColumnsChanged?.Invoke(this, EventArgs.Empty);
        Refreshed?.Invoke(this, EventArgs.Empty);
    }

    private void ClearTable()
    {
        Columns = Array.Empty<GridColumnViewModel>();
        Rows.Clear();
        ContextText = string.Empty;
        CanGoUp = false;
        ColumnsChanged?.Invoke(this, EventArgs.Empty);
    }

    // ── Editing ───────────────────────────────────────────────────────────────

    // Turns a cell edit into a small change of the document text. The change is worked out against the text the table was built from, so
    // it is refused when the text has moved on; the table is then rebuilt and the cell shows what the document says.
    private bool CommitCell(GridCellViewModel cell, string value)
    {
        if (_tree is null || _builtFrom is null || !string.Equals(_builtFrom, _document.Text, StringComparison.Ordinal))
        {
            Status = "The document changed; the table is being refreshed. Edit again.";
            ScheduleBuild(TimeSpan.Zero);
            return false;
        }

        TextEdit? edit = EditFor(_builtFrom, cell, value);
        if (edit is null)
        {
            Status = "This cell cannot be edited here; use the text view.";
            return false;
        }

        _document.ApplyEdit(edit.Value);
        // Show the result now rather than after the typing pause.
        ScheduleBuild(TimeSpan.Zero);
        return true;
    }

    private static TextEdit? EditFor(string text, GridCellViewModel cell, string value)
    {
        switch (cell.Kind)
        {
            case GridCellKind.Attribute when cell.Node is XAttribute attribute:
                return XmlTextEdits.SetAttributeValue(text, attribute, value);
            case GridCellKind.Element or GridCellKind.Text when cell.Node is XElement element:
                return XmlTextEdits.SetElementText(text, element, value);
            case GridCellKind.Missing when value.Length == 0:
                return null;
            case GridCellKind.Missing when cell.ColumnKey[0] == '@':
                return XmlTextEdits.AddAttribute(text, cell.Row, cell.ColumnKey.Substring(1), value);
            case GridCellKind.Missing when cell.ColumnKey[0] == '<':
                return XmlTextEdits.AddChildElement(text, cell.Row, cell.ColumnKey.Substring(1), value);
            default:
                return null;
        }
    }

    // ── Context ───────────────────────────────────────────────────────────────

    private void FollowCaret()
    {
        if (_tree is null)
        {
            return;
        }

        if (_ownNavigation == _document.CaretPosition)
        {
            return;
        }

        _ownNavigation = null;
        XElement? context = ContextAtCaret(_tree);
        if (context is not null && !(_contextPath is not null && _contextPath.SequenceEqual(IndexPathOf(context))))
        {
            Show(context);
        }
    }

    private XElement? ContextAtCaret(XDocument tree)
    {
        (int line, int column) = _document.CaretPosition;
        XObject? at = XmlTreeViewModel.NodeAt(tree, line, column);
        XElement? element = at switch
        {
            XElement e => e,
            XAttribute a => a.Parent,
            XNode n => n.Parent,
            _ => null,
        };
        return element is null ? (tree.Root is null ? null : Choose(tree.Root)) : Choose(element);
    }

    /// <summary>The element whose children make the best table around <paramref name="element"/>.</summary>
    /// <param name="element">Where the user is.</param>
    /// <returns>The nearest ancestor-or-self with repeating children, else the nearest with any child elements, else the element itself.</returns>
    internal static XElement Choose(XElement element)
    {
        foreach (XElement candidate in element.AncestorsAndSelf())
        {
            if (XmlGridBuilder.RepeatedName(candidate.Elements().ToList()) is not null)
            {
                return candidate;
            }
        }

        return element.AncestorsAndSelf().FirstOrDefault(a => a.HasElements) ?? element;
    }

    private XElement? ResolveContext(XDocument tree)
    {
        if (_contextPath is null)
        {
            return null;
        }

        XElement? current = tree.Root;
        foreach (int index in _contextPath)
        {
            current = current?.Elements().ElementAtOrDefault(index);
        }

        return current;
    }

    private static int[] IndexPathOf(XElement element)
    {
        Stack<int> path = new Stack<int>();
        for (XElement? e = element; e?.Parent is { } parent; e = parent)
        {
            path.Push(parent.Elements().TakeWhile(c => !ReferenceEquals(c, e)).Count());
        }

        return path.ToArray();
    }
}
