namespace ActivityTracker.Core;

public interface IWindowProbe
{
    WindowSnapshot Capture();
}

public interface IClock
{
    DateTime Now { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}

public sealed class WindowWatcher
{
    private readonly ActivityStore _store;
    private readonly IWindowProbe _probe;
    private readonly IClock _clock;
    private string? _lastTitle;

    public WindowWatcher(ActivityStore store, IWindowProbe probe, IClock clock, TimeSpan pollInterval)
    {
        _store = store;
        _probe = probe;
        _clock = clock;
        PollInterval = pollInterval;
    }

    public TimeSpan PollInterval { get; }

    public void Poll()
    {
        var snapshot = _probe.Capture();
        var title = string.IsNullOrWhiteSpace(snapshot.Title) ? "blank" : snapshot.Title;
        snapshot = snapshot with { Title = title };

        if (_lastTitle == title)
        {
            return;
        }

        _store.RecordWindow(snapshot, _clock.Now);
        _lastTitle = title;
    }
}
