// XPath 2.0 §2.1.1 / §3.1.5 / §3.4 / §3.5.2 — the conversions that apply when XPath 1.0 compatibility mode is true.

using System.Collections.Generic;
using XTransform.Xdm;
using XTransform.Xdm.Iterators;
using XTransform.XPath.Functions;
using XTransform.XPath.Operators;

namespace XTransform.XPath.ExpressionNodes;

/// <summary>What a compatibility-mode wrapper does to the value of its operand.</summary>
internal enum CompatConversion
{
    /// <summary>The first item only (a single-item parameter, <c>V[1]</c>).</summary>
    FirstItem,

    /// <summary><c>fn:string(V[1])</c>, for a parameter of type <c>xs:string</c> or <c>xs:string?</c>.</summary>
    String,

    /// <summary><c>fn:number(V[1])</c>, for a parameter of type <c>xs:double</c> or <c>xs:double?</c>.</summary>
    Double,

    /// <summary>An arithmetic operand: atomized, empty gives NaN, first item, then converted to <c>xs:double</c> (XPath 2.0 §3.4).</summary>
    ArithmeticOperand,
}

/// <summary>
/// Wraps an operand or an argument so that it follows the XPath 1.0 compatibility rules; the compiler adds it only in
/// backwards-compatible code, so no other code pays for it.
/// </summary>
internal sealed class CompatConversionNode : ExpressionNode
{
    private static readonly SequenceType s_double = new SequenceType(ItemType.Atomic(XdmTypeCode.Double), Occurrence.ExactlyOne);
    private static readonly SequenceType s_string = new SequenceType(ItemType.Atomic(XdmTypeCode.String), Occurrence.ExactlyOne);

    private readonly CompatConversion _conversion;

    /// <summary>Initializes a wrapper that applies <paramref name="conversion"/> to the value of <paramref name="operand"/>.</summary>
    internal CompatConversionNode(CompatConversion conversion, ExpressionNode operand)
        : base(operand.Location, StaticTypeOf(conversion, operand), operand.Dependencies)
    {
        _conversion = conversion;
        Operand = operand;
    }

    /// <summary>Gets the wrapped expression.</summary>
    internal ExpressionNode Operand { get; }

    /// <inheritdoc/>
    public override IXdmIterator Iterate(DynamicContext context)
    {
        IXdmIterator source = Operand.Iterate(context);
        switch (_conversion)
        {
            case CompatConversion.FirstItem:
            {
                XdmItem? first = source.Next();
                return first is null ? EmptyIterator.Instance : new SingleItemIterator(first);
            }

            case CompatConversion.String:
            {
                XdmItem? first = source.Next();
                return new SingleItemIterator(XdmAtomicValue.String(first is null ? string.Empty : first.GetStringValue()));
            }

            case CompatConversion.Double:
            {
                XdmAtomicValue? atom = FirstAtom(source);
                return new SingleItemIterator(atom is null ? XdmAtomicValue.Double(double.NaN) : NumericFunctions.NumberValue(atom));
            }

            default:
            {
                XdmAtomicValue? atom = FirstAtom(source);
                return new SingleItemIterator(atom is null ? XdmAtomicValue.Double(double.NaN) : ArithmeticOperand(atom));
            }
        }
    }

    // XPath 2.0 §3.4: a boolean, string, decimal (and integer), float or untypedAtomic operand becomes an xs:double; a date, time or
    // duration is left for the operator.
    private static XdmAtomicValue ArithmeticOperand(XdmAtomicValue value) =>
        value.TypeCode == XdmTypeCode.Double || IsOtherType(value.TypeCode) ? value : NumericFunctions.NumberValue(value);

    private static bool IsOtherType(XdmTypeCode code) =>
        CastTable.IsSubtypeOf(code, XdmTypeCode.Date) ||
        CastTable.IsSubtypeOf(code, XdmTypeCode.DateTime) ||
        CastTable.IsSubtypeOf(code, XdmTypeCode.Time) ||
        CastTable.IsSubtypeOf(code, XdmTypeCode.Duration);

    private static XdmAtomicValue? FirstAtom(IXdmIterator source) => Atomization.Atomize(source).Next() as XdmAtomicValue;

    private static SequenceType StaticTypeOf(CompatConversion conversion, ExpressionNode operand) => conversion switch
    {
        CompatConversion.String => s_string,
        CompatConversion.Double or CompatConversion.ArithmeticOperand => s_double,
        _ => new SequenceType(operand.StaticType.ItemType, Occurrence.ZeroOrOne),
    };

    /// <inheritdoc/>
    public override string ToDebugString()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("Compat(").Append(_conversion).AppendLine(")");
        AppendIndented(sb, Operand.ToDebugString(), 1);
        return sb.ToString().TrimEnd();
    }
}

/// <summary>General comparison in compatibility mode (XPath 2.0 §3.5.2).</summary>
internal static class CompatComparison
{
    /// <summary>Compares two operand sequences with the XPath 1.0 rules.</summary>
    public static bool Evaluate(GeneralComparisonOp op, IXdmIterator left, IXdmIterator right, SourceSpan location, XdmCollation? collation = null)
    {
        List<XdmItem> leftItems = Drain(left);
        List<XdmItem> rightItems = Drain(right);
        bool equality = op is GeneralComparisonOp.Equals or GeneralComparisonOp.NotEquals;

        // Rule 1: a single xs:boolean operand makes the comparison one between booleans.
        bool leftBoolean = leftItems.Count == 1 && leftItems[0] is XdmAtomicValue { TypeCode: XdmTypeCode.Boolean };
        bool rightBoolean = rightItems.Count == 1 && rightItems[0] is XdmAtomicValue { TypeCode: XdmTypeCode.Boolean };
        if (leftBoolean || rightBoolean)
        {
            XdmAtomicValue l = leftBoolean ? (XdmAtomicValue)leftItems[0] : XdmAtomicValue.Boolean(BooleanFunctions.EffectiveBooleanValue(XdmSequence.Of(leftItems.ToArray())));
            XdmAtomicValue r = rightBoolean ? (XdmAtomicValue)rightItems[0] : XdmAtomicValue.Boolean(BooleanFunctions.EffectiveBooleanValue(XdmSequence.Of(rightItems.ToArray())));
            if (!equality)
            {
                l = NumericFunctions.NumberValue(l);
                r = NumericFunctions.NumberValue(r);
            }

            return GeneralComparison.EvaluatePair(op, l, r, location, collation);
        }

        List<XdmAtomicValue> leftAtoms = Atomize(leftItems);
        List<XdmAtomicValue> rightAtoms = Atomize(rightItems);

        foreach (XdmAtomicValue lv in leftAtoms)
        {
            foreach (XdmAtomicValue rv in rightAtoms)
            {
                XdmAtomicValue a = lv;
                XdmAtomicValue b = rv;
                if (!equality || NumericPromotion.IsNumeric(a.TypeCode) || NumericPromotion.IsNumeric(b.TypeCode))
                {
                    // Rule 3 (ordering) and rule 4.1 (a numeric operand): both become xs:double with fn:number.
                    a = NumericFunctions.NumberValue(a);
                    b = NumericFunctions.NumberValue(b);
                }
                else if (a.TypeCode == XdmTypeCode.UntypedAtomic && b.TypeCode == XdmTypeCode.UntypedAtomic)
                {
                    a = XdmAtomicValue.String(a.GetStringValue());
                    b = XdmAtomicValue.String(b.GetStringValue());
                }
                else if (a.TypeCode == XdmTypeCode.UntypedAtomic)
                {
                    if (!CastTable.TryCast(a, b.TypeCode, out XdmAtomicValue? cast))
                    {
                        continue;
                    }

                    a = cast!;
                }
                else if (b.TypeCode == XdmTypeCode.UntypedAtomic)
                {
                    if (!CastTable.TryCast(b, a.TypeCode, out XdmAtomicValue? cast))
                    {
                        continue;
                    }

                    b = cast!;
                }

                if (GeneralComparison.EvaluatePair(op, a, b, location, collation))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static List<XdmItem> Drain(IXdmIterator source)
    {
        List<XdmItem> items = new List<XdmItem>();
        XdmItem? item;
        while ((item = source.Next()) is not null)
        {
            items.Add(item);
        }

        return items;
    }

    private static List<XdmAtomicValue> Atomize(List<XdmItem> items)
    {
        List<XdmAtomicValue> atoms = new List<XdmAtomicValue>(items.Count);
        foreach (XdmItem item in items)
        {
            XdmAtomicValue? single = item as XdmAtomicValue;
            if (single is not null)
            {
                atoms.Add(single);
                continue;
            }

            IXdmIterator typed = Atomization.Atomize(new SingleItemIterator(item));
            XdmItem? next;
            while ((next = typed.Next()) is not null)
            {
                atoms.Add((XdmAtomicValue)next);
            }
        }

        return atoms;
    }
}

/// <summary>
/// A call that could not be resolved in backwards-compatible code: it is a dynamic error, raised only if the call is evaluated
/// (XSLT 2.0 §3.8), where other code reports it when the stylesheet is compiled.
/// </summary>
internal sealed class DeferredErrorNode : ExpressionNode
{
    private static readonly SequenceType s_any = new SequenceType(ItemType.AnyItem, Occurrence.ZeroOrMore);

    private readonly QName _code;
    private readonly string _message;

    /// <summary>Initializes a node that raises <paramref name="code"/> when it is evaluated.</summary>
    internal DeferredErrorNode(SourceSpan location, QName code, string message)
        : base(location, s_any, ExpressionDependencies.None)
    {
        _code = code;
        _message = message;
    }

    /// <inheritdoc/>
    public override IXdmIterator Iterate(DynamicContext context) => throw new XPathDynamicException(_code, _message, Location);
}
