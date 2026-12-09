using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.Tests.Fakes;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class XmlTreeViewModelTests
{
    private const string Doc = "<inv>\n  <item id=\"a\">one</item>\n  <item id=\"b\"><sub/></item>\n  <!-- note -->\n</inv>";

    private static readonly string[] s_rootLabels = { "item", "item", "<!-- note -->" };
    private static readonly string[] s_rootChildren = { "@id", "one" };

    private FakeWorkScheduler _scheduler = null!;
    private MainViewModel _main = null!;
    private XmlTreeViewModel _tree = null!;

    [SetUp]
    public void SetUp()
    {
        _scheduler = new FakeWorkScheduler();
        _main = new MainViewModel(new FakeFileService(), new FakeFileDialogService(), new FakeMessageService(),
            new DocumentServices(new XmlChecker(), _scheduler), new FakeTransformService(), new FakeXPathService());
        _tree = _main.Tree;
    }

    private void Open(string text = Doc)
    {
        _main.NewXmlCommand.Execute(null);
        _main.ActiveDocument!.Text = text;
        _scheduler.Flush();
    }

    [Test]
    public void Tree_NoDocument_SaysSo()
    {
        // Arrange / Act / Assert
        Assert.That(_tree.Roots, Is.Empty);
        Assert.That(_tree.Status, Is.EqualTo("No document."));
    }

    [Test]
    public void Tree_ActiveDocument_ShowsTheRootElementOpenWithItsChildren()
    {
        // Arrange / Act
        Open();

        // Assert
        XmlNodeViewModel root = _tree.Roots.Single();
        Assert.That(root.Label, Is.EqualTo("inv"));
        Assert.That(root.IsExpanded, Is.True);
        Assert.That(root.Children.Select(c => c.Label), Is.EqualTo(s_rootLabels));
        Assert.That(root.Children[0].Kind, Is.EqualTo(XmlNodeKind.Element));
        Assert.That(root.Children[2].Kind, Is.EqualTo(XmlNodeKind.Comment));
    }

    [Test]
    public void Tree_CollapsedElement_HoldsAPlaceholderUntilExpanded()
    {
        // Arrange
        Open();
        XmlNodeViewModel item = _tree.Roots[0].Children[0];
        Assert.That(item.Children.Single().Kind, Is.EqualTo(XmlNodeKind.Placeholder));

        // Act
        item.IsExpanded = true;

        // Assert: attributes first, then content; the lone text is not repeated as a placeholder
        Assert.That(item.Children.Select(c => c.Label), Is.EqualTo(s_rootChildren));
        Assert.That(item.Children[0].Kind, Is.EqualTo(XmlNodeKind.Attribute));
        Assert.That(item.Children[0].Detail, Is.EqualTo("a"));
    }

    [Test]
    public void Tree_ElementWithOnlyText_ShowsTheTextInline()
    {
        // Arrange / Act
        Open("<a><b>hello</b><c x=\"1\">hi</c></a>");

        // Assert
        Assert.That(_tree.Roots[0].Children[0].Detail, Is.EqualTo("hello"));
        Assert.That(_tree.Roots[0].Children[1].Detail, Is.Empty);
    }

    [Test]
    public void Tree_Node_CarriesItsPositionAndXPath()
    {
        // Arrange / Act
        Open();
        XmlNodeViewModel second = _tree.Roots[0].Children[1];

        // Assert
        Assert.That((second.Line, second.Column), Is.EqualTo((3, 4)));
        Assert.That(second.XPath, Is.EqualTo("/inv/item[2]"));
    }

    [Test]
    public void Tree_Namespaced_UsesThePrefixInTheLabel()
    {
        // Arrange / Act
        Open("<r xmlns:p=\"urn:p\"><p:x/></r>");

        // Assert
        Assert.That(_tree.Roots[0].Children[0].Label, Is.EqualTo("p:x"));
    }

    [Test]
    public void Tree_TextEdited_RebuildsOnlyAfterThePause()
    {
        // Arrange
        Open();
        XmlNodeViewModel before = _tree.Roots[0];

        // Act
        _main.ActiveDocument!.Text = "<other/>";
        Assert.That(_tree.Roots[0], Is.SameAs(before), "not yet");
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.Roots.Single().Label, Is.EqualTo("other"));
    }

    [Test]
    public void Tree_Rebuild_KeepsWhatWasExpandedAndSelected()
    {
        // Arrange
        Open();
        XmlNodeViewModel item = _tree.Roots[0].Children[1];
        item.IsExpanded = true;
        item.Children[0].IsSelected = true;

        // Act
        _main.ActiveDocument!.Text = Doc.Replace("one", "uno");
        _scheduler.Flush();

        // Assert
        XmlNodeViewModel again = _tree.Roots[0].Children[1];
        Assert.That(again.IsExpanded, Is.True);
        Assert.That(_tree.SelectedNode!.XPath, Is.EqualTo("/inv/item[2]/@id"));
        Assert.That(_tree.Roots[0].Children[0].IsExpanded, Is.False);
    }

    [Test]
    public void Tree_TextBecomesNotWellFormed_KeepsTheLastGoodTreeAndSaysSo()
    {
        // Arrange
        Open();

        // Act
        _main.ActiveDocument!.Text = "<inv><oops></inv>";
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.Roots.Single().Label, Is.EqualTo("inv"));
        Assert.That(_tree.Roots[0].Children, Has.Count.EqualTo(3));
        Assert.That(_tree.Status, Does.StartWith("Not well-formed"));
    }

    [Test]
    public void Tree_NotWellFormedFromTheStart_ShowsNothingAndSaysSo()
    {
        // Arrange / Act
        Open("<a><b></a>");

        // Assert
        Assert.That(_tree.Roots, Is.Empty);
        Assert.That(_tree.Status, Is.EqualTo("Not well-formed."));
    }

    [Test]
    public void Tree_VeryLargeDocument_GetsNoTree()
    {
        // Arrange / Act
        Open("<a>" + new string('x', XmlTreeViewModel.MaxChars) + "</a>");

        // Assert
        Assert.That(_tree.Roots, Is.Empty);
        Assert.That(_tree.Status, Does.Contain("large"));
    }

    [Test]
    public void Tree_ActiveTabChanges_ShowsTheOtherDocumentsTree()
    {
        // Arrange
        Open();
        _main.NewXmlCommand.Execute(null);
        _main.ActiveDocument!.Text = "<second/>";
        _scheduler.Flush();

        // Act
        _main.ActiveDocument = _main.Documents[0];
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.Roots.Single().Label, Is.EqualTo("inv"));
    }

    [Test]
    public void Tree_SwitchAwayAndBack_RestoresWhatWasExpandedAndSelected()
    {
        // Arrange
        Open();
        XmlNodeViewModel item = _tree.Roots[0].Children[1];
        item.IsExpanded = true;
        item.Children[0].IsSelected = true;
        _tree.Roots[0].Children[0].IsExpanded = false;
        _main.NewXmlCommand.Execute(null);
        _main.ActiveDocument!.Text = "<second/>";
        _scheduler.Flush();

        // Act
        _main.ActiveDocument = _main.Documents[0];
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.Roots[0].Children[1].IsExpanded, Is.True);
        Assert.That(_tree.SelectedNode!.XPath, Is.EqualTo("/inv/item[2]/@id"));
    }

    [Test]
    public void Tree_SwitchAwayAfterClosingTheRoot_BringsBackTheClosedRoot()
    {
        // Arrange
        Open();
        _tree.Roots[0].IsExpanded = false;
        _main.NewXmlCommand.Execute(null);
        _scheduler.Flush();

        // Act
        _main.ActiveDocument = _main.Documents[0];
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.Roots.Single().IsExpanded, Is.False);
    }

    [Test]
    public void Tree_DocumentNeverShownBefore_OpensItsRoot()
    {
        // Arrange
        Open();
        _main.NewXmlCommand.Execute(null);
        _main.ActiveDocument!.Text = "<second><x/></second>";
        _scheduler.Flush();

        // Act / Assert
        Assert.That(_tree.Roots.Single().IsExpanded, Is.True);
    }

    // ── Tree to editor ────────────────────────────────────────────────────────

    [Test]
    public void Select_Node_AsksTheEditorToShowItWithoutTakingFocus()
    {
        // Arrange
        Open();
        DocumentViewModel document = _main.ActiveDocument!;
        NavigationRequestedEventArgs? seen = null;
        document.NavigationRequested += (_, e) => seen = e;

        // Act
        _tree.Roots[0].Children[1].IsSelected = true;

        // Assert
        Assert.That(seen, Is.Not.Null);
        Assert.That((seen!.Line, seen.Column, seen.TakeFocus), Is.EqualTo((3, 4, false)));
    }

    // ── Editor to tree ────────────────────────────────────────────────────────

    [Test]
    public void Caret_MovesIntoAnElement_SelectsItAfterAPauseWithoutNavigating()
    {
        // Arrange
        Open();
        DocumentViewModel document = _main.ActiveDocument!;
        int navigations = 0;
        document.NavigationRequested += (_, _) => navigations++;

        // Act: inside the second item, on line 3
        document.SetCaret(3, 10);
        Assert.That(_tree.SelectedNode, Is.Null, "not before the pause");
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.SelectedNode!.Line, Is.EqualTo(3));
        Assert.That(_tree.SelectedNode.IsSelected, Is.True);
        Assert.That(navigations, Is.Zero, "following the caret must not move the caret again");
    }

    [Test]
    public void Caret_InsideACollapsedDescendant_OpensTheAncestorsAndSelectsIt()
    {
        // Arrange
        Open("<a>\n<b>\n<c>\n<d/>\n</c>\n</b>\n</a>");
        _tree.Roots[0].Children[0].IsExpanded = false;

        // Act: on <d/>
        _main.ActiveDocument!.SetCaret(4, 2);
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.SelectedNode!.Label, Is.EqualTo("d"));
        Assert.That(_tree.SelectedNode.Parent!.IsExpanded, Is.True);
        Assert.That(_tree.SelectedNode.Parent.Parent!.IsExpanded, Is.True);
    }

    [Test]
    public void Caret_OnAnAttribute_SelectsTheAttribute()
    {
        // Arrange
        Open();
        _tree.Roots[0].Children[0].IsExpanded = true;

        // Act: the id attribute of the first item is at line 2, column 9
        _main.ActiveDocument!.SetCaret(2, 10);
        _scheduler.Flush();

        // Assert
        Assert.That(_tree.SelectedNode!.Label, Is.EqualTo("@id"));
    }

    // ── Sending to the XPath pane ─────────────────────────────────────────────

    [Test]
    public void SendToXPath_Node_PutsItsPathInTheXPathPaneAndRunsIt()
    {
        // Arrange
        Open();
        XmlNodeViewModel second = _tree.Roots[0].Children[1];

        // Act
        _main.SendToXPathCommand.Execute(second);

        // Assert
        Assert.That(_main.XPath.Expression, Is.EqualTo("/inv/item[2]"));
        Assert.That(_main.XPath.SourceDocument, Is.SameAs(_main.ActiveDocument));
    }

    [Test]
    public void Tree_ElementWithOnlyText_HasNoChildNodeForTheTextAndCaretInItSelectsTheElement()
    {
        // Arrange
        Open("<a>\n<b>hello</b>\n</a>");
        XmlNodeViewModel b = _tree.Roots[0].Children[0];

        // Act: inside "hello"
        _main.ActiveDocument!.SetCaret(2, 6);
        _scheduler.Flush();

        // Assert
        Assert.That(b.Children, Is.Empty);
        Assert.That(_tree.SelectedNode, Is.SameAs(b));
    }
}
