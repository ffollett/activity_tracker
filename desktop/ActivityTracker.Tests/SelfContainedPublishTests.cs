using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ActivityTracker.Tests;

[Collection("LiveApp")]
public class SelfContainedPublishTests
{
    [Fact]
    public async Task Published_exe_includes_the_runtime_and_writes_to_the_database()
    {
        var dist = PublishSelfContained();
        var exe = Path.Combine(dist, "ActivityTracker.exe");
        Assert.True(File.Exists(exe), $"Expected {exe} after publish.");

        AssertDoesNotNeedInstalledDotNet(dist, exe);

        var dbPath = Path.Combine(Path.GetTempPath(), $"sc-{Guid.NewGuid():N}.db");
        var process = Process.Start(new ProcessStartInfo
        {
            FileName = exe,
            Arguments = $"--db \"{dbPath}\" --poll-ms 1000",
            WorkingDirectory = dist,
            UseShellExecute = false
        });
        Assert.NotNull(process);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10));
            if (process!.HasExited)
            {
                Assert.Fail($"Self-contained app exited early with code {process.ExitCode}.");
            }

            Assert.True(ReadCount(dbPath) >= 1,
                "Published app should record the foreground window without an installed .NET runtime.");
        }
        finally
        {
            try
            {
                if (!process!.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
            }
            catch
            {
                // ignored
            }

            SqliteConnection.ClearAllPools();
            TryDelete(dbPath);
        }
    }

    private static string PublishSelfContained()
    {
        var desktop = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var project = Path.Combine(desktop, "ActivityTracker.App", "ActivityTracker.App.csproj");
        var dist = Path.Combine(Path.GetTempPath(), $"at-pub-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dist);

        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"publish \"{project}\" -c Release -p:PublishProfile=Win64SelfContained -o \"{dist}\"",
            WorkingDirectory = desktop,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var publish = Process.Start(start)!;
        var stdout = publish.StandardOutput.ReadToEnd();
        var stderr = publish.StandardError.ReadToEnd();
        publish.WaitForExit();
        Assert.True(publish.ExitCode == 0, $"dotnet publish failed.\n{stdout}\n{stderr}");
        return dist;
    }

    private static void AssertDoesNotNeedInstalledDotNet(string dist, string exe)
    {
        var runtimeConfig = Directory.GetFiles(dist, "*.runtimeconfig.json").FirstOrDefault();
        if (runtimeConfig != null)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(runtimeConfig));
            var options = doc.RootElement.GetProperty("runtimeOptions");
            var hasIncluded = options.TryGetProperty("includedFrameworks", out var included)
                              && included.GetArrayLength() > 0;
            var frameworkDependent = options.TryGetProperty("framework", out _)
                                     || options.TryGetProperty("frameworks", out _);
            Assert.True(hasIncluded,
                "Publish must embed WindowsDesktop/NETCore (includedFrameworks), not rely on a machine runtime.");
            Assert.False(frameworkDependent && !hasIncluded,
                "Framework-dependent runtimeconfig.json would require coworkers to install .NET.");
        }

        var exeSize = new FileInfo(exe).Length;
        Assert.True(exeSize > 20 * 1024 * 1024,
            $"Self-contained single-file exe should include the runtime (size was {exeSize} bytes).");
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
