// XSLT 2.0 §14 — xsl:for-each-group: group-by, group-adjacent, group-starting-with, group-ending-with.
//
// The population is the result of @select. Groups are formed in population order; the body runs once per group
// with the group's initial item as the context item, position() the number of the group and last() the number of
// groups. current-group() and current-grouping-key() read the state this instruction keeps on the run state.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using XTransform.Xdm;
using XTransform.XPath;
using XTransform.XPath.Ast;

namespace XTransform.Xslt.Instructions;

/// <summary>How the population of an <c>xsl:for-each-group</c> is divided into groups.</summary>
internal enum GroupingMethod
{
    /// <summary><c>group-by</c>: an item joins one group per distinct key.</summary>
    By,

    /// <summary><c>group-adjacent</c>: adjacent items with equal keys form a group.</summary>
    Adjacent,

    /// <summary><c>group-starting-with</c>: a node matching the pattern starts a new group.</summary>
    StartingWith,

    /// <summary><c>group-ending-with</c>: a node matching the pattern ends the group.</summary>
    EndingWith,
}

/// <summary>Compiled <c>xsl:for-each-group</c>.</summary>
internal sealed class ForEachGroupInstruction : XsltInstruction
{
    /// <summary>Initializes the instruction. <paramref name="key"/> is used by group-by / group-adjacent, <paramref name="pattern"/> by the others.</summary>
    public ForEachGroupInstruction(
        BoundExpression select,
        GroupingMethod method,
        BoundExpression? key,
        PatternAst? pattern,
        CompiledAvt? collation,
        IReadOnlyList<SortKey> sorts,
        XsltInstruction body,
        SourceSpan location)
        : base(location)
    {
        Select = select;
        Method = method;
        Key = key;
        Pattern = pattern;
        Collation = collation;
        Sorts = sorts;
        Body = body;
    }

    /// <summary>The population.</summary>
    public BoundExpression Select { get; }

    /// <summary>The grouping method.</summary>
    public GroupingMethod Method { get; }

    /// <summary>The key expression of group-by / group-adjacent.</summary>
    public BoundExpression? Key { get; }

    /// <summary>The pattern of group-starting-with / group-ending-with.</summary>
    public PatternAst? Pattern { get; }

    /// <summary>The <c>collation</c> AVT.</summary>
    public CompiledAvt? Collation { get; }

    /// <summary>The default collation URI in force for the instruction; empty for codepoint order.</summary>
    public string DefaultCollation { get; init; } = string.Empty;

    /// <summary>The <c>xsl:sort</c> keys that order the groups.</summary>
    public IReadOnlyList<SortKey> Sorts { get; }

    /// <summary>The body, run once per group.</summary>
    public XsltInstruction Body { get; }

    private sealed class Group
    {
        public readonly List<XdmItem> Items = new List<XdmItem>();
        public XdmAtomicValue? Key;
        public int LastItemIndex = -1;
    }

    /// <inheritdoc/>
    public override void Execute(DynamicContext context, IResultReceiver receiver, XsltRunState run)
    {
        List<XdmItem> population = new List<XdmItem>();
        IXdmIterator iter = Select.Iterate(context, run);
        XdmItem? item;
        while ((item = iter.Next()) is not null)
        {
            population.Add(item);
            if ((population.Count & 0xFF) == 0)
            {
                context.CheckCancellation();
            }
        }

        XdmCollation? collation = ResolveCollation(context, run);
        List<Group> groups = Form(population, context, run, collation);

        IReadOnlyList<XdmItem>? savedGroup = run.CurrentGroup;
        XdmAtomicValue? savedKey = run.CurrentGroupingKey;
        TemplateRule? savedRule = run.CurrentRule;
        run.CurrentRule = null; // no current template rule inside xsl:for-each-group (XSLT 2.0 §6.7)
        try
        {
            if (Sorts.Count > 0 && groups.Count > 0)
            {
                // The sort keys are computed once per group: the initial item is the context item, and the
                // group and its key are current (§14.3).
                List<XdmItem> initials = new List<XdmItem>(groups.Count);
                foreach (Group g in groups)
                {
                    initials.Add(g.Items[0]);
                }

                int[] order = ItemSorter.SortIndices(
                    initials,
                    Sorts,
                    context,
                    run,
                    i =>
                    {
                        run.CurrentGroup = groups[i].Items;
                        run.CurrentGroupingKey = groups[i].Key;
                    });

                List<Group> sorted = new List<Group>(groups.Count);
                for (int i = 0; i < order.Length; i++)
                {
                    sorted.Add(groups[order[i]]);
                }

                groups = sorted;
            }

            int size = groups.Count;
            for (int g = 0; g < size; g++)
            {
                context.CheckCancellation();
                Group group = groups[g];
                run.CurrentGroup = group.Items;
                run.CurrentGroupingKey = group.Key;
                DynamicContext child = context.WithCurrentItem(group.Items[0], position: g + 1, size: size);
                int marker = run.VariableScopeMarker;
                try
                {
                    Body.Execute(child, receiver, run);
                }
                finally
                {
                    run.RestoreVariablesTo(marker);
                }
            }
        }
        finally
        {
            run.CurrentGroup = savedGroup;
            run.CurrentGroupingKey = savedKey;
            run.CurrentRule = savedRule;
        }
    }

    // The collation of the grouping keys: the collation attribute, else the default collation (XSLT 2.0 §14.2); null for codepoint order.
    private XdmCollation? ResolveCollation(DynamicContext context, XsltRunState run)
    {
        string uri = Collation is null ? DefaultCollation : Collation.Stringify(context, run).Trim();
        if (uri.Length == 0)
        {
            return null;
        }

        if (!XdmCollation.TryGet(uri, out XdmCollation collation))
        {
            throw new XsltDynamicException(
                XsltErrors.XTDE1110,
                $"xsl:for-each-group: the collation '{uri}' is not supported",
                Location);
        }

        return collation.IsCodepoint ? null : collation;
    }

    // ── Forming the groups ───────────────────────────────────────────────────

    private List<Group> Form(List<XdmItem> population, DynamicContext context, XsltRunState run, XdmCollation? collation)
    {
        switch (Method)
        {
            case GroupingMethod.By:
                return FormBy(population, context, run, collation);
            case GroupingMethod.Adjacent:
                return FormAdjacent(population, context, run, collation);
            default:
                return FormByPattern(population, context);
        }
    }

    // group-by: an item joins one group for each distinct key; an item with no key joins none. Groups are kept
    // in order of first appearance and found through a hash of a normalised key (§14.3).
    private List<Group> FormBy(List<XdmItem> population, DynamicContext context, XsltRunState run, XdmCollation? collation)
    {
        List<Group> groups = new List<Group>();
        KeyTable byKey = new KeyTable(collation);
        int n = population.Count;
        for (int i = 0; i < n; i++)
        {
            context.CheckCancellation();
            DynamicContext focus = context.WithCurrentItem(population[i], position: i + 1, size: n);
            IXdmIterator keys = Atomization.Atomize(Key!.Iterate(focus, run));
            XdmItem? raw;
            while ((raw = keys.Next()) is not null)
            {
                XdmAtomicValue key = Normalise((XdmAtomicValue)raw);
                Group? group = byKey.Find(key);
                if (group is null)
                {
                    group = new Group { Key = key };
                    byKey.Add(key, group);
                    groups.Add(group);
                }

                // An item is never added twice to one group, however many of its keys are equal.
                if (group.LastItemIndex != i)
                {
                    group.Items.Add(population[i]);
                    group.LastItemIndex = i;
                }
            }
        }

        return groups;
    }

    // group-adjacent: each item has exactly one key; an item whose key equals its predecessor's joins its group.
    private List<Group> FormAdjacent(List<XdmItem> population, DynamicContext context, XsltRunState run, XdmCollation? collation)
    {
        List<Group> groups = new List<Group>();
        Group? current = null;
        int n = population.Count;
        for (int i = 0; i < n; i++)
        {
            context.CheckCancellation();
            DynamicContext focus = context.WithCurrentItem(population[i], position: i + 1, size: n);
            IXdmIterator keys = Atomization.Atomize(Key!.Iterate(focus, run));
            XdmAtomicValue? first = keys.Next() as XdmAtomicValue;
            if (first is null || keys.Next() is not null)
            {
                throw new XsltDynamicException(
                    XsltErrors.XTTE1100,
                    "The group-adjacent key of an item must be exactly one atomic value",
                    Location);
            }

            XdmAtomicValue key = Normalise(first);
            if (current is null || !SameKey(key, current.Key!, collation))
            {
                current = new Group { Key = key };
                groups.Add(current);
            }

            current.Items.Add(population[i]);
        }

        return groups;
    }

    // group-starting-with / group-ending-with: the population must be nodes. The first node always starts a group.
    private List<Group> FormByPattern(List<XdmItem> population, DynamicContext context)
    {
        List<Group> groups = new List<Group>();
        foreach (XdmItem p in population)
        {
            if (p is not XdmNode)
            {
                throw new XsltDynamicException(
                    XsltErrors.XTTE1120,
                    "With group-starting-with or group-ending-with every item of the population must be a node",
                    Location);
            }
        }

        Group? current = null;
        bool previousMatched = false;
        for (int i = 0; i < population.Count; i++)
        {
            context.CheckCancellation();
            XdmNode node = (XdmNode)population[i];
            bool matches = PatternMatcher.Matches(Pattern!, node, context.WithCurrentItem(node, position: i + 1, size: population.Count));
            bool startsGroup = current is null ||
                (Method == GroupingMethod.StartingWith ? matches : previousMatched);
            if (startsGroup)
            {
                current = new Group();
                groups.Add(current);
            }

            current!.Items.Add(node);
            previousMatched = matches;
        }

        return groups;
    }


    // Finds the group of a key. Strings, numbers and booleans are found through a hash of a normalised key; other
    // types (dates, times, durations, ...) are compared with eq one group at a time, because equality there depends on
    // time zones and normal forms. Values that cannot be compared with eq are different keys (§14.3).
    private sealed class KeyTable
    {
        private readonly XdmCollation? _collation;

        public KeyTable(XdmCollation? collation) => _collation = collation;

        private readonly Dictionary<string, Group> _hashed = new Dictionary<string, Group>(StringComparer.Ordinal);
        private readonly List<Group> _others = new List<Group>();

        // Equality between float, double and the exact numbers (integer, decimal) is not transitive: a float and a decimal can be
        // equal, a decimal and a double equal, and the float and the double not. XSLT 2.0 erratum E25 compares an item with the
        // key of each group in the order the groups were made and takes the first that is equal. While the numeric keys are of
        // one kind the hash answers the same, so it is used; once two kinds meet, numeric keys are compared one group at a time.
        private readonly List<Group> _numeric = new List<Group>();
        private int _numericKinds;
        private bool _mixedNumbers;

        public Group? Find(XdmAtomicValue key)
        {
            if (XTransform.XPath.Operators.NumericPromotion.IsNumeric(key.TypeCode))
            {
                _numericKinds |= NumericKind(key);
                _mixedNumbers |= (_numericKinds & (_numericKinds - 1)) != 0;
                if (_mixedNumbers)
                {
                    foreach (Group candidate in _numeric)
                    {
                        if (NumbersEqual(candidate.Key!, key))
                        {
                            return candidate;
                        }
                    }

                    return null;
                }
            }

            if (IsHashable(key))
            {
                return _hashed.TryGetValue(KeyId(key, _collation), out Group? found) ? found : null;
            }

            foreach (Group candidate in _others)
            {
                if (!IsHashable(candidate.Key!) && EqualUnderEq(candidate.Key!, key))
                {
                    return candidate;
                }
            }

            return null;
        }

        public void Add(XdmAtomicValue key, Group group)
        {
            if (XTransform.XPath.Operators.NumericPromotion.IsNumeric(key.TypeCode))
            {
                _numeric.Add(group);
            }

            if (IsHashable(key))
            {
                _hashed[KeyId(key, _collation)] = group;
            }
            else
            {
                _others.Add(group);
            }
        }

        // 1 for the exact numbers, 2 for xs:float, 4 for xs:double.
        private static int NumericKind(XdmAtomicValue key) =>
            key.TypeCode == XdmTypeCode.Float ? 2 : key.TypeCode == XdmTypeCode.Double ? 4 : 1;

        // The grouping keys are equal as eq says, except that NaN is equal to NaN (§14.3).
        internal static bool NumbersEqual(XdmAtomicValue a, XdmAtomicValue b)
        {
            if (IsNaN(a) && IsNaN(b))
            {
                return true;
            }

            return EqualUnderEq(a, b);
        }

        private static bool IsNaN(XdmAtomicValue value) =>
            (value.TypeCode == XdmTypeCode.Double && double.IsNaN(value.AsDouble())) ||
            (value.TypeCode == XdmTypeCode.Float && float.IsNaN(value.AsFloat()));
    }

    private static bool IsHashable(XdmAtomicValue key)
    {
        XdmTypeCode primitive = CastTable.PrimitiveTypeOf(key.TypeCode);
        return primitive == XdmTypeCode.String || primitive == XdmTypeCode.AnyUri || primitive == XdmTypeCode.Boolean ||
               XTransform.XPath.Operators.NumericPromotion.IsNumeric(key.TypeCode);
    }

    private static bool EqualUnderEq(XdmAtomicValue a, XdmAtomicValue b) =>
        XTransform.XPath.Operators.ComparisonOperators.ValueEqual(a, b) == true;

    // Whether two grouping keys are the same key.
    private static bool SameKey(XdmAtomicValue a, XdmAtomicValue b, XdmCollation? collation)
    {
        // Numbers are compared as eq compares them (NaN equal to NaN), which is not what the hash says when a float meets a decimal.
        if (XTransform.XPath.Operators.NumericPromotion.IsNumeric(a.TypeCode) && XTransform.XPath.Operators.NumericPromotion.IsNumeric(b.TypeCode))
        {
            return KeyTable.NumbersEqual(a, b);
        }

        bool ha = IsHashable(a);
        bool hb = IsHashable(b);
        if (ha != hb)
        {
            return false;
        }

        return ha ? string.Equals(KeyId(a, collation), KeyId(b, collation), StringComparison.Ordinal) : EqualUnderEq(a, b);
    }
    // ── Keys ─────────────────────────────────────────────────────────────────

    // The grouping key of an item after atomization, with xs:untypedAtomic cast to xs:string (§14.2).
    private static XdmAtomicValue Normalise(XdmAtomicValue value) =>
        value.TypeCode == XdmTypeCode.UntypedAtomic ? XdmAtomicValue.String(value.GetStringValue()) : value;

    // A string that is equal for exactly the keys that are equal under eq (NaN equal to itself): strings and URIs by
    // their characters, numbers by value whatever their type, other types by type and lexical form. Values of types
    // that cannot be compared get different ids, so they land in different groups (§14.3).
    internal static string KeyId(XdmAtomicValue key, XdmCollation? collation = null)
    {
        XdmTypeCode primitive = CastTable.PrimitiveTypeOf(key.TypeCode);
        if (primitive == XdmTypeCode.String || primitive == XdmTypeCode.AnyUri)
        {
            return "S" + (collation is null ? key.GetStringValue() : collation.GetKey(key.GetStringValue()));
        }

        if (XTransform.XPath.Operators.NumericPromotion.IsNumeric(key.TypeCode))
        {
            return NumericId(key);
        }

        return "O" + ((int)primitive).ToString(CultureInfo.InvariantCulture) + ":" + key.GetStringValue();
    }

    private static string NumericId(XdmAtomicValue key)
    {
        switch (key.TypeCode)
        {
            case XdmTypeCode.Double:
                return FromDouble(key.AsDouble());
            case XdmTypeCode.Float:
                return FromDouble(key.AsFloat());
            case XdmTypeCode.Decimal:
            {
                XsdDecimal d = key.AsDecimal();
                BigInteger whole = d.TruncateToBigInteger();
                return XsdDecimal.FromBigInteger(whole) == d
                    ? "N" + whole.ToString(CultureInfo.InvariantCulture)
                    : "D" + d.ToDouble().ToString("R", CultureInfo.InvariantCulture);
            }

            default:
                return "N" + key.AsBigInteger().ToString(CultureInfo.InvariantCulture);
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
            return d > 0 ? "N+INF" : "N-INF";
        }

        // A whole number is the same key whatever its type (3, 3.0 and 3e0 are equal).
        return Math.Floor(d) == d
            ? "N" + new BigInteger(d).ToString(CultureInfo.InvariantCulture)
            : "D" + d.ToString("R", CultureInfo.InvariantCulture);
    }
}
