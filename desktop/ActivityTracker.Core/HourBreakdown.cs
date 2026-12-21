namespace ActivityTracker.Core;

public sealed record AppTime(string ExecutableName, TimeSpan Duration);

public sealed record HourSlice(
    DateTime HourStart,
    TimeSpan Total,
    IReadOnlyList<AppTime> Apps);

public static class HourBreakdown
{
    public static IReadOnlyList<HourSlice> From(IEnumerable<ActivityRecord> records)
    {
        return records
            .GroupBy(r => new DateTime(r.Start.Year, r.Start.Month, r.Start.Day, r.Start.Hour, 0, 0))
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var apps = g
                    .GroupBy(r => r.ExecutableName)
                    .Select(a => new AppTime(
                        a.Key,
                        TimeSpan.FromTicks(a.Sum(r => r.Duration.Ticks))))
                    .OrderByDescending(a => a.Duration)
                    .ThenBy(a => a.ExecutableName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var total = TimeSpan.FromTicks(apps.Sum(a => a.Duration.Ticks));
                return new HourSlice(g.Key, total, apps);
            })
            .ToList();
    }
}
