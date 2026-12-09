using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>
/// The XML tree of the active document. It is rebuilt (off the UI thread) shortly after typing stops and keeps the last well-formed tree
/// while the text is broken. Selecting a node moves the editor's caret; moving the caret selects the node.
/// </summary>
internal sealed partial class XmlTreeViewModel : ObservableObject
{
    /// <summary>How long editing must pause before the tree is rebuilt.</summary>
    internal static readonly TimeSpan RebuildDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>How long the caret must rest before the tree follows it.</summary>
    internal static readonly TimeSpan FollowDelay = TimeSpan.FromMilliseconds(150);

    /// <summary>Documents longer than this get no tree: it would cost more than it shows.</summary>
    internal const int MaxChars = 5_000_000;

    private readonly IWorkScheduler _scheduler;
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<DocumentViewModel, TreeState> _states = new System.Runtime.CompilerServices.ConditionalWeakTable<DocumentViewModel, TreeState>();
    private DocumentViewModel? _document;
    private IDisposable? _pendingBuild;
    private IDisposable? _pendingFollow;
    private XDocument? _tree;
    private bool _syncing;

    [ObservableProperty]
    private string _status = "No document.";

    [ObservableProperty]
    private XmlNodeViewModel? _selectedNode;

    /// <summary>Creates the tree view model.</summary>
    /// <param name="scheduler">Delays and backgrounds the rebuild.</param>
    public XmlTreeViewModel(IWorkScheduler scheduler) => _scheduler = scheduler;

    /// <summary>The top-level nodes: the root element and any comments or processing instructions around it.</summary>
    public ObservableCollection<XmlNodeViewModel> Roots { get; } = new ObservableCollection<XmlNodeViewModel>();

    /// <summary>Shows the tree of this document, or of none.</summary>
    /// <param name="document">The active document, or <see langword="null"/>.</param>
    public void SetDocument(DocumentViewModel? document)
    {
        if (ReferenceEquals(_document, document))
        {
            return;
        }

        if (_document is not null)
        {
            _document.PropertyChanged -= OnDocumentChanged;
            SaveState(_document);
        }

        _pendingBuild?.Dispose();
        _pendingFollow?.Dispose();
        _document = document;
        _tree = null;
        SelectedNode = null;
        Roots.Clear();
        if (document is null)
        {
            Status = "No document.";
            return;
        }

        document.PropertyChanged += OnDocumentChanged;
        ScheduleBuild(TimeSpan.Zero);
    }

    private void OnDocumentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.Text))
        {
            ScheduleBuild(RebuildDelay);
        }
        else if (e.PropertyName == nameof(DocumentViewModel.CaretPosition) && !_syncing)
        {
            _pendingFollow?.Dispose();
            _pendingFollow = _scheduler.Schedule(FollowDelay, _ => 0, _ => FollowCaret());
        }
    }

    // ── Building ──────────────────────────────────────────────────────────────

    private void ScheduleBuild(TimeSpan delay)
    {
        _pendingBuild?.Dispose();
        DocumentViewModel? document = _document;
        if (document is null)
        {
            return;
        }

        if (document.Text.Length > MaxChars)
        {
            Roots.Clear();
            _tree = null;
            Status = "The tree is not shown for documents this large.";
            return;
        }

        string text = document.Text;
        _pendingBuild = _scheduler.Schedule(
            delay,
            _ => XmlTreeParser.Parse(text),
            parsed =>
            {
                _pendingBuild = null;
                if (ReferenceEquals(document, _document))
                {
                    Apply(parsed);
                }
            });
    }

    private void Apply(XDocument? parsed)
    {
        if (parsed is null)
        {
            Status = _tree is null ? "Not well-formed." : "Not well-formed: showing the last good tree.";
            return;
        }

        bool first = _tree is null;
        HashSet<string> expanded = CollectExpanded();
        string? selected = SelectedNode?.XPath;
        if (first && _document is not null && _states.TryGetValue(_document, out TreeState? saved))
        {
            // Coming back to a document: what was open and selected when the user left it, not just the root.
            expanded = saved.Expanded;
            selected = saved.Selected;
            first = false;
        }

        _tree = parsed;
        Roots.Clear();
        foreach (XNode node in parsed.Nodes().Where(XmlNodeViewModel.Shown))
        {
            Roots.Add(new XmlNodeViewModel(this, null, node));
        }

        _syncing = true;
        try
        {
            // The first tree opens its root element; a rebuild restores what was open and what was selected.
            foreach (XmlNodeViewModel root in Roots)
            {
                Restore(root, expanded, selected, first && root.Node is XElement);
            }
        }
        finally
        {
            _syncing = false;
        }

        Status = string.Empty;
    }

    // Remembers what is open and selected, so the tree looks the same when the user comes back to this document's tab.
    private void SaveState(DocumentViewModel document)
    {
        if (_tree is null)
        {
            return;
        }

        _states.Remove(document);
        _states.Add(document, new TreeState(CollectExpanded(), SelectedNode?.XPath));
    }

    private HashSet<string> CollectExpanded()
    {
        HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (XmlNodeViewModel root in Roots)
        {
            Collect(root, paths);
        }

        return paths;
    }

    private static void Collect(XmlNodeViewModel node, HashSet<string> paths)
    {
        if (!node.IsExpanded)
        {
            return;
        }

        paths.Add(node.XPath);
        foreach (XmlNodeViewModel child in node.Children)
        {
            Collect(child, paths);
        }
    }

    private void Restore(XmlNodeViewModel node, HashSet<string> expanded, string? selected, bool forceOpen)
    {
        if (node.Node is null)
        {
            return;
        }

        string path = node.XPath;
        if (path == selected)
        {
            node.IsSelected = true;
            SelectedNode = node;
        }

        if (forceOpen || expanded.Contains(path))
        {
            node.IsExpanded = true;
            foreach (XmlNodeViewModel child in node.Children.ToList())
            {
                Restore(child, expanded, selected, forceOpen: false);
            }
        }
    }

    // ── Tree to editor ────────────────────────────────────────────────────────

    internal void OnNodeSelected(XmlNodeViewModel node)
    {
        SelectedNode = node;
        if (!_syncing && _document is not null && node.Line > 0)
        {
            _document.RequestNavigation(node.Line, node.Column, takeFocus: false);
        }
    }

    // ── Editor to tree ────────────────────────────────────────────────────────

    private void FollowCaret()
    {
        if (_document is null || _tree is null)
        {
            return;
        }

        (int line, int column) = _document.CaretPosition;
        XObject? target = NodeAt(_tree, line, column);
        if (target is null)
        {
            return;
        }

        // Walk down from the roots, opening each ancestor, to the node's view model.
        List<XObject> chain = new List<XObject>();
        for (XObject? o = target; o is not null && o is not XDocument; o = o.Parent)
        {
            chain.Add(o);
        }

        chain.Reverse();
        XmlNodeViewModel? current = null;
        _syncing = true;
        try
        {
            foreach (XObject step in chain)
            {
                XmlNodeViewModel? next = current is null
                    ? Roots.FirstOrDefault(r => ReferenceEquals(r.Node, step))
                    : current.FindChild(step);
                if (next is null)
                {
                    return;
                }

                if (!ReferenceEquals(step, target))
                {
                    next.IsExpanded = true;
                }

                current = next;
            }

            if (current is not null)
            {
                if (SelectedNode is not null && !ReferenceEquals(SelectedNode, current))
                {
                    SelectedNode.IsSelected = false;
                }

                current.IsSelected = true;
                SelectedNode = current;
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    // The last element, attribute or content node that starts at or before the position, in document order.
    internal static XObject? NodeAt(XDocument tree, int line, int column)
    {
        XObject? best = null;
        foreach (XNode node in tree.DescendantNodes())
        {
            if (!XmlNodeViewModel.Shown(node))
            {
                continue;
            }

            if (StartsBefore(node, line, column))
            {
                best = node;
            }
            else
            {
                break;
            }

            if (node is XElement element)
            {
                foreach (XAttribute attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
                {
                    if (StartsBefore(attribute, line, column))
                    {
                        best = attribute;
                    }
                }
            }
        }

        return best;
    }

    private static bool StartsBefore(XObject node, int line, int column)
    {
        IXmlLineInfo info = node;
        return info.HasLineInfo() && (info.LineNumber < line || (info.LineNumber == line && info.LinePosition <= column));
    }

    private sealed record TreeState(HashSet<string> Expanded, string? Selected);
}
