// fn:doc, fn:doc-available, fn:collection and fn:element-with-id of the standalone XPath library (F&O sections 14.8 to 14.10, 15.5.4).

using System.Collections.Generic;
using System.IO;
using System.Xml;
using NUnit.Framework;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Tests.XPath.Runtime;

[TestFixture]
internal sealed class DocumentFunctionTests
{
    private static readonly NamePool s_pool = new NamePool();

    private sealed class FakeSource : IDocumentSource
    {
        private readonly Dictionary<string, XdmNode> _documents = new Dictionary<string, XdmNode>();
        private readonly Dictionary<string, List<XdmNode>> _collections = new Dictionary<string, List<XdmNode>>();

        public string? DefaultBaseUri { get; set; }

        public void Add(string uri, string xml) => _documents[uri] = Parse(xml);

        public void AddCollection(string uri, params string[] xml)
        {
            List<XdmNode> nodes = new List<XdmNode>();
            foreach (string x in xml)
            {
                nodes.Add(Parse(x));
            }

            _collections[uri] = nodes;
        }

        public bool TryGetDocument(string absoluteUri, out XdmNode? document)
        {
            bool found = _documents.TryGetValue(absoluteUri, out XdmNode? node);
            document = node;
            return found;
        }

        public bool TryGetCollection(string? absoluteUri, out IReadOnlyList<XdmNode>? nodes)
        {
            bool found = _collections.TryGetValue(absoluteUri ?? string.Empty, out List<XdmNode>? list);
            nodes = list;
            return found;
        }

        private static XdmNode Parse(string xml)
        {
            using XmlReader reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null });
            return new XdmNode(NodeHandle.ForNode(TinyTreeBuilder.Load(reader, s_pool), 0));
        }
    }

    private static List<XdmItem> Run(string expression, IDocumentSource? source, string? staticBaseUri = null)
    {
        CompiledExpression ce = XPathCompiler.ParseAndCompile(
            expression,
            SourceSpan.None,
            DictionaryNamespaceResolver.Default,
            BuiltInFunctionLibrary.Instance);
        RunState run = new RunState { Documents = source, StaticBaseUri = staticBaseUri };
        IXdmIterator iterator = ce.Root.Iterate(DynamicContext.Root(run).WithFrame(ce.SlotCount));
        List<XdmItem> items = new List<XdmItem>();
        XdmItem? item;
        while ((item = iterator.Next()) is not null)
        {
            items.Add(item);
        }

        return items;
    }

    private static string ErrorCodeOf(string expression, IDocumentSource? source, string? staticBaseUri = null)
    {
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => Run(expression, source, staticBaseUri))!;
        return ex.ErrorCode.LocalName;
    }

    // ── fn:doc ────────────────────────────────────────────────────────────────

    [Test]
    public void Doc_ReadsTheDocumentAtTheUri()
    {
        // Arrange
        FakeSource source = new FakeSource();
        source.Add("http://example.com/a.xml", "<r><day>Monday</day><day>Tuesday</day></r>");

        // Act
        List<XdmItem> result = Run("doc('http://example.com/a.xml')//day/string()", source);

        // Assert
        Assert.That(result.ConvertAll(i => ((XdmAtomicValue)i).GetStringValue()), Is.EqualTo(new List<string> { "Monday", "Tuesday" }));
    }

    [Test]
    public void Doc_CalledTwiceWithTheSameUri_ReturnsTheSameNode()
    {
        // F&O section 14.8: the function is stable
        // Arrange
        FakeSource source = new FakeSource();
        source.Add("http://example.com/a.xml", "<r/>");

        // Act
        List<XdmItem> result = Run("doc('http://example.com/a.xml') is doc('http://example.com/a.xml')", source);

        // Assert
        Assert.That(((XdmAtomicValue)result[0]).AsBoolean(), Is.True);
    }

    [Test]
    public void Doc_EmptyArgument_IsTheEmptySequence()
    {
        // Arrange / Act
        List<XdmItem> result = Run("doc(())", new FakeSource());

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void Doc_RelativeReference_IsResolvedAgainstTheStaticBaseUri()
    {
        // Arrange
        FakeSource source = new FakeSource();
        source.Add("http://example.com/dir/b.xml", "<b/>");

        // Act
        List<XdmItem> result = Run("count(doc('b.xml')/b)", source, staticBaseUri: "http://example.com/dir/x.xml");

        // Assert
        Assert.That(((XdmAtomicValue)result[0]).AsInt64(), Is.EqualTo(1));
    }

    [Test]
    public void Doc_RelativeReferenceAndNoStaticBaseUri_UsesTheSourcesDefaultBase()
    {
        // Arrange
        FakeSource source = new FakeSource { DefaultBaseUri = "http://example.com/base/" };
        source.Add("http://example.com/base/c.xml", "<c/>");

        // Act
        List<XdmItem> result = Run("count(doc('c.xml')/c)", source);

        // Assert
        Assert.That(((XdmAtomicValue)result[0]).AsInt64(), Is.EqualTo(1));
    }

    [TestCase("doc('http://example.com/missing.xml')")]
    [TestCase("doc('relative.xml')")]
    public void Doc_DocumentCannotBeRetrieved_ThrowsFODC0002(string expression)
    {
        // Arrange / Act / Assert: no base URI for the second form, so it cannot be resolved either
        Assert.That(ErrorCodeOf(expression, new FakeSource()), Is.EqualTo("FODC0002"));
    }

    [Test]
    public void Doc_NoDocumentSourceAtAll_ThrowsFODC0002()
    {
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf("doc('http://example.com/a.xml')", null), Is.EqualTo("FODC0002"));
    }

    [TestCase("doc(':/')")]
    [TestCase("doc('%gg')")]
    public void Doc_InvalidUri_ThrowsFODC0005(string expression)
    {
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf(expression, new FakeSource()), Is.EqualTo("FODC0005"));
    }

    // ── fn:doc-available ──────────────────────────────────────────────────────

    [TestCase("doc-available('http://example.com/a.xml')", true)]
    [TestCase("doc-available('http://example.com/missing.xml')", false)]
    [TestCase("doc-available(())", false)]
    public void DocAvailable_ReportsWhetherDocWouldSucceed(string expression, bool expected)
    {
        // Arrange
        FakeSource source = new FakeSource();
        source.Add("http://example.com/a.xml", "<r/>");

        // Act
        List<XdmItem> result = Run(expression, source);

        // Assert
        Assert.That(((XdmAtomicValue)result[0]).AsBoolean(), Is.EqualTo(expected));
    }

    // ── fn:collection ─────────────────────────────────────────────────────────

    [Test]
    public void Collection_Named_ReturnsItsDocuments()
    {
        // Arrange
        FakeSource source = new FakeSource();
        source.AddCollection("http://example.com/c", "<a/>", "<b/>");

        // Act
        List<XdmItem> result = Run("collection('http://example.com/c')/*/name()", source);

        // Assert
        Assert.That(result.ConvertAll(i => ((XdmAtomicValue)i).GetStringValue()), Is.EqualTo(new List<string> { "a", "b" }));
    }

    [Test]
    public void Collection_NoArgumentOrEmptyArgument_IsTheDefaultCollection()
    {
        // Arrange
        FakeSource source = new FakeSource();
        source.AddCollection(string.Empty, "<a/>", "<b/>", "<c/>");

        // Act
        long viaNoArgument = ((XdmAtomicValue)Run("count(collection())", source)[0]).AsInt64();
        long viaEmptyArgument = ((XdmAtomicValue)Run("count(collection(()))", source)[0]).AsInt64();

        // Assert
        Assert.That(viaNoArgument, Is.EqualTo(3));
        Assert.That(viaEmptyArgument, Is.EqualTo(3));
    }

    [TestCase("collection()")]
    [TestCase("collection('http://example.com/nothing')")]
    public void Collection_NotAvailable_ThrowsFODC0002(string expression)
    {
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf(expression, new FakeSource()), Is.EqualTo("FODC0002"));
    }

    [Test]
    public void Collection_InvalidUri_ThrowsFODC0004()
    {
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf("collection('%gg')", new FakeSource()), Is.EqualTo("FODC0004"));
    }

    // ── fn:element-with-id, fn:id and fn:idref: the second argument is one node ──

    [TestCase("id('x', ())")]
    [TestCase("idref('x', ())")]
    [TestCase("element-with-id('x', ())")]
    public void IdFunctions_SecondArgumentEmpty_ThrowsXPTY0004(string expression)
    {
        // F&O sections 15.5.1 to 15.5.4: $node is node(), exactly one
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf(expression, new FakeSource()), Is.EqualTo("XPTY0004"));
    }

    [Test]
    public void ElementWithId_FindsTheElementWithThatId()
    {
        // Arrange
        FakeSource source = new FakeSource();
        source.Add("http://example.com/ids.xml", "<r xmlns:xml='http://www.w3.org/XML/1998/namespace'><a xml:id='one'/><a xml:id='two'/></r>");

        // Act
        List<XdmItem> result = Run("element-with-id('two', doc('http://example.com/ids.xml'))/name()", source);

        // Assert
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(((XdmAtomicValue)result[0]).GetStringValue(), Is.EqualTo("a"));
    }
}
