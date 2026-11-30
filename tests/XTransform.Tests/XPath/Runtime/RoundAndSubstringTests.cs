using System.Collections.Generic;
using NUnit.Framework;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Tests.XPath.Runtime;

/// <summary>F&amp;O §6.4.4 fn:round, §6.4.5 fn:round-half-to-even and §7.4.3 fn:substring: halves round towards positive infinity (or the even neighbour), and -0 survives.</summary>
[TestFixture]
internal sealed class RoundAndSubstringTests
{
    [TestCase("substring('abcdef', 2.5, 3.6)", "cdef")]
    [TestCase("substring('12345', 1.5, 2.6)", "234")]
    [TestCase("substring('12345', 0, 3)", "12")]
    [TestCase("substring('12345', -1 div 0e0, 1 div 0e0)", "")]
    [TestCase("substring('12345', -1 div 0e0)", "12345")]
    [TestCase("substring('12345', 1 div 0e0)", "")]
    [TestCase("string(round(-0.25e0))", "-0")]
    [TestCase("string(round(-0.5e0))", "-0")]
    [TestCase("string(round(-0.51e0))", "-1")]
    [TestCase("string(round(0.5e0))", "1")]
    [TestCase("string(round(-1.5e0))", "-1")]
    [TestCase("string(round(xs:float('-0.25')))", "-0")]
    [TestCase("string(round-half-to-even(150.0150e0, 2))", "150.01")]
    [TestCase("string(round-half-to-even(250.0250e0, 2))", "250.03")]
    [TestCase("string(round-half-to-even(180.0180e0, 2))", "180.02")]
    [TestCase("string(round-half-to-even(250.0e0, -2))", "200")]
    [TestCase("string(round-half-to-even(150.0e0, -2))", "200")]
    [TestCase("string(round-half-to-even(-0.4e0))", "-0")]
    [TestCase("string(round-half-to-even(2.5e0))", "2")]
    [TestCase("string(1e-13)", "1.0E-13")]
    [TestCase("string(-1.5e30)", "-1.5E30")]
    [TestCase("string(1e21)", "1.0E21")]
    [TestCase("string(1e6)", "1.0E6")]
    [TestCase("string(999999e0)", "999999")]
    [TestCase("string(1234567e0)", "1.234567E6")]
    [TestCase("string(xs:float(1e-8))", "1.0E-8")]
    [TestCase("string(round-half-to-even(3.5e0))", "4")]
    [TestCase("string(round-half-to-even(xs:float(250.0250e0), 2))", "250.02")]
    public void Expression_FollowsTheRoundingRules(string expression, string expected)
    {
        // Arrange
        CompiledExpression compiled = XPathCompiler.ParseAndCompile(
            expression,
            SourceSpan.None,
            DictionaryNamespaceResolver.Default,
            BuiltInFunctionLibrary.Instance);

        // Act
        IXdmIterator iterator = compiled.Root.Iterate(DynamicContext.Root(new RunState()));
        List<XdmItem> items = new List<XdmItem>();
        XdmItem? item;
        while ((item = iterator.Next()) is not null)
        {
            items.Add(item);
        }

        // Assert
        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(((XdmAtomicValue)items[0]).AsString(), Is.EqualTo(expected));
    }
}
