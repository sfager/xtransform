// F&O §15.1.3 — a string that is the same for two atomic values exactly when fn:distinct-values would treat them as one.

using System.Globalization;
using System.Numerics;
using XTransform.Xdm;

namespace XTransform.XPath.Operators;

/// <summary>Hashable keys for the atomic values whose equality is plain: strings (and the types that compare as strings), numbers and booleans.</summary>
internal static class AtomicKey
{
    /// <summary>
    /// The key of <paramref name="value"/>, or null for other types (dates, durations, QNames, ...), which are compared one by one.
    /// Numbers of every type that are equal share a key and NaN has one key (as <c>fn:distinct-values</c> wants).
    /// </summary>
    public static string? Of(XdmAtomicValue value, XdmCollation? collation)
    {
        XdmTypeCode code = value.TypeCode;
        if (code == XdmTypeCode.UntypedAtomic || code == XdmTypeCode.AnyUri || CastTable.PrimitiveTypeOf(code) == XdmTypeCode.String)
        {
            string text = value.GetStringValue();
            return "S" + (collation is null || collation.IsCodepoint ? text : collation.GetKey(text));
        }

        if (code == XdmTypeCode.Boolean)
        {
            return value.AsBoolean() ? "Btrue" : "Bfalse";
        }

        if (NumericPromotion.IsNumeric(code))
        {
            return NumberKey(value);
        }

        return null;
    }

    private static string NumberKey(XdmAtomicValue value)
    {
        switch (value.TypeCode)
        {
            case XdmTypeCode.Double:
                return FromDouble(value.AsDouble());
            case XdmTypeCode.Float:
                return FromDouble(value.AsFloat());
            case XdmTypeCode.Decimal:
            {
                XsdDecimal exact = value.AsDecimal();
                if (exact.IsBig)
                {
                    // Beyond System.Decimal and double: the whole number or the exact digits are the key.
                    BigInteger whole = exact.TruncateToBigInteger();
                    return XsdDecimal.FromBigInteger(whole) == exact
                        ? "N" + whole.ToString(CultureInfo.InvariantCulture)
                        : "M" + exact.ToString();
                }

                decimal d = exact.Value;
                if (decimal.Truncate(d) == d)
                {
                    return "N" + new BigInteger(d).ToString(CultureInfo.InvariantCulture);
                }

                // A decimal that a double stands for exactly shares the double's key; any other keeps its own exact digits, so
                // 1.2 and 1.2000000000000001 stay distinct (F&O §15.1.3).
                double asDouble = (double)d;
                return (decimal)asDouble == d
                    ? "D" + asDouble.ToString("R", CultureInfo.InvariantCulture)
                    : "M" + (d / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture);
            }

            default:
                return "N" + value.AsBigInteger().ToString(CultureInfo.InvariantCulture);
        }
    }

    private static string FromDouble(double d)
    {
        if (double.IsNaN(d))
        {
            return "NaN";
        }

        if (double.IsInfinity(d))
        {
            return d > 0 ? "Ninf" : "N-inf";
        }

        return d == System.Math.Floor(d) && System.Math.Abs(d) < 1e30
            ? "N" + new BigInteger(d).ToString(CultureInfo.InvariantCulture)
            : "D" + d.ToString("R", CultureInfo.InvariantCulture);
    }
}
