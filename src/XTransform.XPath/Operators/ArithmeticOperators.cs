// F&O §6.2 — arithmetic operations on numeric types and durations.

using System;
using System.Numerics;
using XTransform.Xdm;

namespace XTransform.XPath.Operators;

/// <summary>
/// Implementation of XPath 2.0 arithmetic operators per F&amp;O §6.2.
/// Callers must pre-process operands through <see cref="Atomization.AtomizeSingle"/> before invoking.
/// </summary>
internal static class ArithmeticOperators
{
    // ── Add ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Implements <c>op:add</c> for numeric, duration, and dateTime operand pairs.
    /// F&amp;O §6.2.1, §10.5, §10.7.
    /// </summary>
    public static XdmAtomicValue Add(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        // F&O §6.2.1: xs:untypedAtomic → cast to xs:double
        left = CoerceUntypedAtomic(left, location);
        right = CoerceUntypedAtomic(right, location);

        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        // ── duration + duration ───────────────────────────────────────────────
        // F&O §10.5: duration subtypes only; mixed subtypes → XPTY0004
        if (IsDurationType(lt) && IsDurationType(rt))
        {
            return AddDurations(left, right, location);
        }

        // ── dateTime + duration ───────────────────────────────────────────────
        // F&O §10.7
        if (IsDateTimeType(lt) && IsDurationType(rt))
        {
            return AddDateTimeDuration(left, right, location);
        }

        if (IsDurationType(lt) && IsDateTimeType(rt))
        {
            // duration + dateTime = dateTime + duration (commutative per F&O §10.7)
            return AddDateTimeDuration(right, left, location);
        }

        // ── numeric + numeric ─────────────────────────────────────────────────
        XdmTypeCode common = NumericPromotion.CommonNumericType(left, right, location);
        XdmAtomicValue l = NumericPromotion.PromoteNumeric(left, common, location);
        XdmAtomicValue r = NumericPromotion.PromoteNumeric(right, common, location);

        return common switch
        {
            XdmTypeCode.Integer => XdmAtomicValue.Integer(l.AsBigInteger() + r.AsBigInteger()),
            XdmTypeCode.Decimal => XdmAtomicValue.Decimal(XsdDecimal.Add(l.AsDecimal(), r.AsDecimal())),
            XdmTypeCode.Float   => XdmAtomicValue.Float(l.AsFloat() + r.AsFloat()),
            XdmTypeCode.Double  => XdmAtomicValue.Double(l.AsDouble() + r.AsDouble()),
            _ => throw new InvalidOperationException($"Unexpected common numeric type: {common}"),
        };
    }

    // ── Subtract ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Implements <c>op:subtract</c> for numeric, duration, and dateTime operand pairs.
    /// F&amp;O §6.2.2, §10.5, §10.7.
    /// </summary>
    public static XdmAtomicValue Subtract(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location, int implicitTimezoneMinutes = 0)
    {
        left = CoerceUntypedAtomic(left, location);
        right = CoerceUntypedAtomic(right, location);

        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        // ── duration - duration ───────────────────────────────────────────────
        if (IsDurationType(lt) && IsDurationType(rt))
        {
            return SubtractDurations(left, right, location);
        }

        // ── dateTime - duration ───────────────────────────────────────────────
        if (IsDateTimeType(lt) && IsDurationType(rt))
        {
            // dateTime - duration = dateTime + (negated duration)
            XdmAtomicValue negDuration = NegateDuration(right, location);
            return AddDateTimeDuration(left, negDuration, location);
        }

        // ── dateTime - dateTime → xs:dayTimeDuration ──────────────────────────
        // F&O §10.7.4
        if (IsDateTimeType(lt) && IsDateTimeType(rt))
        {
            return SubtractDateTimes(left, right, location, implicitTimezoneMinutes);
        }

        // ── numeric - numeric ─────────────────────────────────────────────────
        XdmTypeCode common = NumericPromotion.CommonNumericType(left, right, location);
        XdmAtomicValue l = NumericPromotion.PromoteNumeric(left, common, location);
        XdmAtomicValue r = NumericPromotion.PromoteNumeric(right, common, location);

        return common switch
        {
            XdmTypeCode.Integer => XdmAtomicValue.Integer(l.AsBigInteger() - r.AsBigInteger()),
            XdmTypeCode.Decimal => XdmAtomicValue.Decimal(XsdDecimal.Subtract(l.AsDecimal(), r.AsDecimal())),
            XdmTypeCode.Float   => XdmAtomicValue.Float(l.AsFloat() - r.AsFloat()),
            XdmTypeCode.Double  => XdmAtomicValue.Double(l.AsDouble() - r.AsDouble()),
            _ => throw new InvalidOperationException($"Unexpected common numeric type: {common}"),
        };
    }

    // ── Multiply ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Implements <c>op:multiply</c> for numeric and duration operand pairs.
    /// F&amp;O §6.2.3, §10.5.
    /// </summary>
    public static XdmAtomicValue Multiply(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        left = CoerceUntypedAtomic(left, location);
        right = CoerceUntypedAtomic(right, location);

        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        // ── duration * number ─────────────────────────────────────────────────
        // F&O §10.5.3 / §10.5.9
        if (IsDurationType(lt) && NumericPromotion.IsNumeric(rt))
        {
            return MultiplyDuration(left, right, location);
        }

        // ── number * duration ─────────────────────────────────────────────────
        if (NumericPromotion.IsNumeric(lt) && IsDurationType(rt))
        {
            return MultiplyDuration(right, left, location);
        }

        // ── numeric * numeric ─────────────────────────────────────────────────
        XdmTypeCode common = NumericPromotion.CommonNumericType(left, right, location);
        XdmAtomicValue l = NumericPromotion.PromoteNumeric(left, common, location);
        XdmAtomicValue r = NumericPromotion.PromoteNumeric(right, common, location);

        return common switch
        {
            XdmTypeCode.Integer => XdmAtomicValue.Integer(l.AsBigInteger() * r.AsBigInteger()),
            XdmTypeCode.Decimal => XdmAtomicValue.Decimal(XsdDecimal.Multiply(l.AsDecimal(), r.AsDecimal())),
            XdmTypeCode.Float   => XdmAtomicValue.Float(l.AsFloat() * r.AsFloat()),
            XdmTypeCode.Double  => XdmAtomicValue.Double(l.AsDouble() * r.AsDouble()),
            _ => throw new InvalidOperationException($"Unexpected common numeric type: {common}"),
        };
    }

    // ── Divide ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Implements <c>op:divide</c> per F&amp;O §6.2.4.
    /// xs:integer / xs:integer yields xs:decimal.
    /// Division by zero for integer/decimal raises FOAR0001; for float/double produces ±Infinity or NaN.
    /// </summary>
    public static XdmAtomicValue Divide(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        left = CoerceUntypedAtomic(left, location);
        right = CoerceUntypedAtomic(right, location);

        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        // ── duration div number ───────────────────────────────────────────────
        // F&O §10.5.4 / §10.5.10
        if (IsDurationType(lt) && NumericPromotion.IsNumeric(rt))
        {
            return DivideDurationByNumber(left, right, location);
        }

        // ── duration div duration → xs:decimal ───────────────────────────────
        // F&O §10.5.5 / §10.5.11
        if (IsDurationType(lt) && IsDurationType(rt))
        {
            return DivideDurationByDuration(left, right, location);
        }

        // ── numeric / numeric ─────────────────────────────────────────────────
        // F&O §6.2.4: if both operands are xs:integer, result type is xs:decimal
        bool bothInteger = NumericPromotion.IsIntegerFamily(lt) && NumericPromotion.IsIntegerFamily(rt);

        XdmTypeCode common;
        if (bothInteger)
        {
            common = XdmTypeCode.Decimal;
        }
        else
        {
            common = NumericPromotion.CommonNumericType(left, right, location);
        }

        XdmAtomicValue l = NumericPromotion.PromoteNumeric(left, common, location);
        XdmAtomicValue r = NumericPromotion.PromoteNumeric(right, common, location);

        switch (common)
        {
            case XdmTypeCode.Decimal:
            {
                XsdDecimal rd = r.AsDecimal();
                if (rd.IsZero)
                {
                    throw new XPathDynamicException(XPathErrors.FOAR0001, "Division by zero.", location);
                }
                return XdmAtomicValue.Decimal(XsdDecimal.Divide(l.AsDecimal(), rd));
            }

            case XdmTypeCode.Float:
                return XdmAtomicValue.Float(l.AsFloat() / r.AsFloat());  // IEEE: 0/0 → NaN, x/0 → ±Inf

            case XdmTypeCode.Double:
                return XdmAtomicValue.Double(l.AsDouble() / r.AsDouble());  // IEEE: 0/0 → NaN

            default:
                throw new InvalidOperationException($"Unexpected common numeric type: {common}");
        }
    }

    // ── IntegerDivide ─────────────────────────────────────────────────────────

    /// <summary>
    /// Implements <c>idiv</c> per F&amp;O §6.2.5.
    /// Result is always xs:integer (truncated toward zero).
    /// </summary>
    public static XdmAtomicValue IntegerDivide(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        left = CoerceUntypedAtomic(left, location);
        right = CoerceUntypedAtomic(right, location);

        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        // F&O §6.2.5: both operands are numeric; anything else is a type error
        if (!NumericPromotion.IsNumeric(lt) || !NumericPromotion.IsNumeric(rt))
        {
            throw new XPathDynamicException(
                XPathErrors.XPTY0004,
                $"idiv requires numeric operands; got xs:{CastTable.GetXsLocalName(NumericPromotion.IsNumeric(lt) ? rt : lt)}.",
                location);
        }

        // idiv by zero is always FOAR0001 regardless of type
        // F&O §6.2.5: a NaN or infinite quotient (a NaN operand, or an infinite dividend) is FOAR0002; a zero divisor is FOAR0001
        if (lt == XdmTypeCode.Double || rt == XdmTypeCode.Double)
        {
            XdmTypeCode common = NumericPromotion.CommonNumericType(left, right, location);
            XdmAtomicValue l = NumericPromotion.PromoteNumeric(left, common, location);
            XdmAtomicValue r = NumericPromotion.PromoteNumeric(right, common, location);
            double ld = l.AsDouble();
            double rd = r.AsDouble();
            if (rd == 0.0)
            {
                throw new XPathDynamicException(XPathErrors.FOAR0001, "idiv by zero.", location);
            }
            double q = ld / rd;
            if (double.IsNaN(q) || double.IsInfinity(q))
            {
                throw new XPathDynamicException(XPathErrors.FOAR0002, "idiv produces NaN or Infinity.", location);
            }
            return XdmAtomicValue.Integer(new BigInteger(Math.Truncate(q)));
        }

        if (lt == XdmTypeCode.Float || rt == XdmTypeCode.Float)
        {
            XdmTypeCode common = NumericPromotion.CommonNumericType(left, right, location);
            XdmAtomicValue l = NumericPromotion.PromoteNumeric(left, common, location);
            XdmAtomicValue r = NumericPromotion.PromoteNumeric(right, common, location);
            float lf = l.AsFloat();
            float rf = r.AsFloat();
            if (rf == 0.0f)
            {
                throw new XPathDynamicException(XPathErrors.FOAR0001, "idiv by zero.", location);
            }
            float qf = lf / rf;
            if (float.IsNaN(qf) || float.IsInfinity(qf))
            {
                throw new XPathDynamicException(XPathErrors.FOAR0002, "idiv produces NaN or Infinity.", location);
            }
            return XdmAtomicValue.Integer(new BigInteger((double)Math.Truncate(qf)));
        }

        // Decimal / integer family
        if (lt == XdmTypeCode.Decimal || rt == XdmTypeCode.Decimal)
        {
            XdmAtomicValue lp = NumericPromotion.PromoteNumeric(left, XdmTypeCode.Decimal, location);
            XdmAtomicValue rp = NumericPromotion.PromoteNumeric(right, XdmTypeCode.Decimal, location);
            XsdDecimal rd = rp.AsDecimal();
            if (rd.IsZero)
            {
                throw new XPathDynamicException(XPathErrors.FOAR0001, "idiv by zero.", location);
            }
            return XdmAtomicValue.Integer(XsdDecimal.IntegerDivide(lp.AsDecimal(), rd));
        }

        // Both integer family
        BigInteger li = left.AsBigInteger();
        BigInteger ri = right.AsBigInteger();
        if (ri == BigInteger.Zero)
        {
            throw new XPathDynamicException(XPathErrors.FOAR0001, "idiv by zero.", location);
        }

        // Truncate toward zero: BigInteger.Divide truncates toward zero
        BigInteger result = BigInteger.Divide(li, ri);
        return XdmAtomicValue.Integer(result);
    }

    // ── Modulo ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Implements <c>mod</c> per F&amp;O §6.2.6.
    /// Result type follows the left operand's numeric type.
    /// </summary>
    public static XdmAtomicValue Modulo(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        left = CoerceUntypedAtomic(left, location);
        right = CoerceUntypedAtomic(right, location);

        XdmTypeCode common = NumericPromotion.CommonNumericType(left, right, location);
        XdmAtomicValue l = NumericPromotion.PromoteNumeric(left, common, location);
        XdmAtomicValue r = NumericPromotion.PromoteNumeric(right, common, location);

        switch (common)
        {
            case XdmTypeCode.Integer:
            {
                BigInteger ri = r.AsBigInteger();
                if (ri == BigInteger.Zero)
                {
                    throw new XPathDynamicException(XPathErrors.FOAR0001, "mod by zero.", location);
                }
                return XdmAtomicValue.Integer(l.AsBigInteger() % ri);
            }

            case XdmTypeCode.Decimal:
            {
                XsdDecimal rd = r.AsDecimal();
                if (rd.IsZero)
                {
                    throw new XPathDynamicException(XPathErrors.FOAR0001, "mod by zero.", location);
                }
                return XdmAtomicValue.Decimal(XsdDecimal.Remainder(l.AsDecimal(), rd));
            }

            case XdmTypeCode.Float:
                return XdmAtomicValue.Float(l.AsFloat() % r.AsFloat()); // IEEE remainder

            case XdmTypeCode.Double:
                return XdmAtomicValue.Double(l.AsDouble() % r.AsDouble()); // IEEE remainder

            default:
                throw new InvalidOperationException($"Unexpected common numeric type: {common}");
        }
    }

    // ── Negate ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Implements unary minus per F&amp;O §6.2.7.
    /// </summary>
    public static XdmAtomicValue Negate(XdmAtomicValue value, SourceSpan location)
    {
        value = CoerceUntypedAtomic(value, location);

        switch (value.TypeCode)
        {
            case XdmTypeCode.Integer:
            case XdmTypeCode.NonPositiveInteger:
            case XdmTypeCode.NegativeInteger:
            case XdmTypeCode.Long:
            case XdmTypeCode.Int:
            case XdmTypeCode.Short:
            case XdmTypeCode.Byte:
            case XdmTypeCode.NonNegativeInteger:
            case XdmTypeCode.UnsignedLong:
            case XdmTypeCode.UnsignedInt:
            case XdmTypeCode.UnsignedShort:
            case XdmTypeCode.UnsignedByte:
            case XdmTypeCode.PositiveInteger:
                return XdmAtomicValue.Integer(-value.AsBigInteger());

            case XdmTypeCode.Decimal:
                return XdmAtomicValue.Decimal(XsdDecimal.Negate(value.AsDecimal()));

            case XdmTypeCode.Float:
                return XdmAtomicValue.Float(-value.AsFloat());

            case XdmTypeCode.Double:
                return XdmAtomicValue.Double(-value.AsDouble());

            case XdmTypeCode.Duration:
            case XdmTypeCode.DayTimeDuration:
            case XdmTypeCode.YearMonthDuration:
                return NegateDuration(value, location);

            default:
                throw new XPathDynamicException(
                    XPathErrors.XPTY0004,
                    $"Unary minus is not defined for xs:{CastTable.GetXsLocalName(value.TypeCode)}.",
                    location);
        }
    }

    // ── Duration arithmetic helpers ───────────────────────────────────────────

    private static XdmAtomicValue AddDurations(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        // F&O §10.5: same subtype + same subtype only; mixed subtypes → XPTY0004
        if (lt == XdmTypeCode.YearMonthDuration && rt == XdmTypeCode.YearMonthDuration)
        {
            XsdDuration ld = left.AsDuration();
            XsdDuration rd = right.AsDuration();
            return XdmAtomicValue.YearMonthDuration(new XsdDuration(ld.Months + rd.Months, new XsdDecimal(0m)));
        }

        if (lt == XdmTypeCode.DayTimeDuration && rt == XdmTypeCode.DayTimeDuration)
        {
            XsdDuration ld = left.AsDuration();
            XsdDuration rd = right.AsDuration();
            decimal newSecs = ld.Seconds.Value + rd.Seconds.Value;
            return XdmAtomicValue.DayTimeDuration(new XsdDuration(0, new XsdDecimal(newSecs)));
        }

        // Both plain xs:duration
        if (lt == XdmTypeCode.Duration && rt == XdmTypeCode.Duration)
        {
            XsdDuration ld = left.AsDuration();
            XsdDuration rd = right.AsDuration();
            return XdmAtomicValue.Duration(new XsdDuration(
                ld.Months + rd.Months,
                new XsdDecimal(ld.Seconds.Value + rd.Seconds.Value)));
        }

        // Mixed subtype — XPTY0004
        throw new XPathDynamicException(
            XPathErrors.XPTY0004,
            "Cannot add duration subtypes of different kinds.",
            location);
    }

    private static XdmAtomicValue SubtractDurations(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        if (lt == XdmTypeCode.YearMonthDuration && rt == XdmTypeCode.YearMonthDuration)
        {
            XsdDuration ld = left.AsDuration();
            XsdDuration rd = right.AsDuration();
            return XdmAtomicValue.YearMonthDuration(new XsdDuration(ld.Months - rd.Months, new XsdDecimal(0m)));
        }

        if (lt == XdmTypeCode.DayTimeDuration && rt == XdmTypeCode.DayTimeDuration)
        {
            XsdDuration ld = left.AsDuration();
            XsdDuration rd = right.AsDuration();
            decimal newSecs = ld.Seconds.Value - rd.Seconds.Value;
            return XdmAtomicValue.DayTimeDuration(new XsdDuration(0, new XsdDecimal(newSecs)));
        }

        if (lt == XdmTypeCode.Duration && rt == XdmTypeCode.Duration)
        {
            XsdDuration ld = left.AsDuration();
            XsdDuration rd = right.AsDuration();
            return XdmAtomicValue.Duration(new XsdDuration(
                ld.Months - rd.Months,
                new XsdDecimal(ld.Seconds.Value - rd.Seconds.Value)));
        }

        throw new XPathDynamicException(
            XPathErrors.XPTY0004,
            "Cannot subtract duration subtypes of different kinds.",
            location);
    }

    private static XdmAtomicValue MultiplyDuration(XdmAtomicValue duration, XdmAtomicValue number, SourceSpan location)
    {
        XdmTypeCode dt = duration.TypeCode;

        // Promote number to double for the multiplication factor
        double factor = ToDouble(number, location);

        RequireScalableDuration(dt, location);

        // F&O §10.5.3, §10.5.9: NaN is FOCA0005
        if (double.IsNaN(factor))
        {
            throw new XPathDynamicException(XPathErrors.FOCA0005, "Duration multiplication by NaN.", location);
        }

        XsdDuration dur = duration.AsDuration();

        if (dt == XdmTypeCode.YearMonthDuration)
        {
            // F&O §10.5.3: scale months, round
            return XdmAtomicValue.YearMonthDuration(new XsdDuration(ScaleMonths(dur.Months * factor, location), new XsdDecimal(0m)));
        }

        // F&O §10.5.9: scale seconds
        return XdmAtomicValue.DayTimeDuration(new XsdDuration(0, new XsdDecimal(MultiplySeconds(dur.Seconds.Value, factor, location))));
    }

    // The number of months a scaled duration has, rounded half toward positive infinity (fn:round). F&O §10.5.3: a result outside
    // the range of the duration (and an infinite or NaN product) is FODT0002.
    private static int ScaleMonths(double months, SourceSpan location)
    {
        double rounded = Math.Floor(months + 0.5);
        if (double.IsNaN(rounded) || Math.Abs(rounded) > int.MaxValue)
        {
            throw new XPathDynamicException(XPathErrors.FODT0002, "The duration is out of range.", location);
        }

        return (int)rounded;
    }

    // Seconds times a double. The factor is converted to decimal, which holds about 7.9E28, so a larger one (or an infinite one)
    // is out of range for any non-zero duration (FODT0002); zero seconds stay zero.
    private static decimal MultiplySeconds(decimal seconds, double factor, SourceSpan location)
    {
        if (seconds == 0m && !double.IsInfinity(factor))
        {
            return 0m;
        }

        if (double.IsInfinity(factor) || Math.Abs(factor) >= DecimalLimit)
        {
            throw new XPathDynamicException(XPathErrors.FODT0002, "The duration is out of range.", location);
        }

        try
        {
            return seconds * (decimal)factor;
        }
        catch (OverflowException)
        {
            throw new XPathDynamicException(XPathErrors.FODT0002, "The duration is out of range.", location);
        }
    }

    // Seconds divided by a non-zero double. A divisor beyond the decimal range (or infinite) gives zero; one so small that it
    // converts to zero in decimal, or a quotient beyond the decimal range, is out of range (FODT0002).
    private static decimal DivideSeconds(decimal seconds, double divisor, SourceSpan location)
    {
        if (seconds == 0m || double.IsInfinity(divisor) || Math.Abs(divisor) >= DecimalLimit)
        {
            return 0m;
        }

        decimal d = (decimal)divisor;
        if (d == 0m)
        {
            throw new XPathDynamicException(XPathErrors.FODT0002, "The duration is out of range.", location);
        }

        try
        {
            return seconds / d;
        }
        catch (OverflowException)
        {
            throw new XPathDynamicException(XPathErrors.FODT0002, "The duration is out of range.", location);
        }
    }

    // The largest magnitude a double converts to decimal without overflow (decimal.MaxValue is about 7.9E28).
    private const double DecimalLimit = 7.9e28;

    private static XdmAtomicValue DivideDurationByNumber(XdmAtomicValue duration, XdmAtomicValue number, SourceSpan location)
    {
        XdmTypeCode dt = duration.TypeCode;
        double divisor = ToDouble(number, location);

        RequireScalableDuration(dt, location);

        // F&O §10.5.4, §10.5.10: NaN is FOCA0005; a zero divisor (either sign) is FODT0002
        if (double.IsNaN(divisor))
        {
            throw new XPathDynamicException(XPathErrors.FOCA0005, "Division of duration by NaN.", location);
        }

        if (divisor == 0.0)
        {
            throw new XPathDynamicException(XPathErrors.FODT0002, "Division of duration by zero.", location);
        }

        XsdDuration dur = duration.AsDuration();

        if (dt == XdmTypeCode.YearMonthDuration)
        {
            return XdmAtomicValue.YearMonthDuration(new XsdDuration(ScaleMonths(dur.Months / divisor, location), new XsdDecimal(0m)));
        }

        return XdmAtomicValue.DayTimeDuration(new XsdDuration(0, new XsdDecimal(DivideSeconds(dur.Seconds.Value, divisor, location))));
    }

    // F&O §10.5: only xs:yearMonthDuration and xs:dayTimeDuration are multiplied or divided by a number; a plain xs:duration is a
    // type error (XPTY0004).
    private static void RequireScalableDuration(XdmTypeCode type, SourceSpan location)
    {
        if (type != XdmTypeCode.YearMonthDuration && type != XdmTypeCode.DayTimeDuration)
        {
            throw new XPathDynamicException(
                XPathErrors.XPTY0004,
                "xs:duration cannot be multiplied or divided by a number; use xs:yearMonthDuration or xs:dayTimeDuration.",
                location);
        }
    }

    private static XdmAtomicValue DivideDurationByDuration(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location)
    {
        XdmTypeCode lt = left.TypeCode;
        XdmTypeCode rt = right.TypeCode;

        if (lt == XdmTypeCode.YearMonthDuration && rt == XdmTypeCode.YearMonthDuration)
        {
            int rm = right.AsDuration().Months;
            if (rm == 0)
            {
                throw new XPathDynamicException(XPathErrors.FOAR0001, "Division of duration by zero duration.", location);
            }
            return XdmAtomicValue.Decimal((decimal)left.AsDuration().Months / (decimal)rm);
        }

        if (lt == XdmTypeCode.DayTimeDuration && rt == XdmTypeCode.DayTimeDuration)
        {
            decimal rs = right.AsDuration().Seconds.Value;
            if (rs == 0m)
            {
                throw new XPathDynamicException(XPathErrors.FOAR0001, "Division of duration by zero duration.", location);
            }
            try
            {
                return XdmAtomicValue.Decimal(left.AsDuration().Seconds.Value / rs);
            }
            catch (OverflowException)
            {
                // F&O §10.5.5: the quotient is beyond the range of xs:decimal
                throw new XPathDynamicException(XPathErrors.FOAR0002, "The quotient of the durations is out of range.", location);
            }
        }

        throw new XPathDynamicException(
            XPathErrors.XPTY0004,
            "Duration div duration is only defined for matching subtypes.",
            location);
    }

    // ── dateTime / date / time + duration ────────────────────────────────────

    // F&O Appendix E (Adding durations to dateTimes): the months of the duration are added first, with the day
    // clamped to the end of the new month; then the seconds are added to the time of day and whole days carry
    // into the date. xs:time keeps only the time of day (the days wrap).
    private static XdmAtomicValue AddDateTimeDuration(XdmAtomicValue dateTime, XdmAtomicValue duration, SourceSpan location)
    {
        XsdDateTime dt = dateTime.AsDateTime();
        XsdDuration dur = duration.AsDuration();
        if (dt.Kind is not (XsdDateTimeKind.DateTime or XsdDateTimeKind.Date or XsdDateTimeKind.Time))
        {
            throw new XPathDynamicException(
                XPathErrors.XPTY0004,
                "A duration can only be added to xs:dateTime, xs:date or xs:time.",
                location);
        }

        // F&O §10.7.6 to §10.7.8: an xs:time takes an xs:dayTimeDuration only; a year-month duration has no meaning for it
        if (dt.Kind == XsdDateTimeKind.Time && duration.TypeCode != XdmTypeCode.DayTimeDuration)
        {
            throw new XPathDynamicException(
                XPathErrors.XPTY0004,
                "Only an xs:dayTimeDuration can be added to or subtracted from an xs:time.",
                location);
        }

        bool hasDate = dt.Kind != XsdDateTimeKind.Time;
        long year = dt.Year;
        int month = dt.Month;
        int day = dt.Day;

        if (hasDate)
        {
            // XSD years have no year zero: -1 is 1 BC, which is year 0 in astronomical numbering.
            long astronomical = year < 0 ? year + 1 : year;
            if (dur.Months != 0)
            {
                long total = (astronomical * 12) + (month - 1) + dur.Months;
                astronomical = FloorDiv(total, 12);
                month = (int)(total - (astronomical * 12)) + 1;
                day = Math.Min(day, DaysInMonth(astronomical, month));
            }

            // Seconds: add to the time of day, then carry whole days into the date.
            decimal seconds = (dt.Hour * 3600m) + (dt.Minute * 60m) + dt.Second.Value + dur.Seconds.Value;
            if (dt.Kind == XsdDateTimeKind.Date)
            {
                // An xs:date is the dateTime at 00:00:00.
                seconds = dur.Seconds.Value;
            }

            decimal wholeDays = Math.Floor(seconds / 86400m);
            if (wholeDays != 0m)
            {
                long ordinal = CivilToDays(astronomical, month, day) + (long)wholeDays;
                DaysToCivil(ordinal, out astronomical, out month, out day);
            }

            year = astronomical <= 0 ? astronomical - 1 : astronomical;
            return Rebuild(dt, year, month, day, seconds - (wholeDays * 86400m));
        }

        decimal timeSeconds = (dt.Hour * 3600m) + (dt.Minute * 60m) + dt.Second.Value + dur.Seconds.Value;
        decimal days = Math.Floor(timeSeconds / 86400m);
        return Rebuild(dt, year, month, day, timeSeconds - (days * 86400m));
    }

    private static XdmAtomicValue Rebuild(XsdDateTime original, long year, int month, int day, decimal secondsOfDay)
    {
        int hour = (int)Math.Floor(secondsOfDay / 3600m);
        secondsOfDay -= hour * 3600m;
        int minute = (int)Math.Floor(secondsOfDay / 60m);
        secondsOfDay -= minute * 60m;

        // An xs:date has no time of day; keep the original (zero) time fields.
        if (original.Kind == XsdDateTimeKind.Date)
        {
            hour = original.Hour;
            minute = original.Minute;
            secondsOfDay = original.Second.Value;
        }

        XsdDateTime result = new XsdDateTime(
            original.Kind,
            year,
            month,
            day,
            hour,
            minute,
            new XsdDecimal(secondsOfDay),
            original.TimezoneMinutes);
        return XdmAtomicValue.DateTimeValue(result);
    }

    private static long FloorDiv(long a, long b)
    {
        long q = a / b;
        return (a % b != 0 && ((a < 0) != (b < 0))) ? q - 1 : q;
    }

    // Days since 1970-01-01 for a proleptic Gregorian date in astronomical year numbering.
    internal static long CivilToDays(long year, int month, int day)
    {
        long y = month <= 2 ? year - 1 : year;
        long era = FloorDiv(y, 400);
        long yoe = y - (era * 400);
        long doy = (((153 * (month + (month > 2 ? -3 : 9))) + 2) / 5) + day - 1;
        long doe = (yoe * 365) + (yoe / 4) - (yoe / 100) + doy;
        return (era * 146097) + doe - 719468;
    }

    private static void DaysToCivil(long days, out long year, out int month, out int day)
    {
        long z = days + 719468;
        long era = FloorDiv(z, 146097);
        long doe = z - (era * 146097);
        long yoe = (doe - (doe / 1460) + (doe / 36524) - (doe / 146096)) / 365;
        long y = yoe + (era * 400);
        long doy = doe - ((365 * yoe) + (yoe / 4) - (yoe / 100));
        long mp = ((5 * doy) + 2) / 153;
        day = (int)(doy - (((153 * mp) + 2) / 5) + 1);
        month = (int)(mp < 10 ? mp + 3 : mp - 9);
        year = month <= 2 ? y + 1 : y;
    }

    // F&O §10.7.4: dateTime - dateTime → xs:dayTimeDuration (difference in seconds)
    private static XdmAtomicValue SubtractDateTimes(XdmAtomicValue left, XdmAtomicValue right, SourceSpan location, int implicitTimezoneMinutes)
    {
        if (left.TypeCode != right.TypeCode)
        {
            throw new XPathDynamicException(
                XPathErrors.XPTY0004,
                "Cannot subtract date/times of different types.",
                location);
        }

        XsdDateTime l = left.AsDateTime();
        XsdDateTime r = right.AsDateTime();

        // F&O §10.7.4: each operand is taken at its own timezone, or at the implicit timezone when it has none; the difference
        // is then that of the two instants (xs:time values are taken on the same reference day, so the days do not wrap).
        decimal diffSecs = DateTimeToUtcSeconds(l, implicitTimezoneMinutes) - DateTimeToUtcSeconds(r, implicitTimezoneMinutes);

        // The result has to fit in a xs:dayTimeDuration; one of more days than a long holds does not (FODT0001).
        if (Math.Abs(diffSecs) / 86400m > long.MaxValue)
        {
            throw new XPathDynamicException(XPathErrors.FODT0001, "The difference is out of the range of xs:dayTimeDuration.", location);
        }

        return XdmAtomicValue.DayTimeDuration(new XsdDuration(0, new XsdDecimal(diffSecs)));
    }

    // Seconds from year 1 (proleptic Gregorian, no year zero shift needed for a difference) to the instant, in UTC.
    private static decimal DateTimeToUtcSeconds(XsdDateTime dt, int implicitTimezoneMinutes)
    {
        int dayOfYear = DayOfYear(dt.Year, dt.Month == 0 ? 1 : dt.Month, dt.Day == 0 ? 1 : dt.Day);
        decimal days = TotalDaysFromEpoch(dt.Year) + (decimal)(dayOfYear - 1);
        int offsetMinutes = dt.TimezoneMinutes ?? implicitTimezoneMinutes;
        return (days * 86400m)
            + ((decimal)dt.Hour * 3600m)
            + ((decimal)dt.Minute * 60m)
            + dt.Second.Value
            - ((decimal)offsetMinutes * 60m);
    }

    // Days before the first of January of the year, in the proleptic Gregorian calendar (decimal: the years go beyond what a long
    // holds when multiplied out in days).
    private static decimal TotalDaysFromEpoch(long year)
    {
        decimal y = year - 1;
        return (365m * y) + Math.Floor(y / 4m) - Math.Floor(y / 100m) + Math.Floor(y / 400m);
    }

    private static XdmAtomicValue NegateDuration(XdmAtomicValue value, SourceSpan location)
    {
        XsdDuration dur = value.AsDuration();
        XsdDuration negated = new XsdDuration(-dur.Months, new XsdDecimal(-dur.Seconds.Value));

        switch (value.TypeCode)
        {
            case XdmTypeCode.DayTimeDuration:
                return XdmAtomicValue.DayTimeDuration(negated);
            case XdmTypeCode.YearMonthDuration:
                return XdmAtomicValue.YearMonthDuration(negated);
            default:
                return XdmAtomicValue.Duration(negated);
        }
    }

    // ── Calendar helpers ──────────────────────────────────────────────────────

    private static int DaysInMonth(long year, int month)
    {
        if (month == 2)
        {
            return IsLeapYear(year) ? 29 : 28;
        }

        int[] days = { 0, 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
        return days[month];
    }

    private static bool IsLeapYear(long year)
    {
        return (year % 4 == 0 && year % 100 != 0) || (year % 400 == 0);
    }

    private static int DayOfYear(long year, int month, int day)
    {
        int[] cumDays = { 0, 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334 };
        int doy = cumDays[month] + day;
        if (month > 2 && IsLeapYear(year))
        {
            doy++;
        }
        return doy;
    }

    private static void NormalizeYearDay(ref long year, ref int dayOfYear)
    {
        while (dayOfYear < 1)
        {
            year--;
            dayOfYear += IsLeapYear(year) ? 366 : 365;
        }

        while (true)
        {
            int daysInYear = IsLeapYear(year) ? 366 : 365;
            if (dayOfYear <= daysInYear)
            {
                break;
            }
            dayOfYear -= daysInYear;
            year++;
        }
    }

    private static void MonthDay(long year, int dayOfYear, out int month, out int day)
    {
        int[] cumDays = IsLeapYear(year)
            ? new[] { 0, 31, 60, 91, 121, 152, 182, 213, 244, 274, 305, 335, 366 }
            : new[] { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334, 365 };

        month = 1;
        while (month < 12 && dayOfYear > cumDays[month])
        {
            month++;
        }

        day = dayOfYear - cumDays[month - 1];
    }

    // ── Coerce helpers ────────────────────────────────────────────────────────

    /// <summary>
    /// F&amp;O §6.2.1: xs:untypedAtomic in an arithmetic context is cast to xs:double.
    /// </summary>
    private static XdmAtomicValue CoerceUntypedAtomic(XdmAtomicValue value, SourceSpan location)
    {
        if (value.TypeCode == XdmTypeCode.UntypedAtomic)
        {
            return CastTable.Cast(value, XdmTypeCode.Double, location);
        }
        return value;
    }

    private static double ToDouble(XdmAtomicValue value, SourceSpan location)
    {
        value = CoerceUntypedAtomic(value, location);
        XdmAtomicValue promoted = NumericPromotion.PromoteNumeric(value, XdmTypeCode.Double, location);
        return promoted.AsDouble();
    }

    // ── Type predicates ───────────────────────────────────────────────────────

    private static bool IsDurationType(XdmTypeCode tc)
    {
        return tc == XdmTypeCode.Duration
            || tc == XdmTypeCode.DayTimeDuration
            || tc == XdmTypeCode.YearMonthDuration;
    }

    private static bool IsDateTimeType(XdmTypeCode tc)
    {
        return tc == XdmTypeCode.DateTime
            || tc == XdmTypeCode.Date
            || tc == XdmTypeCode.Time
            || tc == XdmTypeCode.GYearMonth
            || tc == XdmTypeCode.GYear
            || tc == XdmTypeCode.GMonthDay
            || tc == XdmTypeCode.GDay
            || tc == XdmTypeCode.GMonth;
    }
}
