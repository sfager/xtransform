using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XTransform.Ide.Services;

namespace XTransform.Ide.ViewModels;

/// <summary>The column the profile table is sorted by.</summary>
internal enum ProfileSort
{
    /// <summary>Time in the template's own body, longest first.</summary>
    Self,

    /// <summary>Time including what it called, longest first.</summary>
    Total,

    /// <summary>Number of calls, most first.</summary>
    Calls,

    /// <summary>Name, A to Z.</summary>
    Name,
}

/// <summary>One row of the profile table.</summary>
internal sealed class ProfileRowViewModel
{
    /// <summary>Creates a row.</summary>
    /// <param name="entry">The figures.</param>
    /// <param name="totalSelf">The self time of the whole run, for the percentage.</param>
    public ProfileRowViewModel(ProfileEntry entry, TimeSpan totalSelf)
    {
        Entry = entry;
        SelfPercent = totalSelf <= TimeSpan.Zero ? 0 : entry.Self.TotalMilliseconds / totalSelf.TotalMilliseconds * 100;
    }

    /// <summary>The figures.</summary>
    public ProfileEntry Entry { get; }

    /// <summary>The template or function.</summary>
    public string Name => Entry.IsFunction ? "function " + Entry.Name : Entry.Name;

    /// <summary>How many times it was entered.</summary>
    public int Calls => Entry.Calls;

    /// <summary>Total time in milliseconds.</summary>
    public string Total => Format(Entry.Total);

    /// <summary>Self time in milliseconds.</summary>
    public string Self => Format(Entry.Self);

    /// <summary>The share of all self time, as text.</summary>
    public string Share => SelfPercent.ToString("0.0", CultureInfo.InvariantCulture) + " %";

    /// <summary>The share of all self time.</summary>
    public double SelfPercent { get; }

    private static string Format(TimeSpan time) => time.TotalMilliseconds.ToString("0.000", CultureInfo.InvariantCulture);
}

/// <summary>The profile of the last run, as a table that can be sorted.</summary>
internal sealed partial class ProfileViewModel : ObservableObject
{
    private ProfileReport? _report;

    [ObservableProperty]
    private ProfileSort _sortBy = ProfileSort.Self;

    [ObservableProperty]
    private string _summary = "Tick Profile, then run, to see where the time goes.";

    /// <summary>The rows, in the chosen order.</summary>
    public ObservableCollection<ProfileRowViewModel> Rows { get; } = new ObservableCollection<ProfileRowViewModel>();

    /// <summary>Shows a report, or clears the table.</summary>
    /// <param name="report">The profile of a run, or <see langword="null"/> when the run was not profiled or did not finish.</param>
    public void Show(ProfileReport? report)
    {
        _report = report;
        if (report is null)
        {
            Rows.Clear();
            Summary = "Tick Profile, then run, to see where the time goes.";
            return;
        }

        Refill();
    }

    /// <summary>Sorts the table by a column.</summary>
    /// <param name="sort">The column.</param>
    [RelayCommand]
    private void SortByColumn(ProfileSort sort) => SortBy = sort;

    partial void OnSortByChanged(ProfileSort value) => Refill();

    private void Refill()
    {
        Rows.Clear();
        if (_report is null)
        {
            return;
        }

        TimeSpan totalSelf = TimeSpan.FromTicks(_report.Entries.Sum(e => e.Self.Ticks));
        IOrderedEnumerable<ProfileRowViewModel> ordered = SortBy switch
        {
            ProfileSort.Total => Rank(_report, totalSelf).OrderByDescending(r => r.Entry.Total),
            ProfileSort.Calls => Rank(_report, totalSelf).OrderByDescending(r => r.Calls),
            ProfileSort.Name => Rank(_report, totalSelf).OrderBy(r => r.Entry.Name, StringComparer.OrdinalIgnoreCase),
            _ => Rank(_report, totalSelf).OrderByDescending(r => r.Entry.Self),
        };
        foreach (ProfileRowViewModel row in ordered.ThenBy(r => r.Entry.Name, StringComparer.OrdinalIgnoreCase))
        {
            Rows.Add(row);
        }

        int count = _report.Entries.Count;
        Summary = count == 0
            ? "No template or function was entered."
            : count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " template or function, " : " templates and functions, ")
                + _report.Entries.Sum(e => e.Calls).ToString(CultureInfo.InvariantCulture) + " calls, "
                + totalSelf.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms in template bodies. Double-click a row to find it.";
    }

    private static ProfileRowViewModel[] Rank(ProfileReport report, TimeSpan totalSelf) =>
        report.Entries.Select(e => new ProfileRowViewModel(e, totalSelf)).ToArray();
}
