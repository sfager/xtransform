using System;
using System.Collections.Generic;
using XTransform.Xdm.Iterators;

namespace XTransform.Xdm;

/// <summary>
/// A sequence of <c>xs:integer</c> values stored as runs of consecutive integers, so that a variable holding
/// <c>(32 to 55295, 57344 to 65533, 65537 to 1114111)</c> takes a few words instead of a million objects.
/// Items are created when they are read.
/// </summary>
internal sealed class IntegerRunSequence : XdmSequence
{
    private readonly long[] _starts;
    private readonly int[] _lengths;
    private readonly int[] _firstIndex; // index of the first item of each run
    private readonly int _count;

    private IntegerRunSequence(long[] starts, int[] lengths, int count)
    {
        _starts = starts;
        _lengths = lengths;
        _count = count;
        _firstIndex = new int[starts.Length];
        int at = 0;
        for (int i = 0; i < starts.Length; i++)
        {
            _firstIndex[i] = at;
            at += lengths[i];
        }
    }

    /// <summary>Below this many items a plain array is smaller and simpler.</summary>
    private const int MinimumCount = 4096;

    /// <summary>A run table must be at most this fraction of the item count to be worth keeping.</summary>
    private const int MaximumRunsDivisor = 16;

    /// <summary>
    /// Reads <paramref name="iterator"/> to the end. A long sequence made of few runs of consecutive <c>xs:integer</c> values becomes an
    /// <see cref="IntegerRunSequence"/> without ever holding its items; anything else is an ordinary array sequence.
    /// </summary>
    internal static XdmSequence Collect(IXdmIterator iterator)
    {
        List<long> starts = new List<long>();
        List<int> lengths = new List<int>();
        List<XdmItem>? items = null;
        int count = 0;
        XdmItem? item;
        while ((item = iterator.Next()) is not null)
        {
            if (items is null)
            {
                if (item is XdmAtomicValue av && av.TypeCode == XdmTypeCode.Integer && av.TryGetInt64(out long value))
                {
                    int runs = starts.Count;
                    if (runs > 0 && value == starts[runs - 1] + lengths[runs - 1] && lengths[runs - 1] < int.MaxValue)
                    {
                        lengths[runs - 1]++;
                    }
                    else
                    {
                        starts.Add(value);
                        lengths.Add(1);
                    }

                    count++;

                    // Too many runs for the table to pay off: stop compressing and keep the items.
                    if (starts.Count > 64 && starts.Count > count / MaximumRunsDivisor)
                    {
                        items = Expand(starts, lengths, count);
                    }

                    continue;
                }

                items = Expand(starts, lengths, count);
            }

            items.Add(item);
        }

        if (items is null)
        {
            if (count >= MinimumCount && starts.Count <= count / MaximumRunsDivisor)
            {
                return new IntegerRunSequence(starts.ToArray(), lengths.ToArray(), count);
            }

            items = Expand(starts, lengths, count);
        }

        return From(items);
    }

    private static List<XdmItem> Expand(List<long> starts, List<int> lengths, int count)
    {
        List<XdmItem> items = new List<XdmItem>(count);
        for (int r = 0; r < starts.Count; r++)
        {
            for (int k = 0; k < lengths[r]; k++)
            {
                items.Add(XdmAtomicValue.Integer(starts[r] + k));
            }
        }

        return items;
    }

    /// <inheritdoc/>
    public override int Count => _count;

    /// <inheritdoc/>
    public override XdmItem this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"Index must be in [0, {_count}).");
            }

            int run = Array.BinarySearch(_firstIndex, index);
            if (run < 0)
            {
                run = ~run - 1;
            }

            return XdmAtomicValue.Integer(_starts[run] + (index - _firstIndex[run]));
        }
    }

    /// <inheritdoc/>
    public override XdmItem? FirstOrNull() => _count > 0 ? XdmAtomicValue.Integer(_starts[0]) : null;

    /// <inheritdoc/>
    internal override IXdmIterator GetIterator() => new RunIterator(this, 0, 0, 0);

    private sealed class RunIterator : IXdmIterator
    {
        private readonly IntegerRunSequence _owner;
        private int _run;
        private int _offset;
        private int _position;

        public RunIterator(IntegerRunSequence owner, int run, int offset, int position)
        {
            _owner = owner;
            _run = run;
            _offset = offset;
            _position = position;
        }

        public XdmItem? Next()
        {
            if (_run >= _owner._starts.Length)
            {
                return null;
            }

            XdmItem item = XdmAtomicValue.Integer(_owner._starts[_run] + _offset);
            _position++;
            if (++_offset >= _owner._lengths[_run])
            {
                _run++;
                _offset = 0;
            }

            return item;
        }

        public int Position => _position;

        public IXdmIterator Clone() => new RunIterator(_owner, _run, _offset, _position);
    }
}
