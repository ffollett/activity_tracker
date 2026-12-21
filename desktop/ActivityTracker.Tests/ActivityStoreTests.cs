using System.IO;
using ActivityTracker.Core;

namespace ActivityTracker.Tests;

public class ActivityStoreTests : IDisposable
{
    private readonly string _dbPath;

    public ActivityStoreTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"activity-test-{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch (IOException) { }
        }
    }

    [Fact]
    public void Records_a_window_and_lists_it_for_review()
    {
        using var store = new ActivityStore(_dbPath);
        store.RecordWindow(new WindowSnapshot(
            Title: "Budget spreadsheet",
            WindowClass: "XLMAIN",
            ProcessId: 4242,
            ExecutableName: "EXCEL.EXE"),
            new DateTime(2026, 9, 14, 13, 0, 0));

        var rows = store.ListRecent(10);

        Assert.Single(rows);
        Assert.Equal("Budget spreadsheet", rows[0].Title);
        Assert.Equal("EXCEL.EXE", rows[0].ExecutableName);
        Assert.Equal("XLMAIN", rows[0].WindowClass);
        Assert.Equal(4242, rows[0].ProcessId);
        Assert.Equal("", rows[0].Note);
    }

    [Fact]
    public void Computes_time_spent_from_the_next_switch_or_now()
    {
        using var store = new ActivityStore(_dbPath);
        store.RecordWindow(new WindowSnapshot("Outlook", "rctrl_renwnd32", 1, "OUTLOOK.EXE"),
            new DateTime(2026, 9, 14, 9, 0, 0));
        store.RecordWindow(new WindowSnapshot("Teams", "Chrome_WidgetWin_1", 2, "ms-teams.exe"),
            new DateTime(2026, 9, 14, 9, 20, 0));

        var rows = store.ListRecent(10, now: new DateTime(2026, 9, 14, 9, 25, 0));
        var outlook = rows.Single(r => r.Title == "Outlook");
        var teams = rows.Single(r => r.Title == "Teams");

        Assert.Equal(TimeSpan.FromMinutes(20), outlook.Duration);
        Assert.Equal(TimeSpan.FromMinutes(5), teams.Duration);
    }

    [Fact]
    public void Saves_a_plain_language_note_on_a_record()
    {
        using var store = new ActivityStore(_dbPath);
        store.RecordWindow(new WindowSnapshot("Doc", "OpusApp", 9, "WINWORD.EXE"),
            new DateTime(2026, 9, 14, 10, 0, 0));
        var id = store.ListRecent(1)[0].Id;

        store.SaveNote(id, "Wrote the weekly status email");

        Assert.Equal("Wrote the weekly status email", store.ListRecent(1)[0].Note);
        Assert.Contains(store.Search("status"), r => r.Id == id);
    }

    [Fact]
    public void Lists_only_records_from_the_requested_day()
    {
        using var store = new ActivityStore(_dbPath);
        store.RecordWindow(new WindowSnapshot("Yesterday", "a", 1, "a.exe"),
            new DateTime(2026, 9, 13, 16, 0, 0));
        store.RecordWindow(new WindowSnapshot("Today", "b", 2, "b.exe"),
            new DateTime(2026, 9, 14, 9, 0, 0));

        var today = store.ListForDay(new DateTime(2026, 9, 14), now: new DateTime(2026, 9, 14, 10, 0, 0));
        Assert.Single(today);
        Assert.Equal("Today", today[0].Title);
    }
}
