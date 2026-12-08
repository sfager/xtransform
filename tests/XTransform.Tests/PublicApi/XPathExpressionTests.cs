// Tests for the public standalone XPath API: XPathExpression, XPathResult and XPathResultItem.
// XPath 2.0 §2 (processing model), §3 (expressions); F&O for the functions used.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Xml;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.PublicApi;

[TestFixture]
internal sealed class XPathExpressionTests
{
    private const string Invoices =
        "<invoices>\n" +
        "  <invoice id=\"a1\"><total>50</total></invoice>\n" +
        "  <invoice id=\"b2\"><total>150</total></invoice>\n" +
        "  <!-- note -->\n" +
        "  <?pi data?>\n" +
        "</invoices>";

    private static XmlReader Reader(string xml) => XmlReader.Create(new StringReader(xml));

    private static XPathResult Run(string expression, string xml = Invoices, XPathEvaluatorOptions? options = null) =>
        XPathExpression.Compile(expression, options).Evaluate(Reader(xml));

    // ── Results ───────────────────────────────────────────────────────────────

    [Test]
    public void Evaluate_NodeSelection_ReturnsNodesInDocumentOrder()
    {
        // Arrange / Act
        XPathResult result = Run("//invoice");

        // Assert
        Assert.That(result.Count, Is.EqualTo(2));
        Assert.That(result[0].Kind, Is.EqualTo(XPathItemKind.Element));
        Assert.That(result[0].TypeName, Is.EqualTo("element(invoice)"));
        Assert.That(result[0].StringValue, Is.EqualTo("50"));
        Assert.That(result[1].StringValue, Is.EqualTo("150"));
        Assert.That(result[0].Node, Is.Not.Null);
    }

    [Test]
    public void Evaluate_ElementResult_SerializesIndentedXmlWithoutDeclaration()
    {
        // Arrange / Act
        XPathResult result = Run("/invoices/invoice[1]");

        // Assert
        Assert.That(result[0].Xml, Does.StartWith("<invoice id=\"a1\">"));
        Assert.That(result[0].Xml, Does.Contain("<total>50</total>"));
        Assert.That(result[0].Xml, Does.Not.Contain("<?xml"));
    }

    [Test]
    public void Evaluate_AtomicResult_ReportsXsTypeAndNoXml()
    {
        // Arrange / Act
        XPathResult result = Run("sum(//total)");

        // Assert
        Assert.That(result.Count, Is.EqualTo(1));
        Assert.That(result[0].Kind, Is.EqualTo(XPathItemKind.Atomic));
        Assert.That(result[0].TypeName, Is.EqualTo("xs:double"));
        Assert.That(result[0].StringValue, Is.EqualTo("200"));
        Assert.That(result[0].Xml, Is.Null);
        Assert.That(result[0].Node, Is.Null);
    }

    [Test]
    public void Evaluate_IntegerRange_ReturnsXsInteger()
    {
        // Arrange / Act
        XPathResult result = Run("1 to 3");

        // Assert
        Assert.That(result.Count, Is.EqualTo(3));
        Assert.That(result[2].TypeName, Is.EqualTo("xs:integer"));
        Assert.That(result[2].StringValue, Is.EqualTo("3"));
    }

    [Test]
    public void Evaluate_EmptySequence_ReturnsEmptyResult()
    {
        // Arrange / Act
        XPathResult result = Run("//missing");

        // Assert
        Assert.That(result, Is.Empty);
        Assert.That(result.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
    }

    [TestCase("/invoices/invoice[1]/@id", XPathItemKind.Attribute, "attribute(id)", "id=\"a1\"")]
    [TestCase("//comment()", XPathItemKind.Comment, "comment()", "<!-- note -->")]
    [TestCase("//processing-instruction()", XPathItemKind.ProcessingInstruction, "processing-instruction(pi)", "<?pi data?>")]
    [TestCase("//invoice[1]/total/text()", XPathItemKind.Text, "text()", "50")]
    [TestCase("/", XPathItemKind.Document, "document-node()", null)]
    public void Evaluate_EachNodeKind_ReportsKindLabelAndSerialization(string expression, XPathItemKind kind, string label, string? xml)
    {
        // Arrange / Act
        XPathResult result = Run(expression);

        // Assert
        Assert.That(result[0].Kind, Is.EqualTo(kind));
        Assert.That(result[0].TypeName, Is.EqualTo(label));
        if (xml is not null)
        {
            Assert.That(result[0].Xml, Is.EqualTo(xml));
        }
        else
        {
            Assert.That(result[0].Xml, Does.Contain("<invoices>"));
        }
    }

    [Test]
    public void Evaluate_NamespaceNode_ReportsKindAndDeclaration()
    {
        // Arrange / Act
        XPathResult result = Run("/*/namespace::p", "<r xmlns:p=\"urn:p\"/>");

        // Assert
        Assert.That(result[0].Kind, Is.EqualTo(XPathItemKind.Namespace));
        Assert.That(result[0].Xml, Is.EqualTo("xmlns:p=\"urn:p\""));
    }

    // ── Static context ────────────────────────────────────────────────────────

    [Test]
    public void Evaluate_PrefixedNameWithBinding_MatchesNamespace()
    {
        // Arrange
        XPathEvaluatorOptions options = new XPathEvaluatorOptions
        {
            Namespaces = new Dictionary<string, string> { ["i"] = "urn:inv" },
        };

        // Act
        XPathResult result = Run("//i:item", "<r xmlns=\"urn:inv\"><item/><other/></r>", options);

        // Assert
        Assert.That(result.Count, Is.EqualTo(1));
    }

    [Test]
    public void Evaluate_DefaultElementNamespace_AppliesToUnprefixedNames()
    {
        // Arrange
        XPathEvaluatorOptions options = new XPathEvaluatorOptions { DefaultElementNamespace = "urn:inv" };

        // Act
        XPathResult result = Run("//item", "<r xmlns=\"urn:inv\"><item/></r>", options);

        // Assert
        Assert.That(result.Count, Is.EqualTo(1));
    }

    [Test]
    public void Compile_UndeclaredPrefix_ThrowsXPST0081()
    {
        // Arrange / Act
        XPathStaticException ex = Assert.Throws<XPathStaticException>(() => XPathExpression.Compile("//x:item"))!;

        // Assert
        Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.XPST0081));
    }

    [TestCase("xs:integer('3')", "3")]
    [TestCase("fn:count(//invoice)", "2")]
    [TestCase("local:x(1)", null)]
    public void Compile_PredeclaredPrefixes_AreBound(string expression, string? expected)
    {
        // Arrange / Act / Assert (XPath 2.0 §2.1.1: xs, xsi, fn and local are predeclared)
        if (expected is null)
        {
            // local: is bound but declares no function, so the error is XPST0017 rather than an undeclared prefix.
            XPathStaticException ex = Assert.Throws<XPathStaticException>(() => XPathExpression.Compile(expression))!;
            Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.XPST0017));
            return;
        }

        Assert.That(Run(expression)[0].StringValue, Is.EqualTo(expected));
    }

    [Test]
    public void Compile_CallerRebindsPredeclaredPrefix_CallerWins()
    {
        // Arrange
        XPathEvaluatorOptions options = new XPathEvaluatorOptions
        {
            Namespaces = new Dictionary<string, string> { ["xs"] = "urn:mine" },
        };

        // Act
        XPathResult result = Run("count(//xs:a)", "<r xmlns:xs=\"urn:mine\"><xs:a/></r>", options);

        // Assert
        Assert.That(result[0].StringValue, Is.EqualTo("1"));
    }

    // ── Errors ────────────────────────────────────────────────────────────────

    [Test]
    public void Compile_SyntaxError_ThrowsXPST0003WithSpanInsideExpression()
    {
        // Arrange / Act
        XPathStaticException ex = Assert.Throws<XPathStaticException>(() => XPathExpression.Compile("//invoice["))!;

        // Assert
        Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.XPST0003));
        Assert.That(ex.Location.Start, Is.InRange(0, "//invoice[".Length));
    }

    [Test]
    public void Compile_UnknownFunction_ThrowsXPST0017()
    {
        // Arrange / Act
        XPathStaticException ex = Assert.Throws<XPathStaticException>(() => XPathExpression.Compile("nope(1)"))!;

        // Assert
        Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.XPST0017));
    }

    [Test]
    public void Compile_XsltOnlyFunction_ThrowsXPST0017()
    {
        // Arrange / Act
        XPathStaticException ex = Assert.Throws<XPathStaticException>(() => XPathExpression.Compile("current()"))!;

        // Assert
        Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.XPST0017));
    }

    [Test]
    public void Compile_NullExpression_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentNullException>(() => XPathExpression.Compile(null!));
    }

    [Test]
    public void Evaluate_TypeError_ThrowsXPTY0004()
    {
        // Arrange
        XPathExpression expression = XPathExpression.Compile("'a' + 1");

        // Act
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => expression.Evaluate(Reader(Invoices)))!;

        // Assert
        Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.XPTY0004));
    }

    [Test]
    public void Evaluate_InvalidCast_ThrowsFORG0001()
    {
        // Arrange
        XPathExpression expression = XPathExpression.Compile("xs:integer('abc')");

        // Act
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => expression.Evaluate(Reader(Invoices)))!;

        // Assert
        Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.FORG0001));
    }

    [Test]
    public void Evaluate_MalformedSource_ThrowsXmlException()
    {
        // Arrange
        XPathExpression expression = XPathExpression.Compile("/");

        // Act / Assert
        Assert.Throws<XmlException>(() => expression.Evaluate(Reader("<a><b></a>")));
    }

    [Test]
    public void Evaluate_CancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        XPathExpression expression = XPathExpression.Compile("1 to 1000000");
        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();

        // Act / Assert
        Assert.Throws<OperationCanceledException>(() => expression.Evaluate(Reader(Invoices), cts.Token));
    }

    // ── Reuse ─────────────────────────────────────────────────────────────────

    [Test]
    public void Evaluate_LoadedDocumentReusedByTwoExpressions_BothSeeSameTree()
    {
        // Arrange
        XdmNode document = XPathExpression.LoadDocument(Reader(Invoices));

        // Act
        XPathResult ids = XPathExpression.Compile("//invoice/@id").Evaluate(document);
        XPathResult count = XPathExpression.Compile("count(//invoice)").Evaluate(document);

        // Assert
        Assert.That(ids.Count, Is.EqualTo(2));
        Assert.That(count[0].StringValue, Is.EqualTo("2"));
    }

    [Test]
    public void Evaluate_SameExpressionOnTwoThreads_GivesIndependentCorrectResults()
    {
        // Arrange
        XPathExpression expression = XPathExpression.Compile("count(//invoice)");
        string[] results = new string[8];

        // Act
        System.Threading.Tasks.Parallel.For(0, results.Length, i => results[i] = expression.Evaluate(Reader(Invoices))[0].StringValue);

        // Assert
        Assert.That(results, Is.All.EqualTo("2"));
    }

    // ── fn:doc ────────────────────────────────────────────────────────────────

    private sealed class MapResolver : IResourceResolver
    {
        private readonly Dictionary<string, string> _docs;

        public MapResolver(Dictionary<string, string> docs) => _docs = docs;

        public Stream? Open(Uri uri) =>
            _docs.TryGetValue(uri.AbsoluteUri, out string? xml) ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml)) : null;
    }

    [Test]
    public void Evaluate_DocWithResolver_ReadsDocumentFromResolver()
    {
        // Arrange
        XPathEvaluatorOptions options = new XPathEvaluatorOptions
        {
            BaseUri = new Uri("http://example.test/base/"),
            ResourceResolver = new MapResolver(new Dictionary<string, string> { ["http://example.test/base/other.xml"] = "<o><v>42</v></o>" }),
        };

        // Act
        XPathResult result = Run("doc('other.xml')/o/v", options: options);

        // Assert
        Assert.That(result[0].StringValue, Is.EqualTo("42"));
    }

    [Test]
    public void Evaluate_DocMissing_ThrowsFODC0002()
    {
        // Arrange
        XPathExpression expression = XPathExpression.Compile("doc('http://example.test/none.xml')", new XPathEvaluatorOptions
        {
            ResourceResolver = new MapResolver(new Dictionary<string, string>()),
        });

        // Act
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => expression.Evaluate(Reader(Invoices)))!;

        // Assert
        Assert.That(ex.ErrorCode.LocalName, Is.EqualTo("FODC0002"));
    }

    // ── Source positions ──────────────────────────────────────────────────────

    [Test]
    public void Evaluate_RecordSourcePositions_ReportsLineAndColumnOfElementsAndAttributes()
    {
        // Arrange
        XPathEvaluatorOptions options = new XPathEvaluatorOptions { RecordSourcePositions = true };
        string xml = "<invoices>\n  <invoice id=\"a1\"/>\n  <invoice id=\"b2\"/>\n</invoices>";

        // Act
        XPathResult elements = Run("//invoice[2]", xml, options);
        XPathResult attribute = Run("//invoice[2]/@id", xml, options);

        // Assert
        Assert.That(elements[0].Line, Is.EqualTo(3));
        Assert.That(elements[0].Column, Is.EqualTo(4)); // position of the element name, after '<'
        Assert.That(attribute[0].Line, Is.EqualTo(3));
        Assert.That(attribute[0].Column, Is.EqualTo(12)); // the attribute name, after "  <invoice "
    }

    [Test]
    public void Evaluate_RecordSourcePositions_ReportsLineOfTextAndComment()
    {
        // Arrange
        XPathEvaluatorOptions options = new XPathEvaluatorOptions { RecordSourcePositions = true };
        string xml = "<r>\n<!-- c -->\n<t>x</t>\n</r>";

        // Act
        XPathResult comment = Run("//comment()", xml, options);
        XPathResult text = Run("//t/text()", xml, options);

        // Assert
        Assert.That(comment[0].Line, Is.EqualTo(2));
        Assert.That(text[0].Line, Is.EqualTo(3));
    }

    [Test]
    public void Evaluate_PositionsNotRequested_LeavesLineAndColumnNull()
    {
        // Arrange / Act
        XPathResult result = Run("//invoice");

        // Assert
        Assert.That(result[0].Line, Is.Null);
        Assert.That(result[0].Column, Is.Null);
    }

    [Test]
    public void Evaluate_AtomicValue_HasNoPosition()
    {
        // Arrange / Act
        XPathResult result = Run("1", options: new XPathEvaluatorOptions { RecordSourcePositions = true });

        // Assert
        Assert.That(result[0].Line, Is.Null);
    }
}
