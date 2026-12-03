// op:subtract-dateTimes, op:subtract-dates and op:subtract-times (F&O section 10.7): the timezones of the operands count.

using NUnit.Framework;
using XTransform.Xdm;
using XTransform.XPath;

namespace XTransform.Tests.XPath.Runtime;

[TestFixture]
internal sealed class DateTimeSubtractionTests
{
    private static XdmAtomicValue Eval(string expr, int implicitTimezoneMinutes = 0)
    {
        CompiledExpression ce = XPathCompiler.ParseAndCompile(
            expr,
            SourceSpan.None,
            DictionaryNamespaceResolver.Default,
            BuiltInFunctionLibrary.Instance);
        XdmItem? item = ce.Root.EvaluateItem(DynamicContext.Root(new RunState(implicitTimezoneMinutes: implicitTimezoneMinutes)).WithFrame(ce.SlotCount));
        Assert.That(item, Is.Not.Null, $"'{expr}' returned the empty sequence");
        return (XdmAtomicValue)item!;
    }

    [TestCase("xs:dateTime('2000-10-30T06:12:00-05:00') - xs:dateTime('1999-11-28T09:00:00Z')", "P337DT2H12M")]
    [TestCase("xs:dateTime('2000-10-30T11:12:00Z') - xs:dateTime('1999-11-28T09:00:00Z')", "P337DT2H12M")]
    [TestCase("xs:date('2000-10-30+05:00') - xs:date('1999-11-28Z')", "P336DT19H")]
    [TestCase("xs:date('2000-10-15-05:00') - xs:date('2000-10-10+02:00')", "P5DT7H")]
    [TestCase("xs:time('11:00:00-05:00') - xs:time('21:30:00+05:30')", "PT0S")]
    [TestCase("xs:time('17:00:00-06:00') - xs:time('08:00:00+09:00')", "P1D")]
    [TestCase("xs:dateTime('2008-12-31T12:00:00') - xs:dateTime('2002-12-31T12:00:00+01:00')", "P2192DT1H")]
    [TestCase("xs:dateTime('2002-12-31T12:00:00+01:00') - xs:dateTime('2008-12-31T12:00:00')", "-P2192DT1H")]
    public void Subtract_UsesTheTimezoneOfEachOperand(string expression, string expected)
    {
        // Arrange / Act
        XdmAtomicValue result = Eval(expression);

        // Assert
        Assert.That(result.GetStringValue(), Is.EqualTo(expected));
    }

    [Test]
    public void Subtract_OperandWithoutATimezone_UsesTheImplicitTimezone()
    {
        // Arrange: the implicit timezone is +02:00, so 12:00:00 is 10:00:00Z
        // Act
        XdmAtomicValue result = Eval("xs:time('12:00:00Z') - xs:time('12:00:00')", implicitTimezoneMinutes: 120);

        // Assert
        Assert.That(result.GetStringValue(), Is.EqualTo("PT2H"));
    }

    [TestCase("xs:dateTime('-25252734927766554-12-31T12:00:00') - xs:dateTime('25252734927766554-12-31T12:00:00')")]
    [TestCase("xs:date('-25252734927766554-12-31') - xs:date('25252734927766554-12-31')")]
    public void Subtract_ResultBeyondTheRangeOfDayTimeDuration_ThrowsFODT0001(string expression)
    {
        // Arrange / Act
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => Eval(expression))!;

        // Assert
        Assert.That(ex.ErrorCode.LocalName, Is.EqualTo("FODT0001"));
    }

    [TestCase("xs:time('08:01:23') + xs:yearMonthDuration('P1Y')")]
    [TestCase("xs:yearMonthDuration('P1Y') + xs:time('08:01:23')")]
    [TestCase("xs:time('08:01:23') - xs:yearMonthDuration('P1Y')")]
    [TestCase("xs:time('08:01:23') + xs:duration('P1Y')")]
    public void TimePlusOrMinusAYearMonthDuration_ThrowsXPTY0004(string expression)
    {
        // F&O section 10.7: only an xs:dayTimeDuration can be added to an xs:time
        // Arrange / Act
        XPathDynamicException ex = Assert.Throws<XPathDynamicException>(() => Eval(expression))!;

        // Assert
        Assert.That(ex.ErrorCode.LocalName, Is.EqualTo("XPTY0004"));
    }

    [Test]
    public void TimePlusADayTimeDuration_Works()
    {
        // Arrange / Act
        XdmAtomicValue result = Eval("xs:time('08:01:23') + xs:dayTimeDuration('PT1H')");

        // Assert
        Assert.That(result.GetStringValue(), Is.EqualTo("09:01:23"));
    }
}
