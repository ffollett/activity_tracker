using System.Diagnostics;
using System.IO;
using ActivityTracker.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Microsoft.Data.Sqlite;

namespace ActivityTracker.Tests;

[Collection("LiveApp")]
public class LocalAppTests
{
    private static string AppExePath()
    {
        var fromTestOutput = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..",
            "ActivityTracker.App", "bin", "Debug", "net10.0-windows",
            "ActivityTracker.exe"));
        if (File.Exists(fromTestOutput))
        {
            return fromTestOutput;
        }

        throw new FileNotFoundException("Build ActivityTracker.App before running live tests.", fromTestOutput);
    }

    [Fact]
    public void Real_window_probe_writes_at_least_one_row_to_sqlite()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"live-probe-{Guid.NewGuid():N}.db");
        try
        {
            using var store = new ActivityStore(dbPath);
            var watcher = new WindowWatcher(store, new Win32WindowProbe(), new SystemClock(), TimeSpan.Zero);
            watcher.Poll();
            Assert.True(store.Count() >= 1, "Foreground window should be recorded on the first poll.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            TryDelete(dbPath);
        }
    }

    [Fact]
    public async Task Running_app_writes_records_checked_every_minute()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"live-app-{Guid.NewGuid():N}.db");
        var process = StartApp(dbPath, pollMs: 1000);
        try
        {
            var counts = new List<int>();
            for (var minute = 0; minute < 2; minute++)
            {
                if (minute > 0)
                {
                    await Task.Delay(TimeSpan.FromMinutes(1));
                }
                else
                {
                    await Task.Delay(TimeSpan.FromSeconds(8));
                }

                counts.Add(ReadCount(dbPath));
            }

            Assert.True(counts[0] >= 1,
                $"Expected at least one row after the app started. Counts={string.Join(",", counts)} db={dbPath}");
            Assert.True(counts[1] >= counts[0],
                $"Row count should not drop after a minute of tracking. Counts={string.Join(",", counts)}");
        }
        finally
        {
            Kill(process);
            SqliteConnection.ClearAllPools();
            TryDelete(dbPath);
        }
    }

    [Fact]
    public async Task Dashboard_shows_plain_language_controls_and_saves_a_note()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"live-ui-{Guid.NewGuid():N}.db");
        using (var seed = new ActivityStore(dbPath))
        {
            seed.RecordWindow(
                new WindowSnapshot("Weekly status.docx", "OpusApp", 11, "WINWORD.EXE"),
                DateTime.Now.AddMinutes(-12));
        }

        var process = StartApp(dbPath, pollMs: 5000);
        try
        {
            using var automation = new UIA3Automation();
            var app = await WaitForFlaUiApp(process, TimeSpan.FromSeconds(20));
            var window = await WaitForMainWindow(app, automation, TimeSpan.FromSeconds(20));

            var heading = window.FindFirstDescendant(cf => cf.ByAutomationId("HeadingText"))?.AsLabel()?.Text
                          ?? window.FindFirstDescendant(cf => cf.ByAutomationId("HeadingText"))?.Name;
            Assert.False(string.IsNullOrWhiteSpace(heading));
            Assert.Contains("Today", heading, StringComparison.OrdinalIgnoreCase);

            var search = window.FindFirstDescendant(cf => cf.ByAutomationId("SearchBox"))?.AsTextBox();
            Assert.NotNull(search);

            var grid = window.FindFirstDescendant(cf => cf.ByAutomationId("ActivityGrid"));
            Assert.NotNull(grid);

            var note = window.FindFirstDescendant(cf => cf.ByAutomationId("NoteBox"))?.AsTextBox();
            Assert.NotNull(note);
            note!.Text = "Drafted the weekly status for the client";

            var save = window.FindFirstDescendant(cf => cf.ByAutomationId("SaveNoteButton"))?.AsButton();
            Assert.NotNull(save);
            save!.Invoke();

            await Task.Delay(1000);
            using var store = new ActivityStore(dbPath);
            Assert.Contains(store.ListRecent(20), r => r.Note.Contains("weekly status", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Kill(process);
            SqliteConnection.ClearAllPools();
            TryDelete(dbPath);
        }
    }

    private static Process StartApp(string dbPath, int pollMs)
    {
        var exe = AppExePath();
        var start = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = $"--db \"{dbPath}\" --poll-ms {pollMs}",
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false
        };
        var process = Process.Start(start);
        Assert.NotNull(process);
        return process!;
    }

    private static async Task<FlaUI.Core.Application> WaitForFlaUiApp(Process process, TimeSpan timeout)
    {
        var stop = DateTime.UtcNow + timeout;
        Exception? last = null;
        while (DateTime.UtcNow < stop)
        {
            try
            {
                if (process.HasExited)
                {
                    throw new InvalidOperationException($"App exited early with code {process.ExitCode}.");
                }

                return FlaUI.Core.Application.Attach(process.Id);
            }
            catch (Exception ex)
            {
                last = ex;
                await Task.Delay(250);
            }
        }

        throw new TimeoutException($"Could not attach to Activity Tracker. {last}");
    }

    private static async Task<Window> WaitForMainWindow(FlaUI.Core.Application app, UIA3Automation automation, TimeSpan timeout)
    {
        var stop = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < stop)
        {
            var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(2));
            if (window != null)
            {
                return window;
            }

            await Task.Delay(250);
        }

        throw new TimeoutException("Dashboard window did not appear.");
    }

    private static int ReadCount(string dbPath)
    {
        if (!File.Exists(dbPath))
        {
            return 0;
        }

        using var connection = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM windowtracking;";
        try
        {
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
        catch (SqliteException)
        {
            return 0;
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch
        {
            // ignored
        }
    }

    private static void TryDelete(string dbPath)
    {
        foreach (var path in new[] { dbPath, dbPath + "-wal", dbPath + "-shm" })
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
        }
    }
}

[CollectionDefinition("LiveApp", DisableParallelization = true)]
public sealed class LiveAppCollection;
