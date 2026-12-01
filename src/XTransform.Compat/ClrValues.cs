using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.XPath;
using XTransform.Xdm;

namespace XTransform.Compat;

/// <summary>Converts between CLR values (as XSLT 1.0 extension code sees them) and XDM sequences.</summary>
internal static class ClrValues
{
    /// <summary>The XDM value of a CLR object: string, boolean, every other number as <c>xs:double</c>, navigators and node-sets as nodes.</summary>
    public static XdmSequence ToXdm(object? value)
    {
        switch (value)
        {
            case null:
                return XdmSequence.Empty;
            case XdmSequence sequence:
                return sequence;
            case XdmItem item:
                return XdmSequence.Of(item);
            case string text:
                return XdmSequence.Of(XdmAtomicValue.String(text));
            case bool flag:
                return XdmSequence.Of(XdmAtomicValue.Boolean(flag));
            case sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal:
                return XdmSequence.Of(XdmAtomicValue.Double(Convert.ToDouble(value, CultureInfo.InvariantCulture)));
            case XPathNavigator navigator:
                return XdmSequence.Of(NodeBridge.FromNavigator(navigator));
            case IXPathNavigable navigable:
                return XdmSequence.Of(NodeBridge.FromNavigator(navigable.CreateNavigator()!));
            case XPathNodeIterator iterator:
            {
                List<XdmItem> items = new List<XdmItem>();
                XPathNodeIterator copy = iterator.Clone();
                while (copy.MoveNext())
                {
                    items.Add(NodeBridge.FromNavigator(copy.Current!));
                }

                return XdmSequence.From(items);
            }

            case IEnumerable<XPathNavigator> navigators:
            {
                List<XdmItem> items = new List<XdmItem>();
                foreach (XPathNavigator navigator in navigators)
                {
                    items.Add(NodeBridge.FromNavigator(navigator));
                }

                return XdmSequence.From(items);
            }

            default:
                return XdmSequence.Of(XdmAtomicValue.String(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty));
        }
    }

    /// <summary>The kind of an XPath 1.0 value a sequence stands for.</summary>
    public enum Kind
    {
        NodeSet,
        Boolean,
        Number,
        String,
    }

    /// <summary>The XPath 1.0 type of a value: a sequence of nodes (or none) is a node-set; one atomic value is its own type.</summary>
    public static Kind KindOf(XdmSequence sequence)
    {
        if (sequence.Count == 1 && sequence[0] is XdmAtomicValue atomic)
        {
            if (atomic.TypeCode == XdmTypeCode.Boolean)
            {
                return Kind.Boolean;
            }

            if (IsNumeric(atomic.TypeCode))
            {
                return Kind.Number;
            }

            return Kind.String;
        }

        if (sequence.Count > 1 && sequence[0] is XdmAtomicValue)
        {
            return Kind.String;
        }

        return Kind.NodeSet;
    }

    private static bool IsNumeric(XdmTypeCode code) => code >= XdmTypeCode.Decimal && code <= XdmTypeCode.Float;

    /// <summary>The CLR value of a sequence for a parameter of the given type, by the XPath 1.0 conversions.</summary>
    public static object? FromXdm(XdmSequence sequence, Type target)
    {
        Type type = Nullable.GetUnderlyingType(target) ?? target;
        if (type == typeof(string))
        {
            return StringOf(sequence);
        }

        if (type == typeof(bool))
        {
            return BooleanOf(sequence);
        }

        if (type == typeof(double))
        {
            return NumberOf(sequence);
        }

        if (type == typeof(float) || type == typeof(decimal) || type == typeof(int) || type == typeof(long) || type == typeof(short)
            || type == typeof(byte) || type == typeof(sbyte) || type == typeof(uint) || type == typeof(ulong) || type == typeof(ushort))
        {
            return Convert.ChangeType(NumberOf(sequence), type, CultureInfo.InvariantCulture);
        }

        if (type == typeof(XPathNodeIterator))
        {
            return NodeBridge.ToIterator(sequence);
        }

        if (type == typeof(XPathNavigator))
        {
            XPathNodeIterator iterator = NodeBridge.ToIterator(sequence);
            return iterator.MoveNext() ? iterator.Current : null;
        }

        if (type == typeof(XPathNavigator[]))
        {
            List<XPathNavigator> all = new List<XPathNavigator>();
            XPathNodeIterator iterator = NodeBridge.ToIterator(sequence);
            while (iterator.MoveNext())
            {
                all.Add(iterator.Current!);
            }

            return all.ToArray();
        }

        if (type == typeof(object))
        {
            return Natural(sequence);
        }

        throw new InvalidCastException($"An extension method parameter of type '{target}' is not supported");
    }

    private static object Natural(XdmSequence sequence)
    {
        switch (KindOf(sequence))
        {
            case Kind.Boolean:
                return BooleanOf(sequence);
            case Kind.Number:
                return NumberOf(sequence);
            case Kind.String:
                return StringOf(sequence);
            default:
                return NodeBridge.ToIterator(sequence);
        }
    }

    /// <summary>XPath 1.0 <c>string()</c>: the string value of the first item, or the empty string.</summary>
    public static string StringOf(XdmSequence sequence) => sequence.FirstOrNull()?.GetStringValue() ?? string.Empty;

    /// <summary>XPath 1.0 <c>boolean()</c>.</summary>
    public static bool BooleanOf(XdmSequence sequence)
    {
        if (sequence.IsEmpty)
        {
            return false;
        }

        XdmItem first = sequence[0];
        if (first is XdmNode)
        {
            return true;
        }

        XdmAtomicValue atomic = (XdmAtomicValue)first;
        if (atomic.TypeCode == XdmTypeCode.Boolean)
        {
            return atomic.AsBoolean();
        }

        if (IsNumeric(atomic.TypeCode))
        {
            double number = ParseNumber(atomic.GetStringValue());
            return number != 0 && !double.IsNaN(number);
        }

        return atomic.GetStringValue().Length > 0;
    }

    /// <summary>XPath 1.0 <c>number()</c>.</summary>
    public static double NumberOf(XdmSequence sequence)
    {
        XdmItem? first = sequence.FirstOrNull();
        if (first is XdmAtomicValue { TypeCode: XdmTypeCode.Boolean } flag)
        {
            return flag.AsBoolean() ? 1 : 0;
        }

        return first is null ? double.NaN : ParseNumber(first.GetStringValue());
    }

    private static double ParseNumber(string text)
    {
        string trimmed = text.Trim();
        switch (trimmed)
        {
            case "INF":
                return double.PositiveInfinity;
            case "-INF":
                return double.NegativeInfinity;
        }

        return double.TryParse(trimmed, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out double result)
            ? result
            : double.NaN;
    }
}
