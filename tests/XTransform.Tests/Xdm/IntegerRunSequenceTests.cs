using System.Collections.Generic;
using NUnit.Framework;
using XTransform.Xdm;

namespace XTransform.Tests.Xdm;

[TestFixture]
internal sealed class IntegerRunSequenceTests
{
    private static IXdmIterator Iterator(IEnumerable<XdmItem> items) => XdmSequence.From(items).GetIterator();

    private static IEnumerable<XdmItem> Range(long from, long to)
    {
        for (long i = from; i <= to; i++)
        {
            yield return XdmAtomicValue.Integer(i);
        }
    }

    private static IEnumerable<XdmItem> Concat(params IEnumerable<XdmItem>[] parts)
    {
        foreach (IEnumerable<XdmItem> part in parts)
        {
            foreach (XdmItem item in part)
            {
                yield return item;
            }
        }
    }

    [Test]
    public void Collect_LongRunsOfConsecutiveIntegers_KeepsRunsAndAnswersLikeAnArray()
    {
        // Arrange — three runs, 10,000 items in all.
        List<XdmItem> expected = new List<XdmItem>(Concat(Range(9, 10), Range(32, 5000), Range(7000, 11000)));

        // Act
        XdmSequence sequence = IntegerRunSequence.Collect(Iterator(expected));

        // Assert
        Assert.That(sequence, Is.InstanceOf<IntegerRunSequence>());
        Assert.That(sequence.Count, Is.EqualTo(expected.Count));
        for (int i = 0; i < expected.Count; i += 97)
        {
            Assert.That(((XdmAtomicValue)sequence[i]).AsInt64(), Is.EqualTo(((XdmAtomicValue)expected[i]).AsInt64()), "index " + i);
        }

        Assert.That(((XdmAtomicValue)sequence[expected.Count - 1]).AsInt64(), Is.EqualTo(11000));
        Assert.That(((XdmAtomicValue)sequence.FirstOrNull()!).AsInt64(), Is.EqualTo(9));
    }

    [Test]
    public void GetIterator_OnRuns_YieldsEveryItemInOrderAndClonesIndependently()
    {
        // Arrange
        XdmSequence sequence = IntegerRunSequence.Collect(Iterator(Concat(Range(1, 4000), Range(5000, 6000))));

        // Act
        IXdmIterator iterator = sequence.GetIterator();
        iterator.Next();
        IXdmIterator clone = iterator.Clone();
        int fromOriginal = 0;
        while (iterator.Next() is not null)
        {
            fromOriginal++;
        }

        int fromClone = 0;
        while (clone.Next() is not null)
        {
            fromClone++;
        }

        // Assert
        Assert.That(fromOriginal, Is.EqualTo(sequence.Count - 1));
        Assert.That(fromClone, Is.EqualTo(sequence.Count - 1));
    }

    [Test]
    public void Collect_ShortSequence_IsAnOrdinarySequence()
    {
        // Arrange / Act
        XdmSequence sequence = IntegerRunSequence.Collect(Iterator(Range(1, 100)));

        // Assert
        Assert.That(sequence, Is.Not.InstanceOf<IntegerRunSequence>());
        Assert.That(sequence.Count, Is.EqualTo(100));
    }

    [Test]
    public void Collect_NonIntegerAmongTheItems_KeepsAllItemsInOrder()
    {
        // Arrange — 5,000 integers, then a string, then more integers.
        List<XdmItem> items = new List<XdmItem>(Range(1, 5000)) { XdmAtomicValue.String("x") };
        items.AddRange(Range(5001, 5010));

        // Act
        XdmSequence sequence = IntegerRunSequence.Collect(Iterator(items));

        // Assert
        Assert.That(sequence, Is.Not.InstanceOf<IntegerRunSequence>());
        Assert.That(sequence.Count, Is.EqualTo(5011));
        Assert.That(sequence[5000].GetStringValue(), Is.EqualTo("x"));
        Assert.That(sequence[5010].GetStringValue(), Is.EqualTo("5010"));
    }

    [Test]
    public void Collect_ManyShortRuns_FallsBackToItems()
    {
        // Arrange — every other integer: 5,000 runs of length one.
        List<XdmItem> items = new List<XdmItem>();
        for (long i = 0; i < 10000; i += 2)
        {
            items.Add(XdmAtomicValue.Integer(i));
        }

        // Act
        XdmSequence sequence = IntegerRunSequence.Collect(Iterator(items));

        // Assert
        Assert.That(sequence, Is.Not.InstanceOf<IntegerRunSequence>());
        Assert.That(sequence.Count, Is.EqualTo(5000));
        Assert.That(((XdmAtomicValue)sequence[4999]).AsInt64(), Is.EqualTo(9998));
    }
}
