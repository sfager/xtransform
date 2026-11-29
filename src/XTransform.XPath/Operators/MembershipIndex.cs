// XPath 2.0 §3.5.2 — general comparison "=" against a long sequence held in a variable, answered from a hash set instead of
// comparing every pair.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using XTransform.Xdm;

namespace XTransform.XPath.Operators;

/// <summary>
/// A set of the values of a sequence, for answering <c>$value = $sequence</c> in constant time. It is built once per sequence object (the
/// value of a variable does not change) and only for sequences of integers or of strings, the cases where equality is a plain
/// hash lookup; anything else is left to the general algorithm.
/// </summary>
internal sealed class MembershipIndex
{
    // Below this size the pairwise comparison is as cheap as building a set.
    internal const int MinimumSize = 8;

    private static readonly ConditionalWeakTable<XdmSequence, MembershipIndex> s_cache = new ConditionalWeakTable<XdmSequence, MembershipIndex>();

    private readonly HashSet<long>? _integers;
    private readonly HashSet<string>? _texts;
    private readonly bool _hasLarge;

    private MembershipIndex(HashSet<long>? integers, HashSet<string>? texts, bool hasLarge = false)
    {
        _integers = integers;
        _texts = texts;
        _hasLarge = hasLarge;
    }

    /// <summary>The index for <paramref name="sequence"/>, or null when its items are not all integers or all strings.</summary>
    public static MembershipIndex? For(XdmSequence sequence)
    {
        if (!s_cache.TryGetValue(sequence, out MembershipIndex? index))
        {
            index = Build(sequence);
            s_cache.Add(sequence, index ?? s_none);
        }

        return ReferenceEquals(index, s_none) ? null : index;
    }

    private static readonly MembershipIndex s_none = new MembershipIndex(null, null);

    /// <summary>
    /// Looks up <paramref name="probe"/>. Returns false when the index cannot answer for this value (its type would need a type error or
    /// another kind of comparison), in which case the caller uses the general algorithm.
    /// </summary>
    public bool TryContains(XdmAtomicValue probe, out bool found)
    {
        found = false;
        XdmTypeCode code = probe.TypeCode;
        if (_integers is not null)
        {
            if (NumericPromotion.IsIntegerFamily(code))
            {
                found = TryLong(probe.AsBigInteger(), out long value) && _integers.Contains(value);
                return true;
            }

            if (code == XdmTypeCode.Double || code == XdmTypeCode.Float || code == XdmTypeCode.Decimal)
            {
                // An integer and a double are compared as doubles, so integers beyond 2^53 may equal a double that is not their value: leave those to the general algorithm.
                double d = NumericPromotion.PromoteNumeric(probe, XdmTypeCode.Double, default).AsDouble();
                if (_hasLarge || d > 9007199254740992.0 || d < -9007199254740992.0)
                {
                    return false;
                }

                found = IsIntegral(d, out long value) && _integers.Contains(value);
                return true;
            }

            return false;
        }

        if (_texts is not null && (code == XdmTypeCode.UntypedAtomic || code == XdmTypeCode.AnyUri || CastTable.PrimitiveTypeOf(code) == XdmTypeCode.String))
        {
            found = _texts.Contains(probe.GetStringValue());
            return true;
        }

        return false;
    }

    private static MembershipIndex? Build(XdmSequence sequence)
    {
        int count = sequence.Count;
        HashSet<long>? integers = new HashSet<long>();
        bool hasLarge = false;
        HashSet<string>? texts = new HashSet<string>(System.StringComparer.Ordinal);
        for (int i = 0; i < count && (integers is not null || texts is not null); i++)
        {
            XdmItem item = sequence[i];
            XdmAtomicValue? atom = item as XdmAtomicValue;
            if (integers is not null)
            {
                if (atom is not null && NumericPromotion.IsIntegerFamily(atom.TypeCode) && TryLong(atom.AsBigInteger(), out long value))
                {
                    integers.Add(value);
                    hasLarge |= value > 9007199254740992L || value < -9007199254740992L;
                }
                else
                {
                    integers = null;
                }
            }

            if (texts is not null)
            {
                if (item.IsNode || (atom is not null && (atom.TypeCode == XdmTypeCode.UntypedAtomic || atom.TypeCode == XdmTypeCode.AnyUri
                    || CastTable.PrimitiveTypeOf(atom.TypeCode) == XdmTypeCode.String)))
                {
                    texts.Add(item.GetStringValue());
                }
                else
                {
                    texts = null;
                }
            }
        }

        return integers is null && texts is null ? null : new MembershipIndex(integers, texts, hasLarge);
    }

    private static bool TryLong(BigInteger value, out long result)
    {
        if (value >= long.MinValue && value <= long.MaxValue)
        {
            result = (long)value;
            return true;
        }

        result = 0;
        return false;
    }

    private static bool IsIntegral(double d, out long value)
    {
        if (!double.IsNaN(d) && !double.IsInfinity(d) && d == System.Math.Floor(d) && d >= -9.2e18 && d <= 9.2e18)
        {
            value = (long)d;
            return true;
        }

        value = 0;
        return false;
    }
}
