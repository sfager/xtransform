using System;
using System.Globalization;
using System.Numerics;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xdm;

/// <summary>P5-07: xs:decimal has as many digits as the value needs; System.Decimal is only the common case.</summary>
[TestFixture]
public sealed class XsdDecimalBigTests
{
    private const string Forty = "99999999999999999999999999999999999999999"; // 41 digits

    [TestCase(Forty, Forty)]
    [TestCase("-" + Forty + ".5", "-" + Forty + ".5")]
    [TestCase("0.0000000000000000000000000000000001", "0.0000000000000000000000000000000001")]
    [TestCase("123456789012345678901234567890.1200", "123456789012345678901234567890.12")]
    [TestCase("0.00000000000000000000000000001", "0.00000000000000000000000000001")]
    public void Parse_MoreThan28Digits_KeepsEveryDigit(string input, string expected)
    {
        // Arrange / Act
        XsdDecimal value = XsdDecimal.Parse(input);

        // Assert
        Assert.That(value.ToString(), Is.EqualTo(expected));
    }

    [Test]
    public void Equals_SameValueOfDifferentLength_IsTrueWithOneHashCode()
    {
        // Arrange
        XsdDecimal a = XsdDecimal.Parse(Forty + ".0");
        XsdDecimal b = XsdDecimal.Parse(Forty);

        // Act / Assert
        Assert.That(a, Is.EqualTo(b));
        Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
    }

    [Test]
    public void CompareTo_BigAndSmall_OrdersByValue()
    {
        // Arrange
        XsdDecimal big = XsdDecimal.Parse(Forty);
        XsdDecimal small = new XsdDecimal(5m);

        // Act / Assert
        Assert.That(big, Is.GreaterThan(small));
        Assert.That(XsdDecimal.Negate(big), Is.LessThan(small));
    }

    [Test]
    public void Value_BeyondSystemDecimal_RaisesOverflowException()
    {
        // Arrange
        XsdDecimal big = XsdDecimal.Parse(Forty);

        // Act / Assert
        Assert.That(() => big.Value, Throws.TypeOf<OverflowException>());
    }

    [Test]
    public void Add_ResultBeyond28Digits_IsExact()
    {
        // Arrange
        XsdDecimal a = XsdDecimal.Parse("79228162514264337593543950335");
        XsdDecimal b = new XsdDecimal(1m);

        // Act
        XsdDecimal sum = XsdDecimal.Add(a, b);

        // Assert
        Assert.That(sum.ToString(), Is.EqualTo("79228162514264337593543950336"));
        Assert.That(XsdDecimal.Subtract(sum, b), Is.EqualTo(a));
    }

    [Test]
    public void Multiply_TwoLargeValues_IsExact()
    {
        // Arrange
        XsdDecimal a = XsdDecimal.Parse("12345678901234567890.5");

        // Act / Assert
        Assert.That(XsdDecimal.Multiply(a, new XsdDecimal(2m)).ToString(), Is.EqualTo("24691357802469135781"));
    }

    [TestCase("1", "3", "0.3333333333333333333333333333")]
    [TestCase("2", "3", "0.6666666666666666666666666667")]
    [TestCase("10", "3", "3.333333333333333333333333333")]
    [TestCase("1", "2", "0.5")]
    [TestCase("-7", "2", "-3.5")]
    [TestCase("99999999999999999999999999999999999999999", "2", "49999999999999999999999999999999999999999.5")]
    public void Divide_QuotientHas28SignificantDigits_ExactQuotientsAreExact(string a, string b, string expected)
    {
        // Arrange / Act
        XsdDecimal quotient = XsdDecimal.Divide(XsdDecimal.Parse(a), XsdDecimal.Parse(b));

        // Assert
        Assert.That(quotient.ToString(), Is.EqualTo(expected));
    }

    [Test]
    public void Remainder_HasTheSignOfTheDividend()
    {
        // Arrange / Act / Assert
        Assert.That(XsdDecimal.Remainder(new XsdDecimal(-7.5m), new XsdDecimal(2m)).ToString(), Is.EqualTo("-1.5"));
        Assert.That(XsdDecimal.Remainder(XsdDecimal.Parse(Forty), new XsdDecimal(7m)).ToString(), Is.EqualTo("4"));
    }

    [TestCase("2.5", 3)]
    [TestCase("-2.5", -2)]
    [TestCase("0.4", 0)]
    public void Round_HalfTowardsPositiveInfinity(string input, int expected)
    {
        // Arrange / Act / Assert
        Assert.That(XsdDecimal.Round(XsdDecimal.Parse(input)).ToString(), Is.EqualTo(expected.ToString(CultureInfo.InvariantCulture)));
    }

    [TestCase("2.5", 0, "2")]
    [TestCase("3.5", 0, "4")]
    [TestCase("1.125", 2, "1.12")]
    [TestCase("1234.5", -2, "1200")]
    [TestCase("1250", -2, "1200")]
    [TestCase("1350", -2, "1400")]
    [TestCase("-2.5", 0, "-2")]
    public void RoundHalfToEven_RoundsToThePrecision(string input, int precision, string expected)
    {
        // Arrange / Act / Assert
        Assert.That(XsdDecimal.RoundHalfToEven(XsdDecimal.Parse(input), precision).ToString(), Is.EqualTo(expected));
    }

    [TestCase("2.5", "2", "3")]
    [TestCase("-2.5", "-3", "-2")]
    [TestCase("7", "7", "7")]
    public void FloorAndCeiling_RoundTowardsTheNeighbouringWholeNumber(string input, string floor, string ceiling)
    {
        // Arrange
        XsdDecimal value = XsdDecimal.Parse(input);

        // Act / Assert
        Assert.That(XsdDecimal.Floor(value).ToString(), Is.EqualTo(floor));
        Assert.That(XsdDecimal.Ceiling(value).ToString(), Is.EqualTo(ceiling));
    }

    [Test]
    public void ToDouble_BigValue_IsTheNearestDouble()
    {
        // Arrange / Act / Assert
        Assert.That(XsdDecimal.Parse(Forty).ToDouble(), Is.EqualTo(1e41));
    }

    [Test]
    public void TruncateToBigInteger_DropsTheFraction()
    {
        // Arrange / Act / Assert
        Assert.That(XsdDecimal.Parse("-" + Forty + ".9").TruncateToBigInteger(), Is.EqualTo(-BigInteger.Parse(Forty, CultureInfo.InvariantCulture)));
    }
}
