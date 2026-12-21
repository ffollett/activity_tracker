using ActivityTracker.Core;

namespace ActivityTracker.Tests;

public class TimelineCollapserTests
{
    private static readonly DateTime T0 = new(2026, 9, 17, 9, 0, 0);

    [Fact]
    public void Merges_adjacent_hops_of_15_seconds_or_less()
    {
        var records = new[]
        {
            Rec(1, "A", T0, 3),
            Rec(2, "B", T0.AddSeconds(3), 5),
            Rec(3, "C", T0.AddSeconds(8), 10),
            Rec(4, "Excel", T0.AddSeconds(18), 120),
        };

        var entries = TimelineCollapser.Collapse(records);

        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].IsBurst);
        Assert.Equal(3, entries[0].Records.Count);
        Assert.Equal(TimeSpan.FromSeconds(18), entries[0].TotalDuration);
        Assert.False(entries[1].IsBurst);
        Assert.Equal("Excel", entries[1].Records[0].Title);
    }

    [Fact]
    public void Leaves_a_lone_short_hop_as_its_own_row()
    {
        var records = new[]
        {
            Rec(1, "Excel", T0, 120),
            Rec(2, "Toast", T0.AddSeconds(120), 8),
            Rec(3, "Word", T0.AddSeconds(128), 90),
        };

        var entries = TimelineCollapser.Collapse(records);

        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.False(e.IsBurst));
    }

    [Fact]
    public void Long_row_breaks_a_burst()
    {
        var records = new[]
        {
            Rec(1, "A", T0, 4),
            Rec(2, "B", T0.AddSeconds(4), 4),
            Rec(3, "Work", T0.AddSeconds(8), 60),
            Rec(4, "C", T0.AddSeconds(68), 3),
            Rec(5, "D", T0.AddSeconds(71), 3),
        };

        var entries = TimelineCollapser.Collapse(records);

        Assert.Equal(3, entries.Count);
        Assert.True(entries[0].IsBurst);
        Assert.Equal(2, entries[0].Records.Count);
        Assert.False(entries[1].IsBurst);
        Assert.True(entries[2].IsBurst);
        Assert.Equal(2, entries[2].Records.Count);
    }

    private static ActivityRecord Rec(long id, string title, DateTime start, int seconds) =>
        new(id, title, start, "c", 1, "app.exe", "", TimeSpan.FromSeconds(seconds));
}
