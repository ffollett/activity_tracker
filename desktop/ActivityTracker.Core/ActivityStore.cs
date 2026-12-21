namespace ActivityTracker.Core;

public sealed record WindowSnapshot(
    string Title,
    string WindowClass,
    int ProcessId,
    string ExecutableName);

public sealed record ActivityRecord(
    long Id,
    string Title,
    DateTime Start,
    string WindowClass,
    int ProcessId,
    string ExecutableName,
    string Note,
    TimeSpan Duration);

public sealed class ActivityStore : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;

    public ActivityStore(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={databasePath};Pooling=False");
        _connection.Open();
        EnsureSchema();
    }

    public void RecordWindow(WindowSnapshot snapshot, DateTime start)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO windowtracking(title, start, window_class, pid, exe_name, note)
            VALUES ($title, $start, $class, $pid, $exe, $note);
            """;
        cmd.Parameters.AddWithValue("$title", snapshot.Title);
        cmd.Parameters.AddWithValue("$start", start.ToString("o"));
        cmd.Parameters.AddWithValue("$class", snapshot.WindowClass);
        cmd.Parameters.AddWithValue("$pid", snapshot.ProcessId);
        cmd.Parameters.AddWithValue("$exe", snapshot.ExecutableName);
        cmd.Parameters.AddWithValue("$note", "");
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<ActivityRecord> ListRecent(int limit, DateTime? now = null)
    {
        var clock = now ?? DateTime.Now;
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, title, start, window_class, pid, exe_name, note
            FROM windowtracking
            ORDER BY start DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$limit", limit);

        var rows = new List<(long Id, string Title, DateTime Start, string Class, int Pid, string Exe, string Note)>();
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                rows.Add((
                    reader.GetInt64(0),
                    reader.GetString(1),
                    DateTime.Parse(reader.GetString(2)),
                    reader.IsDBNull(3) ? "" : reader.GetString(3),
                    reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                    reader.IsDBNull(5) ? "" : reader.GetString(5),
                    reader.IsDBNull(6) ? "" : reader.GetString(6)));
            }
        }

        // Durations need chronological neighbors; fetch a bit more context from the full table.
        var chronological = ListChronological(clock);
        var byId = chronological.ToDictionary(r => r.Id);

        return rows.Select(r =>
        {
            var duration = byId.TryGetValue(r.Id, out var full) ? full.Duration : TimeSpan.Zero;
            return new ActivityRecord(r.Id, r.Title, r.Start, r.Class, r.Pid, r.Exe, r.Note, duration);
        }).ToList();
    }

    public IReadOnlyList<ActivityRecord> ListForDay(DateTime day, DateTime? now = null)
    {
        var clock = now ?? DateTime.Now;
        var start = day.Date;
        var end = start.AddDays(1);
        return ListChronological(clock)
            .Where(r => r.Start >= start && r.Start < end)
            .OrderByDescending(r => r.Start)
            .ToList();
    }

    public IReadOnlyList<ActivityRecord> Search(string query, DateTime? now = null)
    {
        var clock = now ?? DateTime.Now;
        var needle = query.Trim();
        if (needle.Length == 0)
        {
            return ListChronological(clock).OrderByDescending(r => r.Start).ToList();
        }

        return ListChronological(clock)
            .Where(r =>
                r.Title.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                r.ExecutableName.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                r.Note.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.Start)
            .ToList();
    }

    public void SaveNote(long id, string note)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "UPDATE windowtracking SET note = $note WHERE id = $id;";
        cmd.Parameters.AddWithValue("$note", note ?? "");
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public int Count()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM windowtracking;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Dispose() => _connection.Dispose();

    private List<ActivityRecord> ListChronological(DateTime? now = null)
    {
        var clock = now ?? DateTime.Now;
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, title, start, window_class, pid, exe_name, note
            FROM windowtracking
            ORDER BY start ASC, id ASC;
            """;

        var rows = new List<(long Id, string Title, DateTime Start, string Class, int Pid, string Exe, string Note)>();
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                rows.Add((
                    reader.GetInt64(0),
                    reader.GetString(1),
                    DateTime.Parse(reader.GetString(2)),
                    reader.IsDBNull(3) ? "" : reader.GetString(3),
                    reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                    reader.IsDBNull(5) ? "" : reader.GetString(5),
                    reader.IsDBNull(6) ? "" : reader.GetString(6)));
            }
        }

        var result = new List<ActivityRecord>(rows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            var end = i + 1 < rows.Count ? rows[i + 1].Start : clock;
            var duration = end - rows[i].Start;
            if (duration < TimeSpan.Zero)
            {
                duration = TimeSpan.Zero;
            }

            result.Add(new ActivityRecord(
                rows[i].Id,
                rows[i].Title,
                rows[i].Start,
                rows[i].Class,
                rows[i].Pid,
                rows[i].Exe,
                rows[i].Note,
                duration));
        }

        return result;
    }

    private void EnsureSchema()
    {
        using (var cmd = _connection.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS windowtracking(
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    title TEXT,
                    start TEXT,
                    window_class TEXT,
                    pid INTEGER,
                    exe_name TEXT,
                    note TEXT DEFAULT ''
                );
                """;
            cmd.ExecuteNonQuery();
        }

        EnsureColumn("window_class", "TEXT DEFAULT ''");
        EnsureColumn("pid", "INTEGER DEFAULT 0");
        EnsureColumn("exe_name", "TEXT DEFAULT ''");
        EnsureColumn("note", "TEXT DEFAULT ''");
    }

    private void EnsureColumn(string name, string sqlType)
    {
        using var info = _connection.CreateCommand();
        info.CommandText = "PRAGMA table_info(windowtracking);";
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var reader = info.ExecuteReader())
        {
            while (reader.Read())
            {
                names.Add(reader.GetString(1));
            }
        }

        if (names.Contains(name))
        {
            return;
        }

        using var alter = _connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE windowtracking ADD COLUMN {name} {sqlType};";
        alter.ExecuteNonQuery();
    }
}
