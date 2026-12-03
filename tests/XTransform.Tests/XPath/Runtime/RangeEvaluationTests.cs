// P2-05: Range expression evaluation tests.
// XPath 2.0 §3.3 — range expressions.

using System.Collections.Generic;
using NUnit.Framework;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Tests.XPath.Runtime;

[TestFixture]
internal sealed class RangeEvaluationTests
{
    private static CompiledExpression Compile(string expr) =>
        XPathCompiler.ParseAndCompile(
            expr,
            SourceSpan.None,
            DictionaryNamespaceResolver.Default,
            EmptyFunctionLibrary.Instance);

    private static DynamicContext NewRoot() => DynamicContext.Root(new RunState());

    private static long[] Drain(IXdmIterator iter)
    {
        List<long> result = new List<long>();
        XdmItem? item;
        while ((item = iter.Next()) is not null)
        {
            result.Add(((XdmAtomicValue)item).AsInt64());
        }
        return result.ToArray();
    }

    // ── Basic range ───────────────────────────────────────────────────────────

    [Test]
    public void Range_OneToFive_ProducesFiveIntegers()
    {
        // Arrange
        CompiledExpression ce = Compile("1 to 5");

        // Act
        long[] result = Drain(ce.Root.Iterate(NewRoot()));

        // Assert
        Assert.That(result, Is.EqualTo(new long[] { 1, 2, 3, 4, 5 }));
    }

    [Test]
    public void Range_FiveToOne_ProducesEmpty()
    {
        // Arrange
        CompiledExpression ce = Compile("5 to 1");

        // Act
        long[] result = Drain(ce.Root.Iterate(NewRoot()));

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void Range_FiveToFive_ProducesSingleItem()
    {
        // Arrange
        CompiledExpression ce = Compile("5 to 5");

        // Act
        long[] result = Drain(ce.Root.Iterate(NewRoot()));

        // Assert
        Assert.That(result, Is.EqualTo(new long[] { 5 }));
    }

    [Test]
    public void Range_NegativeToPositive_ProducesSequence()
    {
        // Arrange
        CompiledExpression ce = Compile("-2 to 2");

        // Act
        long[] result = Drain(ce.Root.Iterate(NewRoot()));

        // Assert
        Assert.That(result, Is.EqualTo(new long[] { -2, -1, 0, 1, 2 }));
    }

    // ── Empty-sequence operands ───────────────────────────────────────────────

    [Test]
    public void Range_EmptyLeft_ProducesEmpty()
    {
        // Arrange
        CompiledExpression ce = Compile("() to 3");

        // Act
        long[] result = Drain(ce.Root.Iterate(NewRoot()));

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void Range_EmptyRight_ProducesEmpty()
    {
        // Arrange
        CompiledExpression ce = Compile("1 to ()");

        // Act
        long[] result = Drain(ce.Root.Iterate(NewRoot()));

        // Assert
        Assert.That(result, Is.Empty);
    }

    // ── Position tracking ─────────────────────────────────────────────────────

    [Test]
    public void Range_Position_IncrementsPerItem()
    {
        // Arrange
        CompiledExpression ce = Compile("1 to 3");
        IXdmIterator iter = ce.Root.Iterate(NewRoot());

        // Act
        iter.Next();
        iter.Next();

        // Assert
        Assert.That(iter.Position, Is.EqualTo(2));
    }

    // ── Clone ─────────────────────────────────────────────────────────────────

    [Test]
    public void Range_Clone_RestartsFromBeginning()
    {
        // Arrange
        CompiledExpression ce = Compile("1 to 5");
        IXdmIterator iter = ce.Root.Iterate(NewRoot());
        iter.Next();
        iter.Next();
        iter.Next();

        // Act
        IXdmIterator clone = iter.Clone();
        long[] cloneItems = Drain(clone);

        // Assert: clone starts from 1, not from where the original was
        Assert.That(cloneItems, Is.EqualTo(new long[] { 1, 2, 3, 4, 5 }));
    }

    // ── All items are xs:integer ──────────────────────────────────────────────

    [Test]
    public void Range_AllItemsAreXsInteger()
    {
        // Arrange
        CompiledExpression ce = Compile("1 to 3");
        IXdmIterator iter = ce.Root.Iterate(NewRoot());

        // Act / Assert
        XdmItem? item;
        while ((item = iter.Next()) is not null)
        {
            Assert.That(item, Is.TypeOf<XdmAtomicValue>());
            Assert.That(((XdmAtomicValue)item).TypeCode, Is.EqualTo(XdmTypeCode.Integer));
        }
    }

    // ── A value compared with a range is a bounds test ────────────────────────

    [TestCase("5 = (1 to 10)", true)]
    [TestCase("1 = (1 to 10)", true)]
    [TestCase("10 = (1 to 10)", true)]
    [TestCase("0 = (1 to 10)", false)]
    [TestCase("11 = (1 to 10)", false)]
    [TestCase("(1 to 10) = 5", true)]
    [TestCase("5 = (10 to 1)", false)]
    [TestCase("() = (1 to 10)", false)]
    [TestCase("(0, 50, 7) = (1 to 10)", true)]
    [TestCase("(0, 50, 70) = (1 to 10)", false)]
    [TestCase("5.0 = (1 to 10)", true)]
    [TestCase("5.5 = (1 to 10)", false)]
    [TestCase("5e0 = (1 to 10)", true)]
    [TestCase("5 = (1 to 1000000000000)", true)]
    [TestCase("2000000000000 = (1 to 1000000000000)", false)]
    [TestCase("200000000000000000000000 = (1 to 10)", false)]
    public void GeneralEquals_AgainstRange_GivesTheExistentialAnswer(string expression, bool expected)
    {
        // Arrange
        CompiledExpression ce = Compile(expression);

        // Act
        bool result = ce.Root.EffectiveBooleanValue(NewRoot());

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void GeneralEquals_StringAgainstRange_RaisesXPTY0004()
    {
        // Arrange
        CompiledExpression ce = Compile("'a' = (1 to 10)");

        // Act
        XPathDynamicException? ex = Assert.Throws<XPathDynamicException>(() => ce.Root.EffectiveBooleanValue(NewRoot()));

        // Assert
        Assert.That(ex!.ErrorCode, Is.EqualTo(XPathErrors.XPTY0004));
    }

    // ── Bounds beyond a long: xs:integer has no upper limit ───────────────────

    [Test]
    public void Range_BoundsBeyondLong_ProducesEveryInteger()
    {
        // Arrange
        CompiledExpression ce = Compile("1000000000000000000000 to 1000000000000000000003");
        List<string> values = new List<string>();

        // Act
        IXdmIterator iter = ce.Root.Iterate(NewRoot());
        XdmItem? item;
        while ((item = iter.Next()) is not null)
        {
            values.Add(((XdmAtomicValue)item).GetStringValue());
        }

        // Assert
        Assert.That(string.Join(" ", values), Is.EqualTo("1000000000000000000000 1000000000000000000001 1000000000000000000002 1000000000000000000003"));
    }

    [Test]
    public void Range_StartsInLongAndEndsBeyondIt_CountsAcrossTheBoundary()
    {
        // Arrange
        CompiledExpression ce = Compile("9223372036854775806 to 9223372036854775809");

        // Act
        long count = 0;
        IXdmIterator iter = ce.Root.Iterate(NewRoot());
        while (iter.Next() is not null)
        {
            count++;
        }

        // Assert
        Assert.That(count, Is.EqualTo(4));
    }

    [TestCase("1000000000000000020001 = (1000000000000000000000 to 1000000000000010000003)", true)]
    [TestCase("-1000000000000000000000 < (-1000000000000000500003 to -1000000000000000000000)", false)]
    [TestCase("1 = (1000000000000000000000 to 1000000000000000000003)", false)]
    public void GeneralComparison_AgainstRangeBeyondLong_IsABoundsTest(string expression, bool expected)
    {
        // Arrange
        CompiledExpression ce = Compile(expression);

        // Act
        bool result = ce.Root.EffectiveBooleanValue(NewRoot());

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("5 < (1 to 1000000000000000)", true)]
    [TestCase("1000000000000000 < (1 to 1000000000000000)", false)]
    [TestCase("1000000000000000 <= (1 to 1000000000000000)", true)]
    [TestCase("5 > (1 to 1000000000000000)", true)]
    [TestCase("1 > (1 to 1000000000000000)", false)]
    [TestCase("1 >= (1 to 1000000000000000)", true)]
    [TestCase("(1 to 1000000000000000) < 2", true)]
    [TestCase("(1 to 1000000000000000) < 1", false)]
    [TestCase("(1 to 1000000000000000) > 1000000000000000", false)]
    [TestCase("(1 to 1000000000000000) >= 1000000000000000", true)]
    [TestCase("1000000000000000020001 < (1000000000000000000000 to 1000000000000500000003)", true)]
    [TestCase("3 != (3 to 3)", false)]
    [TestCase("3 != (3 to 4)", true)]
    [TestCase("() < (1 to 1000000000000000)", false)]
    public void GeneralComparison_AgainstARange_IsABoundsTest_NotAnEnumeration(string expression, bool expected)
    {
        // XPath 2.0 section 3.5.2: the comparison is true if it is true for some member; the nearest bound decides, so the range
        // (a thousand trillion members here) is never built
        // Arrange
        CompiledExpression ce = Compile(expression);

        // Act
        bool result = ce.Root.EffectiveBooleanValue(NewRoot());

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }
}
