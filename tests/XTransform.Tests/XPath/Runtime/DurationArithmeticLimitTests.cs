// Duration arithmetic at the edges of the types (F&O §10.5), and idiv with operands that are not numbers (F&O §6.2.5).

using System.Collections.Generic;
using NUnit.Framework;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Tests.XPath.Runtime;

[TestFixture]
internal sealed class DurationArithmeticLimitTests
{
    private static XdmAtomicValue Eval(string expr)
    {
        CompiledExpression ce = XPathCompiler.ParseAndCompile(
            expr,
            SourceSpan.None,
            DictionaryNamespaceResolver.Default,
            BuiltInFunctionLibrary.Instance);
        XdmItem? item = ce.Root.EvaluateItem(DynamicContext.Root(new RunState()));
        Assert.That(item, Is.Not.Null, $"'{expr}' returned the empty sequence");
        return (XdmAtomicValue)item!;
    }

    private static string ErrorCodeOf(string expr)
    {
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => Eval(expr))!;
        return ex.ErrorCode.LocalName;
    }

    // ── Multiplication ────────────────────────────────────────────────────────

    [TestCase("xs:dayTimeDuration('P3DT4H3M3.100S') * xs:double('INF')")]
    [TestCase("xs:dayTimeDuration('P3DT4H3M3.100S') * xs:double('-INF')")]
    [TestCase("xs:dayTimeDuration('P3D') * xs:double('1.7976931348623157E308')")]
    [TestCase("xs:yearMonthDuration('P1Y') * xs:double('INF')")]
    [TestCase("xs:yearMonthDuration('P1Y') * xs:double('1E300')")]
    public void Multiply_ResultOutOfRange_ThrowsFODT0002(string expression)
    {
        // F&O §10.5.3, §10.5.9: a result outside the range of the duration is FODT0002
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf(expression), Is.EqualTo("FODT0002"));
    }

    [TestCase("xs:dayTimeDuration('PT0S') * xs:double('1.7976931348623157E308')", "PT0S")]
    [TestCase("xs:dayTimeDuration('PT0S') * xs:double('-1.7976931348623157E308')", "PT0S")]
    [TestCase("xs:dayTimeDuration('PT1S') * 2.5", "PT2.5S")]
    public void Multiply_InRange_GivesTheProduct(string expression, string expected)
    {
        // Arrange / Act
        XdmAtomicValue result = Eval(expression);

        // Assert
        Assert.That(result.GetStringValue(), Is.EqualTo(expected));
    }

    // ── Division by a number ──────────────────────────────────────────────────

    [TestCase("xs:dayTimeDuration('P3D') div xs:double('INF')")]
    [TestCase("xs:dayTimeDuration('P3D') div xs:double('-INF')")]
    [TestCase("xs:dayTimeDuration('P15DT11H59M59S') div xs:double('-1.7976931348623157E308')")]
    [TestCase("xs:dayTimeDuration('PT0S') div xs:double('1.7976931348623157E308')")]
    public void Divide_ByAHugeNumber_GivesZero(string expression)
    {
        // The quotient is smaller than xs:decimal can hold, so it is zero
        // Arrange / Act
        XdmAtomicValue result = Eval(expression);

        // Assert
        Assert.That(result.GetStringValue(), Is.EqualTo("PT0S"));
    }

    [Test]
    public void Divide_ByATinyNumber_ThrowsFODT0002()
    {
        // 5E-324 converts to zero in decimal; the quotient is far beyond the range of the duration
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf("xs:dayTimeDuration('P3D') div xs:double('5E-324')"), Is.EqualTo("FODT0002"));
    }

    // ── Division by a duration ────────────────────────────────────────────────

    [Test]
    public void DivideDuration_QuotientBeyondDecimal_ThrowsFOAR0002()
    {
        // F&O §10.5.5: the quotient does not fit in xs:decimal
        // Arrange / Act / Assert
        Assert.That(
            ErrorCodeOf("xs:dayTimeDuration('P9223372036854775807D') div xs:dayTimeDuration('P0DT0H0M0.000000001S')"),
            Is.EqualTo("FOAR0002"));
    }

    // ── idiv ──────────────────────────────────────────────────────────────────

    [TestCase("1 idiv '1'")]
    [TestCase("'3' idiv '3'")]
    [TestCase("'3' idiv 1")]
    public void IntegerDivide_NonNumericOperand_ThrowsXPTY0004(string expression)
    {
        // F&O §6.2.5: both operands are numeric
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf(expression), Is.EqualTo("XPTY0004"));
    }

    [TestCase("1 idiv xs:double('NaN')")]
    [TestCase("1 idiv xs:float('NaN')")]
    [TestCase("xs:double('-INF') idiv xs:double('1')")]
    [TestCase("(0 div 0E0) idiv 2")]
    public void IntegerDivide_NaNOrInfiniteOperand_ThrowsFOAR0002(string expression)
    {
        // F&O section 6.2.5: a NaN operand or an infinite dividend is FOAR0002 (a zero divisor is FOAR0001)
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf(expression), Is.EqualTo("FOAR0002"));
    }

    [Test]
    public void IntegerDivide_ByZero_StillThrowsFOAR0001()
    {
        // Arrange / Act / Assert
        Assert.That(ErrorCodeOf("1 idiv 0"), Is.EqualTo("FOAR0001"));
    }
}
