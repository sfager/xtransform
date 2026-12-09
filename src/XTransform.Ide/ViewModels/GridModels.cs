using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;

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
/// <param name="Key">Identifies the column across rows (<c>@id</c> for an attribute, a child's expanded name, <c>#text</c>, <c>#name</c>).</param>
/// <param name="Header">What the header shows.</param>
internal sealed record GridColumnViewModel(string Key, string Header);

/// <summary>One cell of one row.</summary>
internal sealed class GridCellViewModel
{
    internal GridCellViewModel(GridCellKind kind, string text, XObject? node, XElement? drillTarget)
    {
        Kind = kind;
        Text = text;
        Node = node;
        DrillTarget = drillTarget;
    }

    /// <summary>What the cell holds.</summary>
    public GridCellKind Kind { get; }

    /// <summary>The text shown.</summary>
    public string Text { get; }

    /// <summary>The attribute or element the cell shows, or <see langword="null"/> for a missing cell and the row's own name.</summary>
    public XObject? Node { get; }

    /// <summary>The element to open when the user drills down into the cell, or <see langword="null"/> when it holds plain text.</summary>
    public XElement? DrillTarget { get; }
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
