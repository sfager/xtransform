using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace XTransform.Ide.ViewModels;

/// <summary>What a grid cell holds.</summary>
internal enum GridCellKind
{
    /// <summary>An attribute's value.</summary>
    Attribute,

    /// <summary>The text of a child element with no element children.</summary>
    Element,

    /// <summary>The row element's own text.</summary>
    Text,

    /// <summary>The row element's name (shown when the rows are not all the same element).</summary>
    ElementName,

    /// <summary>A child element with element children, or several children of the same name: shown as a count, opened by drilling down.</summary>
    Summary,

    /// <summary>This row has nothing in this column.</summary>
    Missing,
}

/// <summary>A column of the grid.</summary>
/// <param name="Key">Identifies the column across rows (<c>@id</c> for an attribute, <c>&lt;name</c> for a child, <c>#text</c>, <c>#name</c>; names in Clark notation).</param>
/// <param name="Header">What the header shows.</param>
internal sealed record GridColumnViewModel(string Key, string Header);

/// <summary>One cell of one row. Setting <see cref="Text"/> on an editable cell asks the grid to write the change into the document.</summary>
internal sealed class GridCellViewModel : ObservableObject
{
    private string _text;

    internal GridCellViewModel(GridCellKind kind, string text, XObject? node, XElement? drillTarget, XElement row, string columnKey, bool isEditable)
    {
        Kind = kind;
        _text = text;
        Node = node;
        DrillTarget = drillTarget;
        Row = row;
        ColumnKey = columnKey;
        IsEditable = isEditable;
    }

    /// <summary>What the cell holds.</summary>
    public GridCellKind Kind { get; }

    /// <summary>The attribute or element the cell shows, or <see langword="null"/> for a missing cell and the row's own name.</summary>
    public XObject? Node { get; }

    /// <summary>The element to open when the user drills down into the cell, or <see langword="null"/> when it holds plain text.</summary>
    public XElement? DrillTarget { get; }

    /// <summary>The row's element.</summary>
    public XElement Row { get; }

    /// <summary>The key of the cell's column (see <see cref="GridColumnViewModel.Key"/>).</summary>
    public string ColumnKey { get; }

    /// <summary>Whether the cell can be edited: plain attribute and text values, and gaps that can be filled in.</summary>
    public bool IsEditable { get; }

    /// <summary>Called with the new text when the user edits the cell; returns whether the document accepted the change.</summary>
    internal Func<GridCellViewModel, string, bool>? Commit { get; set; }

    /// <summary>The text shown. Setting it on an editable cell changes the document; a change the document refuses is shown reverted.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (string.Equals(_text, value, StringComparison.Ordinal))
            {
                return;
            }

            if (IsEditable && Commit?.Invoke(this, value) == true)
            {
                _text = value;
            }

            // Either way the cell shows what the document now says.
            OnPropertyChanged();
        }
    }
}

/// <summary>One row of the grid: an element and its cells, one per column.</summary>
internal sealed class GridRowViewModel
{
    internal GridRowViewModel(XElement element, IReadOnlyList<GridCellViewModel> cells)
    {
        Element = element;
        Cells = cells;
        IXmlLineInfo info = element;
        if (info.HasLineInfo())
        {
            Line = info.LineNumber;
            Column = info.LinePosition;
        }
    }

    /// <summary>The element the row stands for.</summary>
    public XElement Element { get; }

    /// <summary>The cells, in column order.</summary>
    public IReadOnlyList<GridCellViewModel> Cells { get; }

    /// <summary>The element's line in the text; 0 when unknown.</summary>
    public int Line { get; }

    /// <summary>The element's column in the text; 0 when unknown.</summary>
    public int Column { get; }
}
