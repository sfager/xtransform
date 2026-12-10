using System;
using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Xdm;

namespace XTransform.Ide.Tests.Services;

[TestFixture]
internal sealed class ProfilerTests
{
    // A clock the test moves by hand: one tick is one millisecond.
    private long _now;
    private Profiler _profiler = null!;

    [SetUp]
    public void SetUp()
    {
        _now = 0;
        _profiler = new Profiler(() => _now, 1000);
    }

    private static XsltTraceFrame Frame(string? name, string? match, int line, bool function = false)
    {
        // The engine builds frames; a test reaches the internal constructor by reflection.
        object? frame = Activator.CreateInstance(
            typeof(XsltTraceFrame),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null,
            new object?[]
            {
                function ? XsltTraceFrameKind.Function : XsltTraceFrameKind.Template,
                name is null ? (QName?)null : new QName(string.Empty, name),
                match,
                new SourceSpan("file:///s.xsl", line, 3),
                SourceSpan.None,
                1,
            },
            null);
        return (XsltTraceFrame)frame!;
    }

    private ProfileEntry Entry(string name) => _profiler.Report(m => m).Entries.Single(e => e.Name == name);

    [Test]
    public void Report_NestedCalls_SelfExcludesTheChildAndTotalIncludesIt()
    {
        // Arrange
        XsltTraceFrame outer = Frame(null, "/", 2);
        XsltTraceFrame inner = Frame("n", null, 5);

        // Act
        _profiler.Entered(outer);
        _now += 10;
        _profiler.Entered(inner);
        _now += 30;
        _profiler.Left(inner);
        _now += 5;
        _profiler.Left(outer);

        // Assert
        ProfileEntry root = Entry("match=\"/\"");
        Assert.That(root.Total, Is.EqualTo(TimeSpan.FromMilliseconds(45)));
        Assert.That(root.Self, Is.EqualTo(TimeSpan.FromMilliseconds(15)));
        Assert.That(Entry("n").Self, Is.EqualTo(TimeSpan.FromMilliseconds(30)));
        Assert.That(Entry("n").Total, Is.EqualTo(TimeSpan.FromMilliseconds(30)));
    }

    [Test]
    public void Report_SameTemplateCalledTwice_CountsCallsAndAddsTimes()
    {
        // Arrange
        XsltTraceFrame frame = Frame("t", null, 4);

        // Act
        _profiler.Entered(frame);
        _now += 4;
        _profiler.Left(frame);
        _profiler.Entered(frame);
        _now += 6;
        _profiler.Left(frame);

        // Assert
        ProfileEntry entry = Entry("t");
        Assert.That(entry.Calls, Is.EqualTo(2));
        Assert.That(entry.Total, Is.EqualTo(TimeSpan.FromMilliseconds(10)));
        Assert.That(entry.Self, Is.EqualTo(TimeSpan.FromMilliseconds(10)));
    }

    [Test]
    public void Report_Recursion_ChargesTheTotalOnceButEveryCallItsOwnSelfTime()
    {
        // Arrange
        XsltTraceFrame frame = Frame("r", null, 4);

        // Act
        _profiler.Entered(frame);
        _now += 1;
        _profiler.Entered(frame);
        _now += 1;
        _profiler.Entered(frame);
        _now += 1;
        _profiler.Left(frame);
        _now += 1;
        _profiler.Left(frame);
        _now += 1;
        _profiler.Left(frame);

        // Assert
        ProfileEntry entry = Entry("r");
        Assert.That(entry.Calls, Is.EqualTo(3));
        Assert.That(entry.Total, Is.EqualTo(TimeSpan.FromMilliseconds(5)));
        Assert.That(entry.Self, Is.EqualTo(TimeSpan.FromMilliseconds(5)));
    }

    [Test]
    public void Report_Function_IsMarkedAsOneAndKeepsItsPosition()
    {
        // Arrange
        XsltTraceFrame frame = Frame("f", null, 9, function: true);

        // Act
        _profiler.Entered(frame);
        _profiler.Left(frame);

        // Assert
        ProfileEntry entry = Entry("f");
        Assert.That(entry.IsFunction, Is.True);
        Assert.That((entry.Line, entry.Column), Is.EqualTo((9, 3)));
        Assert.That(entry.ModuleUri, Is.EqualTo("file:///s.xsl"));
    }

    [Test]
    public void Report_ModuleMapper_DecidesWhatModuleIsShown()
    {
        // Arrange
        XsltTraceFrame frame = Frame("t", null, 4);
        _profiler.Entered(frame);
        _profiler.Left(frame);

        // Act
        ProfileReport report = _profiler.Report(_ => null);

        // Assert
        Assert.That(report.Entries.Single().ModuleUri, Is.Null);
    }

    [Test]
    public void Left_NothingEntered_IsIgnored()
    {
        // Arrange / Act
        _profiler.Left(Frame("t", null, 4));

        // Assert
        Assert.That(_profiler.Report(m => m).Entries, Is.Empty);
    }
}
