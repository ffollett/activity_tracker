using System.IO;
using ActivityTracker.Core;

namespace ActivityTracker.Tests;

public class WindowWatcherTests
{
    [Fact]
    public void Writes_a_row_when_the_foreground_window_changes()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"watch-test-{Guid.NewGuid():N}.db");
        try
        {
            using var store = new ActivityStore(dbPath);
            var probe = new ScriptedWindowProbe(
            [
                new WindowSnapshot("A", "c", 1, "a.exe"),
                new WindowSnapshot("A", "c", 1, "a.exe"),
                new WindowSnapshot("B", "c", 2, "b.exe"),
            ]);
            var clock = new ScriptedClock(
            [
                new DateTime(2026, 9, 14, 12, 0, 0),
                new DateTime(2026, 9, 14, 12, 0, 3),
                new DateTime(2026, 9, 14, 12, 0, 6),
            ]);
            var watcher = new WindowWatcher(store, probe, clock, pollInterval: TimeSpan.Zero);

            watcher.Poll();
            watcher.Poll();
            watcher.Poll();

            Assert.Equal(2, store.Count());
            var titles = store.ListRecent(10).Select(r => r.Title).ToList();
            Assert.Equal(["B", "A"], titles);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch (IOException) { }
            }
        }
    }
}

internal sealed class ScriptedWindowProbe : IWindowProbe
{
    private readonly Queue<WindowSnapshot> _snapshots;

    public ScriptedWindowProbe(IEnumerable<WindowSnapshot> snapshots)
    {
        _snapshots = new Queue<WindowSnapshot>(snapshots);
    }

    public WindowSnapshot Capture() => _snapshots.Dequeue();
}

internal sealed class ScriptedClock : IClock
{
    private readonly Queue<DateTime> _times;

    public ScriptedClock(IEnumerable<DateTime> times)
    {
        _times = new Queue<DateTime>(times);
    }

    public DateTime Now => _times.Dequeue();
}
