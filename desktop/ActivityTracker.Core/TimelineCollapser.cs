namespace ActivityTracker.Core;

public sealed record TimelineEntry(
    bool IsBurst,
    IReadOnlyList<ActivityRecord> Records,
    TimeSpan TotalDuration,
    DateTime Start);

public static class TimelineCollapser
{
    public static readonly TimeSpan ShortHop = TimeSpan.FromSeconds(15);

    public static IReadOnlyList<TimelineEntry> Collapse(IEnumerable<ActivityRecord> records)
    {
        var ordered = records.OrderBy(r => r.Start).ThenBy(r => r.Id).ToList();
        var entries = new List<TimelineEntry>();
        var burst = new List<ActivityRecord>();

        void FlushBurst()
        {
            if (burst.Count == 0)
            {
                return;
            }

            if (burst.Count == 1)
            {
                entries.Add(Single(burst[0]));
            }
            else
            {
                entries.Add(new TimelineEntry(
                    true,
                    burst.ToList(),
                    TimeSpan.FromTicks(burst.Sum(r => r.Duration.Ticks)),
                    burst[0].Start));
            }

            burst.Clear();
        }

        foreach (var record in ordered)
        {
            if (record.Duration <= ShortHop)
            {
                burst.Add(record);
            }
            else
            {
                FlushBurst();
                entries.Add(Single(record));
            }
        }

        FlushBurst();
        return entries;
    }

    private static TimelineEntry Single(ActivityRecord record) =>
        new(false, [record], record.Duration, record.Start);
}
