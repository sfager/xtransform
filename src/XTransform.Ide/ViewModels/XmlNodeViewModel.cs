using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>What a tree node stands for.</summary>
internal enum XmlNodeKind
{
    /// <summary>An element.</summary>
    Element,

    /// <summary>An attribute.</summary>
    Attribute,

    /// <summary>Text (including CDATA).</summary>
    Text,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>A processing instruction.</summary>
    ProcessingInstruction,

    /// <summary>The stand-in shown under a collapsed node until it is expanded.</summary>
    Placeholder,
}

/// <summary>One node of the XML tree. Children are created when the node is first expanded, so a large document costs only what is opened.</summary>
internal sealed partial class XmlNodeViewModel : ObservableObject
{
    private const int MaxLabel = 80;
    private static readonly char[] s_lineBreaks = { (char)13, (char)10 };

    private readonly XmlTreeViewModel? _owner;
    private bool _loaded;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isSelected;

    internal XmlNodeViewModel(XmlTreeViewModel owner, XmlNodeViewModel? parent, XObject node)
    {
        _owner = owner;
        Parent = parent;
        Node = node;
        (Kind, Label, Detail) = Describe(node);
        IXmlLineInfo? info = node;
        if (info.HasLineInfo())
        {
            Line = info.LineNumber;
            Column = info.LinePosition;
        }

        if (HasChildren(node))
        {
            Children.Add(new XmlNodeViewModel());
        }
    }

    private XmlNodeViewModel()
    {
        Kind = XmlNodeKind.Placeholder;
        Label = string.Empty;
        Detail = string.Empty;
    }

    /// <summary>The underlying node; <see langword="null"/> for a placeholder.</summary>
    public XObject? Node { get; }

    /// <summary>The node's parent in the tree; <see langword="null"/> for a top-level node.</summary>
    public XmlNodeViewModel? Parent { get; }

    /// <summary>What the node is.</summary>
    public XmlNodeKind Kind { get; }

    /// <summary>The name or a short rendering of the node.</summary>
    public string Label { get; }

    /// <summary>A value shown after the label (an attribute's value, an element's lone text), possibly empty.</summary>
    public string Detail { get; }

    /// <summary>The node's line in the text; 0 when unknown.</summary>
    public int Line { get; }

    /// <summary>The node's column in the text; 0 when unknown.</summary>
    public int Column { get; }

    /// <summary>The children: attributes first, then content. Holds one placeholder until the node is expanded.</summary>
    public ObservableCollection<XmlNodeViewModel> Children { get; } = new ObservableCollection<XmlNodeViewModel>();

    /// <summary>The node's absolute XPath, needing no namespace bindings.</summary>
    public string XPath => Node is null ? string.Empty : XmlTreeParser.PathOf(Node);

    /// <summary>Creates the real children (idempotent).</summary>
    public void LoadChildren()
    {
        if (_loaded || Node is not XElement element || _owner is null)
        {
            return;
        }

        _loaded = true;
        Children.Clear();
        foreach (XAttribute attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
        {
            Children.Add(new XmlNodeViewModel(_owner, this, attribute));
        }

        foreach (XNode child in element.Nodes())
        {
            if (Shown(child))
            {
                Children.Add(new XmlNodeViewModel(_owner, this, child));
            }
        }
    }

    /// <summary>Finds the child showing the given node, loading children first.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The child, or <see langword="null"/>.</returns>
    public XmlNodeViewModel? FindChild(XObject node)
    {
        LoadChildren();
        return Children.FirstOrDefault(c => ReferenceEquals(c.Node, node));
    }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
        {
            LoadChildren();
        }
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            _owner?.OnNodeSelected(this);
        }
    }

    internal static bool Shown(XNode node) => node switch
    {
        // A lone text child is shown inline on its element (see Describe), not as a node of its own.
        XText text => !string.IsNullOrWhiteSpace(text.Value) && !IsInlineText(text),
        XElement or XComment or XProcessingInstruction => true,
        _ => false,
    };

    private static bool IsInlineText(XText text) =>
        text.Parent is { HasAttributes: false } parent && parent.Nodes().Count() == 1;

    internal static bool HasChildren(XObject node) =>
        node is XElement element && (element.Attributes().Any(a => !a.IsNamespaceDeclaration) || element.Nodes().Any(Shown));

    private static (XmlNodeKind, string, string) Describe(XObject node)
    {
        switch (node)
        {
            case XElement element:
                string prefix = element.GetPrefixOfNamespace(element.Name.Namespace) ?? string.Empty;
                string name = prefix.Length == 0 ? element.Name.LocalName : prefix + ":" + element.Name.LocalName;
                // An element with only text (and no attributes) shows the text inline.
                bool lone = element.FirstNode is XText first && IsInlineText(first);
                return (XmlNodeKind.Element, name, lone ? Shorten(element.Value) : string.Empty);
            case XAttribute attribute:
                string aprefix = attribute.Parent?.GetPrefixOfNamespace(attribute.Name.Namespace) ?? string.Empty;
                return (XmlNodeKind.Attribute, "@" + (aprefix.Length == 0 ? attribute.Name.LocalName : aprefix + ":" + attribute.Name.LocalName), Shorten(attribute.Value));
            case XComment comment:
                return (XmlNodeKind.Comment, "<!-- " + Shorten(comment.Value.Trim()) + " -->", string.Empty);
            case XProcessingInstruction instruction:
                return (XmlNodeKind.ProcessingInstruction, "<?" + instruction.Target, Shorten(instruction.Data));
            default:
                return (XmlNodeKind.Text, Shorten(((XText)node).Value.Trim()), string.Empty);
        }
    }

    private static string Shorten(string value)
    {
        string oneLine = string.Join(" ", value.Split(s_lineBreaks, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
        return oneLine.Length <= MaxLabel ? oneLine : oneLine.AsSpan(0, MaxLabel).ToString() + "...";
    }

    /// <summary>The nodes from the document's root down to this one.</summary>
    internal IEnumerable<XmlNodeViewModel> Path()
    {
        Stack<XmlNodeViewModel> stack = new Stack<XmlNodeViewModel>();
        for (XmlNodeViewModel? n = this; n is not null; n = n.Parent)
        {
            stack.Push(n);
        }

        return stack;
    }
}
