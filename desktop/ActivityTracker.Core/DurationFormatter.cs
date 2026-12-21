namespace ActivityTracker.Core;

public static class DurationFormatter
{
    public static string ForPeople(TimeSpan duration)
    {
        if (duration.TotalSeconds < 1)
        {
            return "just now";
        }

        var hours = (int)duration.TotalHours;
        var minutes = duration.Minutes;
        var seconds = duration.Seconds;

        if (hours > 0)
        {
            return minutes > 0 ? $"{hours} hr {minutes} min" : $"{hours} hr";
        }

        if (minutes > 0)
        {
            return seconds >= 15 ? $"{minutes} min {seconds} sec" : $"{minutes} min";
        }

        return $"{seconds} sec";
    }
}
