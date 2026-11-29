using System.Collections.Generic;
using NUnit.Framework;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Tests.XPath.Runtime;

/// <summary>F&amp;O §6.4.4 fn:round and §7.4.3 fn:substring: halves round towards positive infinity, and -0 survives.</summary>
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
