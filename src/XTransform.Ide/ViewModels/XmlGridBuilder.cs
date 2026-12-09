using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace XTransform.Ide.ViewModels;

/// <summary>What the grid shows for one context element.</summary>
/// <param name="Columns">The columns.</param>
/// <param name="Rows">The rows (at most the limit given to <see cref="XmlGridBuilder.Build"/>).</param>
/// <param name="TotalRows">How many rows there are before the limit.</param>
internal sealed record GridData(IReadOnlyList<GridColumnViewModel> Columns, IReadOnlyList<GridRowViewModel> Rows, int TotalRows);

/// <summary>
/// Works out the table for an element: the rows are its child elements that repeat (the most common child name), or all of its children when
/// none repeats; the columns are the attributes and child elements found across the rows, in the order first seen.
/// </summary>
internal static class XmlGridBuilder
{
    private const string NameKey = "#name";
    private const string TextKey = "#text";

    /// <summary>Builds the table.</summary>
    /// <param name="context">The element whose children are the rows.</param>
    /// <param name="maxRows">The most rows to create.</param>
    /// <returns>The table.</returns>
    public static GridData Build(XElement context, int maxRows)
    {
        List<XElement> children = context.Elements().ToList();
        XName? repeated = RepeatedName(children);
        List<XElement> chosen = repeated is null ? children : children.Where(e => e.Name == repeated).ToList();
        bool mixedNames = repeated is null && children.Select(e => e.Name).Distinct().Count() > 1;
        List<XElement> rows = chosen.Count > maxRows ? chosen.GetRange(0, maxRows) : chosen;

        List<GridColumnViewModel> columns = new List<GridColumnViewModel>();
        HashSet<string> seen = new HashSet<string>(System.StringComparer.Ordinal);
        if (mixedNames)
        {
            Add(columns, seen, NameKey, "(element)");
        }

        foreach (XElement row in rows)
        {
            foreach (XAttribute attribute in row.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                Add(columns, seen, "@" + attribute.Name, "@" + Qualified(row, attribute.Name, isAttribute: true));
            }

            foreach (XElement child in row.Elements())
            {
                Add(columns, seen, "<" + child.Name, Qualified(row, child.Name, isAttribute: false));
            }

            if (HasOwnText(row))
            {
                Add(columns, seen, TextKey, "(text)");
            }
        }

        List<GridRowViewModel> result = new List<GridRowViewModel>(rows.Count);
        foreach (XElement row in rows)
        {
            GridCellViewModel[] cells = new GridCellViewModel[columns.Count];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = CellFor(row, columns[i].Key);
            }

            result.Add(new GridRowViewModel(row, cells));
        }

        return new GridData(columns, result, chosen.Count);
    }

    /// <summary>The name that appears more than once among <paramref name="children"/> most often (the first such name on a tie).</summary>
    /// <param name="children">Sibling elements.</param>
    /// <returns>The name, or <see langword="null"/> when no name repeats.</returns>
    internal static XName? RepeatedName(IReadOnlyList<XElement> children)
    {
        Dictionary<XName, int> counts = new Dictionary<XName, int>();
        List<XName> order = new List<XName>();
        foreach (XElement child in children)
        {
            if (counts.TryGetValue(child.Name, out int n))
            {
                counts[child.Name] = n + 1;
            }
            else
            {
                counts[child.Name] = 1;
                order.Add(child.Name);
            }
        }

        XName? best = null;
        int bestCount = 1;
        foreach (XName name in order)
        {
            if (counts[name] > bestCount)
            {
                best = name;
                bestCount = counts[name];
            }
        }

        return best;
    }

    private static void Add(List<GridColumnViewModel> columns, HashSet<string> seen, string key, string header)
    {
        if (seen.Add(key))
        {
            columns.Add(new GridColumnViewModel(key, header));
        }
    }

    private static string Qualified(XElement scope, XName name, bool isAttribute)
    {
        if (name.Namespace == XNamespace.None || (isAttribute && name.NamespaceName.Length == 0))
        {
            return name.LocalName;
        }

        string? prefix = scope.GetPrefixOfNamespace(name.Namespace);
        return string.IsNullOrEmpty(prefix) ? name.LocalName : prefix + ":" + name.LocalName;
    }

    // Text directly in an element that has no child elements (a list of simple values such as <tag>a</tag><tag>b</tag>).
    private static bool HasOwnText(XElement row) => !row.HasElements && !string.IsNullOrWhiteSpace(row.Value);

    private static GridCellViewModel CellFor(XElement row, string key)
    {
        if (key == NameKey)
        {
            return new GridCellViewModel(GridCellKind.ElementName, row.Name.LocalName, null, null, row, key, false);
        }

        if (key == TextKey)
        {
            if (row.HasElements)
            {
                return new GridCellViewModel(GridCellKind.Missing, string.Empty, null, null, row, key, false);
            }

            return new GridCellViewModel(GridCellKind.Text, row.Value, row, null, row, key, IsPlainText(row));
        }

        if (key[0] == '@')
        {
            XAttribute? attribute = row.Attributes().FirstOrDefault(a => !a.IsNamespaceDeclaration && "@" + a.Name == key);
            return attribute is null
                ? new GridCellViewModel(GridCellKind.Missing, string.Empty, null, null, row, key, CanFill(key))
                : new GridCellViewModel(GridCellKind.Attribute, attribute.Value, attribute, null, row, key, true);
        }

        List<XElement> matches = row.Elements().Where(e => "<" + e.Name == key).ToList();
        if (matches.Count == 0)
        {
            // A new child goes at the end of the row, which only makes sense when the row holds elements and whitespace.
            return new GridCellViewModel(GridCellKind.Missing, string.Empty, null, null, row, key, CanFill(key) && !HasText(row));
        }

        if (matches.Count > 1)
        {
            string text = "{" + matches.Count.ToString(CultureInfo.InvariantCulture) + " x " + matches[0].Name.LocalName + "}";
            return new GridCellViewModel(GridCellKind.Summary, text, null, row, row, key, false);
        }

        XElement child = matches[0];
        if (child.HasElements || child.Nodes().OfType<XCData>().Any())
        {
            int count = child.Elements().Count();
            string text = child.HasElements
                ? "{" + count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " child}" : " children}")
                : "{CDATA}";
            return new GridCellViewModel(GridCellKind.Summary, text, child, child.HasElements ? child : null, row, key, false);
        }

        return new GridCellViewModel(GridCellKind.Element, child.Value, child, null, row, key, IsPlainText(child));
    }

    // Text and nothing else: no comments or processing instructions that an edit would have to preserve.
    private static bool IsPlainText(XElement element) => element.Nodes().All(n => n is XText && n is not XCData);

    private static bool HasText(XElement element) => element.Nodes().Any(n => n is XText text && !string.IsNullOrWhiteSpace(text.Value));

    // A gap can be filled in only for a name without a namespace: the prefix to write would be a guess.
    private static bool CanFill(string key) => key.IndexOf('{') < 0;
}
