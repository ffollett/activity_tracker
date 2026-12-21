using ActivityTracker.Core;

namespace ActivityTracker.Tests;

public class HourBreakdownTests
{
    [Fact]
    public void Groups_by_hour_and_orders_apps_longest_first()
    {
        var t = new DateTime(2026, 9, 17, 9, 10, 0);
        var records = new[]
        {
            new ActivityRecord(1, "Sheet", t, "c", 1, "EXCEL.EXE", "", TimeSpan.FromMinutes(20)),
            new ActivityRecord(2, "Mail", t.AddMinutes(20), "c", 2, "OUTLOOK.EXE", "", TimeSpan.FromMinutes(5)),
            new ActivityRecord(3, "Sheet 2", t.AddMinutes(25), "c", 1, "EXCEL.EXE", "", TimeSpan.FromMinutes(10)),
            new ActivityRecord(4, "Doc", t.AddHours(1), "c", 3, "WINWORD.EXE", "", TimeSpan.FromMinutes(8)),
        };

        var hours = HourBreakdown.From(records);

        Assert.Equal(2, hours.Count);
        Assert.Equal(new DateTime(2026, 9, 17, 9, 0, 0), hours[0].HourStart);
        Assert.Equal(TimeSpan.FromMinutes(35), hours[0].Total);
        Assert.Equal(["EXCEL.EXE", "OUTLOOK.EXE"], hours[0].Apps.Select(a => a.ExecutableName).ToList());
        Assert.Equal(TimeSpan.FromMinutes(30), hours[0].Apps[0].Duration);
        Assert.Equal(new DateTime(2026, 9, 17, 10, 0, 0), hours[1].HourStart);
        Assert.Equal(["WINWORD.EXE"], hours[1].Apps.Select(a => a.ExecutableName).ToList());
    }
}
