using System;
using System.Linq;
using NUnit.Framework;
using XTransform.Ide.Services;
using XTransform.Ide.ViewModels;

namespace XTransform.Ide.Tests.ViewModels;

[TestFixture]
internal sealed class ProfileViewModelTests
{
    private static readonly string[] s_selfOrder = { "a", "c", "b" };

    private static ProfileEntry Entry(string name, int calls, int totalMs, int selfMs) =>
        new ProfileEntry(name, false, null, 3, 1, calls, TimeSpan.FromMilliseconds(totalMs), TimeSpan.FromMilliseconds(selfMs));

    private static ProfileReport Report() =>
        new ProfileReport(new[] { Entry("b", 5, 50, 10), Entry("a", 1, 90, 30), Entry("c", 9, 20, 20) });

    [Test]
    public void Show_Report_SortsBySelfTimeByDefaultAndGivesShares()
    {
        // Arrange
        ProfileViewModel profile = new ProfileViewModel();

        // Act
        profile.Show(Report());

        // Assert
        Assert.That(profile.Rows.Select(r => r.Entry.Name), Is.EqualTo(s_selfOrder));
        Assert.That(profile.Rows[0].Share, Is.EqualTo("50.0 %"));
        Assert.That(profile.Rows[0].Self, Is.EqualTo("30.000"));
        Assert.That(profile.Summary, Does.Contain("3 templates and functions").And.Contain("15 calls"));
    }

    [TestCase(ProfileSort.Total, "a,b,c")]
    [TestCase(ProfileSort.Calls, "c,b,a")]
    [TestCase(ProfileSort.Name, "a,b,c")]
    [TestCase(ProfileSort.Self, "a,c,b")]
    public void SortByColumn_EachColumn_OrdersTheRows(ProfileSort sort, string expected)
    {
        // Arrange
        ProfileViewModel profile = new ProfileViewModel();
        profile.Show(Report());

        // Act
        profile.SortByColumnCommand.Execute(sort);

        // Assert
        Assert.That(string.Join(",", profile.Rows.Select(r => r.Entry.Name)), Is.EqualTo(expected));
    }

    [Test]
    public void Show_Null_ClearsTheTable()
    {
        // Arrange
        ProfileViewModel profile = new ProfileViewModel();
        profile.Show(Report());

        // Act
        profile.Show(null);

        // Assert
        Assert.That(profile.Rows, Is.Empty);
        Assert.That(profile.Summary, Does.Contain("Profile"));
    }

    [Test]
    public void Show_FunctionEntry_IsLabelledAsAFunction()
    {
        // Arrange
        ProfileViewModel profile = new ProfileViewModel();

        // Act
        profile.Show(new ProfileReport(new[] { Entry("f", 1, 1, 1) with { IsFunction = true } }));

        // Assert
        Assert.That(profile.Rows[0].Name, Is.EqualTo("function f"));
    }

    [Test]
    public void Show_NoEntries_SaysSo()
    {
        // Arrange
        ProfileViewModel profile = new ProfileViewModel();

        // Act
        profile.Show(new ProfileReport(Array.Empty<ProfileEntry>()));

        // Assert
        Assert.That(profile.Summary, Does.Contain("No template"));
    }
}
