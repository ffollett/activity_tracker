using System.IO;
using ActivityTracker.App;
using ActivityTracker.Core;

namespace ActivityTracker.Tests;

public class DashboardViewModelTests
{
    [Fact]
    public void Shows_today_in_plain_language_and_saves_markup()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"dash-{Guid.NewGuid():N}.db");
        try
        {
            using var store = new ActivityStore(dbPath);
            var now = new DateTime(2026, 9, 14, 15, 30, 0);
            store.RecordWindow(new WindowSnapshot("Q3 forecast.xlsx", "XLMAIN", 10, "EXCEL.EXE"),
                new DateTime(2026, 9, 14, 14, 0, 0));

            var vm = new DashboardViewModel(store, () => now);
            Assert.Equal("Today", vm.Heading);
            Assert.Single(vm.Rows);
            Assert.Equal("Excel", vm.Rows[0].App);
            Assert.Equal("Q3 forecast.xlsx", vm.Rows[0].WhatWasOnScreen);
            Assert.Equal("1 hr 30 min", vm.Rows[0].TimeSpent);

            vm.Selected = vm.Rows[0];
            vm.DraftNote = "Prep for Friday client call";
            vm.SaveNote();

            Assert.Equal("Prep for Friday client call", store.ListRecent(1)[0].Note);
            Assert.Equal("Saved your note.", vm.Status);
        }
        finally
        {
            Cleanup(dbPath);
        }
    }

    [Fact]
    public void Search_filters_by_note_or_window_title()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"dash-{Guid.NewGuid():N}.db");
        try
        {
            using var store = new ActivityStore(dbPath);
            var now = new DateTime(2026, 9, 14, 16, 0, 0);
            store.RecordWindow(new WindowSnapshot("Inbox", "rctrl", 1, "OUTLOOK.EXE"), now.AddHours(-2));
            store.SaveNote(store.ListRecent(1)[0].Id, "Vendor invoices");
            store.RecordWindow(new WindowSnapshot("Random chat", "Chrome", 2, "chrome.exe"), now.AddHours(-1));

            var vm = new DashboardViewModel(store, () => now) { SearchText = "vendor" };
            Assert.Single(vm.Rows);
            Assert.Equal("Inbox", vm.Rows[0].WhatWasOnScreen);
        }
        finally
        {
            Cleanup(dbPath);
        }
    }

    [Fact]
    public void Collapses_adjacent_short_hops_into_one_expandable_row()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"dash-{Guid.NewGuid():N}.db");
        try
        {
            using var store = new ActivityStore(dbPath);
            var now = new DateTime(2026, 9, 17, 10, 0, 0);
            var start = now.AddMinutes(-10);
            store.RecordWindow(new WindowSnapshot("A", "c", 1, "a.exe"), start);
            store.RecordWindow(new WindowSnapshot("B", "c", 2, "b.exe"), start.AddSeconds(3));
            store.RecordWindow(new WindowSnapshot("C", "c", 3, "c.exe"), start.AddSeconds(6));
            store.RecordWindow(new WindowSnapshot("Budget.xlsx", "XLMAIN", 4, "EXCEL.EXE"), start.AddSeconds(12));

            var vm = new DashboardViewModel(store, () => now);
            Assert.Equal(2, vm.Rows.Count);
            Assert.Equal("Budget.xlsx", vm.Rows[0].WhatWasOnScreen);
            Assert.True(vm.Rows[1].IsBurst);
            Assert.Equal(3, vm.Rows[1].Children.Count);
            Assert.Contains("Quick switches", vm.Rows[1].WhatWasOnScreen);
        }
        finally
        {
            Cleanup(dbPath);
        }
    }

    [Fact]
    public void Hour_view_lists_hours_with_apps_longest_first()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"dash-{Guid.NewGuid():N}.db");
        try
        {
            using var store = new ActivityStore(dbPath);
            var now = new DateTime(2026, 9, 17, 11, 0, 0);
            store.RecordWindow(new WindowSnapshot("Sheet", "c", 1, "EXCEL.EXE"), new DateTime(2026, 9, 17, 9, 0, 0));
            store.RecordWindow(new WindowSnapshot("Mail", "c", 2, "OUTLOOK.EXE"), new DateTime(2026, 9, 17, 9, 20, 0));
            store.RecordWindow(new WindowSnapshot("Doc", "c", 3, "WINWORD.EXE"), new DateTime(2026, 9, 17, 10, 0, 0));

            var vm = new DashboardViewModel(store, () => now) { ShowHours = true };
            Assert.Equal("Today by hour", vm.Heading);
            Assert.Equal(2, vm.HourRows.Count);
            Assert.Equal("10 AM", vm.HourRows[0].Label);
            Assert.Equal("9 AM", vm.HourRows[1].Label);
            Assert.Equal(["Outlook", "Excel"], vm.HourRows[1].Segments.Select(s => s.Name).ToList());
            Assert.True(vm.HourRows[1].Segments[0].Share > vm.HourRows[1].Segments[1].Share);
        }
        finally
        {
            Cleanup(dbPath);
        }
    }

    private static void Cleanup(string dbPath)
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(dbPath))
        {
            try { File.Delete(dbPath); } catch (IOException) { }
        }
    }
}
