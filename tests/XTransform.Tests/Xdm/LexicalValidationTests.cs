// Lexical forms that are not valid for their type (XSD 1.0 Part 2, F&O section 17.1.1): they are refused, they are not accepted loosely.
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xdm;

[TestFixture]
[Category("Cast")]
public sealed class LexicalValidationTests
{
    // ── xs:double and xs:float: only the XSD forms ────────────────────────────

    [TestCase(XdmTypeCode.Double, "nan")]
    [TestCase(XdmTypeCode.Double, "naN")]
    [TestCase(XdmTypeCode.Double, "Infinity")]
    [TestCase(XdmTypeCode.Double, "+INF")]
    [TestCase(XdmTypeCode.Double, "1,000")]
    [TestCase(XdmTypeCode.Double, "1e")]
    [TestCase(XdmTypeCode.Double, ".")]
    [TestCase(XdmTypeCode.Float, "nan")]
    [TestCase(XdmTypeCode.Float, "-Infinity")]
    [TestCase(XdmTypeCode.Float, "0x10")]
    public void TryParse_FloatingPointFormNotInXsd_IsRefused(XdmTypeCode type, string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, type, out XdmAtomicValue? value);

        // Assert
        Assert.That(ok, Is.False);
        Assert.That(value, Is.Null);
    }

    [TestCase(XdmTypeCode.Double, "1.5e3", 1500d)]
    [TestCase(XdmTypeCode.Double, "-.5", -0.5d)]
    [TestCase(XdmTypeCode.Double, "5.", 5d)]
    [TestCase(XdmTypeCode.Double, "+7E-1", 0.7d)]
    public void TryParse_FloatingPointXsdForm_IsAccepted(XdmTypeCode type, string lexical, double expected)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, type, out XdmAtomicValue? value);

        // Assert
        Assert.That(ok, Is.True);
        Assert.That(value!.AsDouble(), Is.EqualTo(expected));
    }

    // ── xs:anyURI ─────────────────────────────────────────────────────────────

    [TestCase("%gg")]
    [TestCase("http://www.example.com/file%GF.html")]
    [TestCase("100%")]
    [TestCase(":/cut.jpg")]
    [TestCase(":/")]
    public void TryParse_AnyUriWithBadEscapeOrLeadingColon_IsRefused(string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, XdmTypeCode.AnyUri, out _);

        // Assert
        Assert.That(ok, Is.False);
    }

    [TestCase("http://example.com/a%20b")]
    [TestCase("a/b?c=d#e")]
    [TestCase("")]
    public void TryParse_AnyUriValid_IsAccepted(string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, XdmTypeCode.AnyUri, out _);

        // Assert
        Assert.That(ok, Is.True);
    }

    // ── xs:base64Binary: the padding ──────────────────────────────────────────

    [TestCase("frfhforlksid745323==")]   // before "==" must be one of A, Q, g, w
    [TestCase("AAB=")]                   // before "=" must be one of A, E, I, M, Q, U, Y, c, g, k, o, s, w, 0, 4, 8
    public void TryParse_Base64WithNonZeroUnusedBits_IsRefused(string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, XdmTypeCode.Base64Binary, out _);

        // Assert
        Assert.That(ok, Is.False);
    }

    [TestCase("AQ==")]
    [TestCase("AQI=")]
    [TestCase(" AQIDBAUG A Q = = ")]     // white space anywhere, including inside the last group
    public void TryParse_Base64CanonicalPadding_IsAccepted(string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, XdmTypeCode.Base64Binary, out _);

        // Assert
        Assert.That(ok, Is.True);
    }

    // ── Durations: a 'T' needs a time component ───────────────────────────────

    [TestCase(XdmTypeCode.Duration, "P1Y24MT")]
    [TestCase(XdmTypeCode.DayTimeDuration, "P1DT")]
    [TestCase(XdmTypeCode.YearMonthDuration, "P1Y24MT")]
    [TestCase(XdmTypeCode.Duration, "PT")]
    public void TryParse_DurationWithTButNoTimeComponent_IsRefused(XdmTypeCode type, string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, type, out _);

        // Assert
        Assert.That(ok, Is.False);
    }

    [TestCase(XdmTypeCode.Duration, "P1Y2M3DT4H5M6S")]
    [TestCase(XdmTypeCode.DayTimeDuration, "P1DT0S")]
    [TestCase(XdmTypeCode.DayTimeDuration, "PT1H")]
    public void TryParse_DurationValid_IsAccepted(XdmTypeCode type, string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, type, out _);

        // Assert
        Assert.That(ok, Is.True);
    }

    // ── xs:dateTime and xs:time: seconds below 60 ─────────────────────────────

    [TestCase(XdmTypeCode.DateTime, "2002-02-15T21:01:60")]
    [TestCase(XdmTypeCode.Time, "21:01:60")]
    [TestCase(XdmTypeCode.Time, "21:01:60.5")]
    public void TryParse_SecondsOfSixtyOrMore_IsRefused(XdmTypeCode type, string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, type, out _);

        // Assert
        Assert.That(ok, Is.False);
    }

    [TestCase(XdmTypeCode.DateTime, "2002-02-15T21:01:59.999")]
    [TestCase(XdmTypeCode.Time, "21:01:59")]
    public void TryParse_SecondsBelowSixty_IsAccepted(XdmTypeCode type, string lexical)
    {
        // Arrange / Act
        bool ok = XdmAtomicValue.TryParse(lexical, type, out _);

        // Assert
        Assert.That(ok, Is.True);
    }
}
