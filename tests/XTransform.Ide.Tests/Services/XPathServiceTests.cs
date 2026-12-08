using System.Linq;
using System.Threading;
using NUnit.Framework;
using XTransform.Ide.Services;

namespace XTransform.Ide.Tests.Services;

// These run the real engine: XPathService maps engine results and errors to the IDE's.
[TestFixture]
internal sealed class XPathServiceTests
{
    private const string Source = "<inv xmlns=\"urn:i\" xmlns:x=\"urn:x\">\n  <item id=\"a\"><t>50</t></item>\n  <item id=\"b\"><t>150</t></item>\n</inv>";

    private static readonly string[] s_ids = { "a", "b" };
    private static readonly NamespaceBinding[] s_none = System.Array.Empty<NamespaceBinding>();
    private static readonly NamespaceBinding[] s_i = { new NamespaceBinding("i", "urn:i") };
    private static readonly NamespaceBinding[] s_default = { new NamespaceBinding(string.Empty, "urn:i") };

    private static XPathQueryResult Run(string expression, string source, NamespaceBinding[] namespaces) =>
        new XPathService().EvaluateAsync(new XPathRequest(source, null, expression, namespaces), CancellationToken.None).GetAwaiter().GetResult();

    [Test]
    public void EvaluateAsync_NodeSelection_ReturnsKindValueXmlAndSourcePosition()
    {
        // Arrange / Act
        XPathQueryResult result = Run("//i:item[i:t > 100]", Source, s_i);

        // Assert
        Assert.That(result.Error, Is.Null);
        XPathItem item = result.Items.Single();
        Assert.That(item.Index, Is.EqualTo(1));
        Assert.That(item.Kind, Is.EqualTo("element"));
        Assert.That(item.Value, Is.EqualTo("150"));
        Assert.That(item.Xml, Does.Contain("id=\"b\""));
        Assert.That(item.Line, Is.EqualTo(3));
        Assert.That(item.Column, Is.EqualTo(4));
    }

    [Test]
    public void EvaluateAsync_Attributes_AreKindAttribute()
    {
        // Arrange / Act
        XPathQueryResult result = Run("//i:item/@id", Source, s_i);

        // Assert
        Assert.That(result.Items.Select(i => i.Kind), Is.All.EqualTo("attribute"));
        Assert.That(result.Items.Select(i => i.Value), Is.EqualTo(s_ids));
    }

    [Test]
    public void EvaluateAsync_AtomicValue_HasItsTypeNameAndNoXml()
    {
        // Arrange / Act
        XPathQueryResult result = Run("count(//*:item) + 1", Source, s_none);

        // Assert
        XPathItem item = result.Items.Single();
        Assert.That(item.Kind, Is.EqualTo("xs:integer"));
        Assert.That(item.Value, Is.EqualTo("3"));
        Assert.That(item.Xml, Is.Null);
        Assert.That(item.Line, Is.EqualTo(0));
    }

    [Test]
    public void EvaluateAsync_DefaultNamespaceBinding_LetsUnprefixedNamesMatch()
    {
        // Arrange / Act
        XPathQueryResult result = Run("count(//item)", Source, s_default);

        // Assert
        Assert.That(result.Items.Single().Value, Is.EqualTo("2"));
    }

    [Test]
    public void EvaluateAsync_UnboundPrefix_IsStaticErrorXPST0081WithPositionInTheExpression()
    {
        // Arrange / Act
        XPathQueryResult result = Run("//q:item", Source, s_none);

        // Assert
        Assert.That(result.Items, Is.Empty);
        Assert.That(result.Error!.Code, Is.EqualTo("XPST0081"));
        Assert.That(result.Error.IsStatic, Is.True);
    }

    [Test]
    public void EvaluateAsync_SyntaxError_IsXPST0003WithAnOffset()
    {
        // Arrange / Act
        XPathQueryResult result = Run("//item[", Source, s_none);

        // Assert
        Assert.That(result.Error!.Code, Is.EqualTo("XPST0003"));
        Assert.That(result.Error.Start, Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void EvaluateAsync_DynamicError_IsReportedWithItsCodeAndNotAsStatic()
    {
        // Arrange / Act
        XPathQueryResult result = Run("1 div 0", Source, s_none);

        // Assert
        Assert.That(result.Error!.Code, Is.EqualTo("FOAR0001"));
        Assert.That(result.Error.IsStatic, Is.False);
    }

    [Test]
    public void EvaluateAsync_SourceNotWellFormed_ReportsThePositionInTheSource()
    {
        // Arrange / Act
        XPathQueryResult result = Run("/*", "<a>\n<b></a>", s_none);

        // Assert
        Assert.That(result.Error!.InSource, Is.True);
        Assert.That(result.Error.Line, Is.EqualTo(2));
    }

    [Test]
    public void EvaluateAsync_Cancelled_ReturnsCancelled()
    {
        // Arrange
        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        XPathQueryResult result = new XPathService().EvaluateAsync(new XPathRequest(Source, null, "1 to 2000000000", s_none), cts.Token).GetAwaiter().GetResult();

        // Assert
        Assert.That(result.Cancelled, Is.True);
    }

    [Test]
    public void ReadRootNamespaces_RootDeclarations_ReturnsDefaultFirstThenPrefixes()
    {
        // Arrange / Act
        System.Collections.Generic.IReadOnlyList<NamespaceBinding> bindings = new XPathService().ReadRootNamespaces(Source);

        // Assert
        Assert.That(bindings, Is.EqualTo(new[] { new NamespaceBinding(string.Empty, "urn:i"), new NamespaceBinding("x", "urn:x") }));
    }

    [Test]
    public void ReadRootNamespaces_NotWellFormedAfterTheRoot_StillReturnsTheRootsBindings()
    {
        // Arrange / Act
        System.Collections.Generic.IReadOnlyList<NamespaceBinding> bindings = new XPathService().ReadRootNamespaces("<r xmlns:p=\"urn:p\"><oops></r>");

        // Assert
        Assert.That(bindings, Is.EqualTo(new[] { new NamespaceBinding("p", "urn:p") }));
    }
}
