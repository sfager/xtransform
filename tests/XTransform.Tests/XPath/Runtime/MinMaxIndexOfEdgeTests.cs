// fn:max, fn:min and fn:index-of at the edges (F&O sections 15.1.4, 15.4.4, 15.4.5): NaN, derived types, xs:anyURI.

using System.Collections.Generic;
using NUnit.Framework;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Tests.XPath.Runtime;

[TestFixture]
internal sealed class MinMaxIndexOfEdgeTests
{
    private static List<XdmItem> Run(string expr)
    {
        CompiledExpression ce = XPathCompiler.ParseAndCompile(
            expr,
            SourceSpan.None,
            DictionaryNamespaceResolver.Default,
            BuiltInFunctionLibrary.Instance);
        IXdmIterator iterator = ce.Root.Iterate(DynamicContext.Root(new RunState()).WithFrame(ce.SlotCount));
        List<XdmItem> items = new List<XdmItem>();
        XdmItem? item;
        while ((item = iterator.Next()) is not null)
        {
            items.Add(item);
        }

        return items;
    }

    // ── NaN ───────────────────────────────────────────────────────────────────

    [TestCase("max((1, xs:untypedAtomic('NaN'), xs:float(2)))")]
    [TestCase("max((xs:float('NaN'), xs:untypedAtomic('3'), xs:float(2)))")]
    [TestCase("max((3, xs:double('NaN')))")]
    [TestCase("min((3, xs:double('NaN'), 1))")]
    [TestCase("min((xs:float('NaN'), 2, 1))")]
    public void MaxOrMin_WithANaN_IsNaN(string expression)
    {
        // F&O sections 15.4.4 and 15.4.5: if any value is NaN the result is NaN
        // Arrange / Act
        List<XdmItem> result = Run(expression);

        // Assert
        Assert.That(result, Has.Count.EqualTo(1));
        Assert.That(((XdmAtomicValue)result[0]).GetStringValue(), Is.EqualTo("NaN"));
    }

    // ── Derived integer types are not promoted ────────────────────────────────

    [Test]
    public void Max_OfDerivedIntegers_KeepsTheTypeOfTheItemItReturns()
    {
        // Arrange / Act
        List<XdmItem> result = Run("max((xs:positiveInteger(123), xs:unsignedShort(124)))");

        // Assert
        XdmAtomicValue value = (XdmAtomicValue)result[0];
        Assert.That(value.TypeCode, Is.EqualTo(XdmTypeCode.UnsignedShort));
        Assert.That(value.GetStringValue(), Is.EqualTo("124"));
    }

    [Test]
    public void Max_OfIntegerAndDouble_IsPromoted()
    {
        // Arrange / Act
        List<XdmItem> result = Run("max((1, 2.5e0))");

        // Assert
        Assert.That(((XdmAtomicValue)result[0]).TypeCode, Is.EqualTo(XdmTypeCode.Double));
    }

    // ── xs:anyURI among strings ───────────────────────────────────────────────

    [Test]
    public void Max_OfAnyUriAndString_PromotesTheUriToString()
    {
        // F&O section 15.4.4
        // Arrange / Act
        List<XdmItem> result = Run("max((xs:anyURI('http://c.com'), 'http://b.com'))");

        // Assert
        XdmAtomicValue value = (XdmAtomicValue)result[0];
        Assert.That(value.GetStringValue(), Is.EqualTo("http://c.com"));
        Assert.That(value.TypeCode, Is.EqualTo(XdmTypeCode.String));
    }

    [Test]
    public void Max_OfTokenAndAnyUri_KeepsTheTokenType()
    {
        // Arrange / Act
        List<XdmItem> result = Run("max((xs:token('zither'), xs:anyURI('http://b.com')))");

        // Assert
        XdmAtomicValue value = (XdmAtomicValue)result[0];
        Assert.That(value.GetStringValue(), Is.EqualTo("zither"));
        Assert.That(value.TypeCode, Is.EqualTo(XdmTypeCode.Token));
    }

    // ── fn:index-of ───────────────────────────────────────────────────────────

    [TestCase("index-of(xs:double('NaN'), xs:double('NaN'))")]
    [TestCase("index-of(xs:double('NaN'), xs:float('NaN'))")]
    [TestCase("index-of((1, xs:float('NaN'), 2), xs:float('NaN'))")]
    public void IndexOf_NaN_IsNeverFound(string expression)
    {
        // F&O section 15.1.4: the comparison is eq, and NaN eq NaN is false
        // Arrange / Act
        List<XdmItem> result = Run(expression);

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void IndexOf_SearchValueIsTheEmptySequence_ThrowsXPTY0004()
    {
        // F&O section 15.1.4: $search is exactly one xs:anyAtomicType
        // Arrange / Act
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => Run("index-of(1 to 10, (1 to 10)[. div 2 = 0][1])"))!;

        // Assert
        Assert.That(ex.ErrorCode, Is.EqualTo(XPathErrors.XPTY0004));
    }
}
