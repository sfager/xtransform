using System;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace XTransform.Xdm;

// XSD 1.0 Part 2 §3.2.3 — decimal
/// <summary>
/// Immutable value type representing an xs:decimal, with as many digits as the value needs.
/// A value that <see cref="decimal"/> holds exactly is stored as a <see cref="decimal"/> (the common case, and what
/// <see cref="Value"/> returns); a value with more digits, or a larger magnitude, is stored as an integer and a scale.
/// </summary>
public readonly struct XsdDecimal : IEquatable<XsdDecimal>, IComparable<XsdDecimal>
{
    // Invariant: a value that decimal holds exactly is always in _value (_isBig is false), so equal values have one form.
    private readonly decimal _value;
    private readonly BigInteger _unscaled;
    private readonly int _scale;
    private readonly bool _isBig;

    /// <summary>Initializes a new <see cref="XsdDecimal"/> from a CLR <see cref="decimal"/>.</summary>
    public XsdDecimal(decimal value)
    {
        // Normalise -0 to 0
        _value = value == 0m ? 0m : value;
        _unscaled = default;
        _scale = 0;
        _isBig = false;
    }

    private XsdDecimal(BigInteger unscaled, int scale)
    {
        _value = 0m;
        _unscaled = unscaled;
        _scale = scale;
        _isBig = true;
    }

    /// <summary>
    /// The value as a CLR <see cref="decimal"/>.
    /// Throws <see cref="OverflowException"/> when the value has more digits than <see cref="decimal"/> can hold.
    /// </summary>
    public decimal Value => _isBig ? throw new OverflowException("The xs:decimal value does not fit in System.Decimal.") : _value;

    /// <summary>True when the value does not fit in a <see cref="decimal"/>.</summary>
    internal bool IsBig => _isBig;

    /// <summary>-1, 0 or 1.</summary>
    internal int Sign => _isBig ? _unscaled.Sign : Math.Sign(_value);

    /// <summary>True for zero.</summary>
    internal bool IsZero => !_isBig && _value == 0m;

    // ── Exact parts ─────────────────────────────────────────────────────────

    // The value as unscaled / 10^scale, scale >= 0.
    private void Parts(out BigInteger unscaled, out int scale)
    {
        if (_isBig)
        {
            unscaled = _unscaled;
            scale = _scale;
            return;
        }

        int[] bits = decimal.GetBits(_value);
        BigInteger mantissa = ((BigInteger)(uint)bits[2] << 64) | ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
        unscaled = bits[3] < 0 ? -mantissa : mantissa;
        scale = (bits[3] >> 16) & 0xFF;
    }

    private static readonly BigInteger s_decimalLimit = BigInteger.One << 96;

    // Builds the value unscaled / 10^scale (scale may be negative) in its one form.
    private static XsdDecimal FromParts(BigInteger unscaled, int scale)
    {
        if (unscaled.IsZero)
        {
            return default;
        }

        if (scale < 0)
        {
            unscaled *= Pow10(-scale);
            scale = 0;
        }

        // Drop the trailing zeros of the fraction, so that equal values have equal parts.
        while (scale > 0)
        {
            BigInteger quotient = BigInteger.DivRem(unscaled, 10, out BigInteger remainder);
            if (!remainder.IsZero)
            {
                break;
            }

            unscaled = quotient;
            scale--;
        }

        BigInteger magnitude = BigInteger.Abs(unscaled);
        if (scale <= 28 && magnitude < s_decimalLimit)
        {
            uint low = (uint)(magnitude & uint.MaxValue);
            uint middle = (uint)((magnitude >> 32) & uint.MaxValue);
            uint high = (uint)((magnitude >> 64) & uint.MaxValue);
            return new XsdDecimal(new decimal((int)low, (int)middle, (int)high, unscaled.Sign < 0, (byte)scale));
        }

        return new XsdDecimal(unscaled, scale);
    }

    private static BigInteger Pow10(int exponent) => BigInteger.Pow(10, exponent);

    private static int Digits(BigInteger magnitude) => magnitude.ToString(CultureInfo.InvariantCulture).Length;

    // ── Conversions ─────────────────────────────────────────────────────────

    /// <summary>The xs:decimal with the value of <paramref name="value"/>.</summary>
    internal static XsdDecimal FromBigInteger(BigInteger value) => FromParts(value, 0);

    /// <summary>The xs:decimal for an integral double that <see cref="decimal"/> cannot hold.</summary>
    internal static XsdDecimal FromLargeDouble(double value) => FromBigInteger(new BigInteger(value));

    /// <summary>The integer part, rounded towards zero.</summary>
    internal BigInteger TruncateToBigInteger()
    {
        Parts(out BigInteger unscaled, out int scale);
        return scale == 0 ? unscaled : BigInteger.Divide(unscaled, Pow10(scale));
    }

    /// <summary>The nearest double.</summary>
    internal double ToDouble() => _isBig ? double.Parse(ToString(), NumberStyles.Float, CultureInfo.InvariantCulture) : (double)_value;

    // ── Arithmetic (exact, except Divide) ───────────────────────────────────

    private static void Align(XsdDecimal a, XsdDecimal b, out BigInteger x, out BigInteger y, out int scale)
    {
        a.Parts(out x, out int sa);
        b.Parts(out y, out int sb);
        scale = Math.Max(sa, sb);
        if (sa < scale)
        {
            x *= Pow10(scale - sa);
        }

        if (sb < scale)
        {
            y *= Pow10(scale - sb);
        }
    }

    internal static XsdDecimal Negate(XsdDecimal value) => value._isBig ? new XsdDecimal(-value._unscaled, value._scale) : new XsdDecimal(-value._value);

    internal static XsdDecimal Abs(XsdDecimal value) => value.Sign < 0 ? Negate(value) : value;

    internal static XsdDecimal Add(XsdDecimal a, XsdDecimal b)
    {
        Align(a, b, out BigInteger x, out BigInteger y, out int scale);
        return FromParts(x + y, scale);
    }

    internal static XsdDecimal Subtract(XsdDecimal a, XsdDecimal b)
    {
        Align(a, b, out BigInteger x, out BigInteger y, out int scale);
        return FromParts(x - y, scale);
    }

    internal static XsdDecimal Multiply(XsdDecimal a, XsdDecimal b)
    {
        a.Parts(out BigInteger x, out int sa);
        b.Parts(out BigInteger y, out int sb);
        return FromParts(x * y, sa + sb);
    }

    // XPath 2.0 §3.4 (op:numeric-divide): the precision of the quotient is implementation-defined, at least 18 digits. It has 28
    // significant digits, as System.Decimal gives, rounded half up; an exact quotient keeps all its digits.
    internal static XsdDecimal Divide(XsdDecimal a, XsdDecimal b)
    {
        if (b.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (a.IsZero)
        {
            return default;
        }

        a.Parts(out BigInteger x, out int sa);
        b.Parts(out BigInteger y, out int sb);
        BigInteger numerator = BigInteger.Abs(x);
        BigInteger denominator = BigInteger.Abs(y);

        // The value is (x / y) * 10^(sb - sa). A quotient that ends (the reduced denominator has no factor but 2 and 5) is exact.
        BigInteger reduced = denominator / BigInteger.GreatestCommonDivisor(numerator, denominator);
        int twos = 0;
        int fives = 0;
        while (reduced.IsEven)
        {
            reduced /= 2;
            twos++;
        }

        while ((reduced % 5).IsZero)
        {
            reduced /= 5;
            fives++;
        }

        int shift;
        BigInteger quotient;
        if (reduced.IsOne && Math.Max(twos, fives) <= 200)
        {
            shift = Math.Max(twos, fives);
            quotient = BigInteger.Divide(numerator * Pow10(shift), denominator);
            return FromParts((x.Sign < 0) != (y.Sign < 0) ? -quotient : quotient, shift + sa - sb);
        }

        // Otherwise scale x until the integer quotient has 29 digits or more, then cut it to 28.
        shift = Math.Max(0, 30 - (Digits(numerator) - Digits(denominator)));
        quotient = BigInteger.Divide(numerator * Pow10(shift), denominator);
        int extra = Digits(quotient) - 28;
        if (extra > 0)
        {
            BigInteger divisor = Pow10(extra);
            BigInteger cut = BigInteger.DivRem(quotient, divisor, out BigInteger dropped);
            quotient = dropped * 2 >= divisor ? cut + 1 : cut;
            shift -= extra;
        }

        bool negative = (x.Sign < 0) != (y.Sign < 0);
        return FromParts(negative ? -quotient : quotient, shift + sa - sb);
    }

    /// <summary>The remainder of a / b, with the sign of a (op:numeric-mod).</summary>
    internal static XsdDecimal Remainder(XsdDecimal a, XsdDecimal b)
    {
        if (b.IsZero)
        {
            throw new DivideByZeroException();
        }

        Align(a, b, out BigInteger x, out BigInteger y, out int scale);
        return FromParts(BigInteger.Remainder(x, y), scale);
    }

    /// <summary>The integer quotient of a / b, rounded towards zero (op:numeric-integer-divide).</summary>
    internal static BigInteger IntegerDivide(XsdDecimal a, XsdDecimal b)
    {
        if (b.IsZero)
        {
            throw new DivideByZeroException();
        }

        Align(a, b, out BigInteger x, out BigInteger y, out _);
        return BigInteger.Divide(x, y);
    }

    internal static XsdDecimal Floor(XsdDecimal value)
    {
        value.Parts(out BigInteger unscaled, out int scale);
        if (scale == 0)
        {
            return value;
        }

        BigInteger quotient = BigInteger.DivRem(unscaled, Pow10(scale), out BigInteger remainder);
        return FromParts(remainder.Sign < 0 ? quotient - 1 : quotient, 0);
    }

    internal static XsdDecimal Ceiling(XsdDecimal value)
    {
        value.Parts(out BigInteger unscaled, out int scale);
        if (scale == 0)
        {
            return value;
        }

        BigInteger quotient = BigInteger.DivRem(unscaled, Pow10(scale), out BigInteger remainder);
        return FromParts(remainder.Sign > 0 ? quotient + 1 : quotient, 0);
    }

    // F&O §6.4.4 (fn:round): round half towards positive infinity, to a whole number.
    internal static XsdDecimal Round(XsdDecimal value) => Floor(Add(value, new XsdDecimal(0.5m)));

    // F&O §6.4.4 (fn:round-half-to-even): round to `precision` digits after the decimal point (before it when negative).
    internal static XsdDecimal RoundHalfToEven(XsdDecimal value, int precision)
    {
        value.Parts(out BigInteger unscaled, out int scale);
        if (precision >= scale)
        {
            return value;
        }

        BigInteger divisor = Pow10(scale - precision);
        BigInteger quotient = BigInteger.DivRem(unscaled, divisor, out BigInteger remainder);
        int compared = (BigInteger.Abs(remainder) * 2).CompareTo(divisor);
        if (compared > 0 || (compared == 0 && !quotient.IsEven))
        {
            quotient += unscaled.Sign < 0 ? -1 : 1;
        }

        return FromParts(quotient, precision);
    }

    // XSD 1.0 Part 2 §3.2.3.1 — lexical representation: (\+|-)?[0-9]+(\.[0-9]*)?
    /// <summary>
    /// Parses an XSD decimal lexical form.
    /// Throws <see cref="XPathDynamicException"/> with <see cref="XPathErrors.FORG0001"/> on failure.
    /// </summary>
    public static XsdDecimal Parse(string lexical)
    {
        if (!TryParse(lexical, out XsdDecimal result))
        {
            throw new XPathDynamicException(
                XPathErrors.FORG0001,
                $"Invalid xs:decimal lexical value: '{lexical}'.",
                SourceSpan.None);
        }

        return result;
    }

    /// <summary>
    /// Tries to parse an XSD decimal lexical form, with any number of digits.
    /// Returns <see langword="false"/> without throwing on failure.
    /// </summary>
    public static bool TryParse(string lexical, out XsdDecimal result)
    {
        result = default;

        if (string.IsNullOrEmpty(lexical))
        {
            return false;
        }

        // Validate the lexical form (no exponent): optional leading sign, then digits, optional decimal point with digits.
        int start = 0;
        bool negative = false;
        if (lexical[0] == '+' || lexical[0] == '-')
        {
            negative = lexical[0] == '-';
            start = 1;
        }

        if (start >= lexical.Length)
        {
            return false;
        }

        bool hasDigit = false;
        int dot = -1;
        for (int i = start; i < lexical.Length; i++)
        {
            char c = lexical[i];
            if (c >= '0' && c <= '9')
            {
                hasDigit = true;
            }
            else if (c == '.' && dot < 0)
            {
                dot = i;
            }
            else
            {
                return false;
            }
        }

        if (!hasDigit)
        {
            return false;
        }

        // Short forms go through decimal.Parse, which is much faster than a BigInteger.
        if (lexical.Length <= 28)
        {
            if (!decimal.TryParse(
                    lexical,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out decimal small))
            {
                return false;
            }

            result = new XsdDecimal(small);
            return true;
        }

        StringBuilder digits = new StringBuilder(lexical.Length);
        for (int i = start; i < lexical.Length; i++)
        {
            if (i != dot)
            {
                digits.Append(lexical[i]);
            }
        }

        BigInteger unscaled = BigInteger.Parse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture);
        int scale = dot < 0 ? 0 : lexical.Length - dot - 1;
        result = FromParts(negative ? -unscaled : unscaled, scale);
        return true;
    }

    // F&O §17.1.2 — canonical representation: no trailing zeros after decimal point; no decimal point if integer
    /// <summary>
    /// Returns the XSD canonical lexical representation:
    /// no trailing zeros after the decimal point; no decimal point if the value is an integer.
    /// <c>-0</c> is normalised to <c>"0"</c>.
    /// </summary>
    public override string ToString()
    {
        if (_isBig)
        {
            return BigToString();
        }

        // -0 → "0" is handled by the constructor normalising to 0m.
        string raw = _value.ToString(CultureInfo.InvariantCulture);

        if (raw.IndexOf('.') < 0)
        {
            return raw;
        }

        // Strip trailing zeros after the decimal point, then the point itself if nothing remains.
        int end = raw.Length - 1;
        while (end > 0 && raw[end] == '0')
        {
            end--;
        }

        if (raw[end] == '.')
        {
            end--;
        }

        return raw.Substring(0, end + 1);
    }

    // The parts have no trailing zero in the fraction, so the digits are the canonical form with the point put in.
    private string BigToString()
    {
        string digits = BigInteger.Abs(_unscaled).ToString(CultureInfo.InvariantCulture);
        StringBuilder sb = new StringBuilder(digits.Length + 4);
        if (_unscaled.Sign < 0)
        {
            sb.Append('-');
        }

        if (_scale == 0)
        {
            return sb.Append(digits).ToString();
        }

        if (digits.Length <= _scale)
        {
            sb.Append("0.").Append('0', _scale - digits.Length).Append(digits);
        }
        else
        {
            sb.Append(digits, 0, digits.Length - _scale).Append('.').Append(digits, digits.Length - _scale, _scale);
        }

        return sb.ToString();
    }

    /// <inheritdoc />
    public bool Equals(XsdDecimal other) =>
        _isBig == other._isBig && (_isBig ? _scale == other._scale && _unscaled == other._unscaled : _value == other._value);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdDecimal other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _isBig ? (_unscaled.GetHashCode() * 397) ^ _scale : _value.GetHashCode();

    /// <inheritdoc />
    public int CompareTo(XsdDecimal other)
    {
        if (!_isBig && !other._isBig)
        {
            return _value.CompareTo(other._value);
        }

        Align(this, other, out BigInteger x, out BigInteger y, out _);
        return x.CompareTo(y);
    }

    /// <inheritdoc />
    public static bool operator ==(XsdDecimal l, XsdDecimal r) => l.Equals(r);

    /// <inheritdoc />
    public static bool operator !=(XsdDecimal l, XsdDecimal r) => !l.Equals(r);

    /// <inheritdoc />
    public static bool operator <(XsdDecimal l, XsdDecimal r) => l.CompareTo(r) < 0;

    /// <inheritdoc />
    public static bool operator >(XsdDecimal l, XsdDecimal r) => l.CompareTo(r) > 0;

    /// <inheritdoc />
    public static bool operator <=(XsdDecimal l, XsdDecimal r) => l.CompareTo(r) <= 0;

    /// <inheritdoc />
    public static bool operator >=(XsdDecimal l, XsdDecimal r) => l.CompareTo(r) >= 0;

    /// <summary>Implicitly converts a <see cref="decimal"/> to an <see cref="XsdDecimal"/>.</summary>
    public static implicit operator XsdDecimal(decimal value) => new XsdDecimal(value);

    /// <summary>
    /// Explicitly converts an <see cref="XsdDecimal"/> to a <see cref="decimal"/>.
    /// Throws <see cref="OverflowException"/> when the value does not fit.
    /// </summary>
    public static explicit operator decimal(XsdDecimal value) => value.Value;
}
