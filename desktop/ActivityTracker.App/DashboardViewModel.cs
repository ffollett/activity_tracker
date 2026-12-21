using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using ActivityTracker.Core;

namespace ActivityTracker.App;

public sealed class ActivityRow
{
    public long Id { get; init; }
    public string StartedAt { get; init; } = "";
    public string TimeSpent { get; init; } = "";
    public string App { get; init; } = "";
    public string WhatWasOnScreen { get; init; } = "";
    public string YourNote { get; init; } = "";
    public bool IsBurst { get; init; }
    public IReadOnlyList<ActivityRow> Children { get; init; } = [];
    public bool HasChildren => IsBurst && Children.Count > 0;
}

public sealed class AppBarSegment
{
    public string Name { get; init; } = "";
    public string DurationLabel { get; init; } = "";
    public double Share { get; init; }
    public Brush Fill { get; init; } = Brushes.Gray;
}

public sealed class HourRow
{
    public DateTime HourStart { get; init; }
    public string Label { get; init; } = "";
    public string TotalLabel { get; init; } = "";
    public IReadOnlyList<AppBarSegment> Segments { get; init; } = [];
}

public sealed class DashboardViewModel : INotifyPropertyChanged
{
    private static readonly Color[] BarPalette =
    [
        Color.FromRgb(47, 93, 80),
        Color.FromRgb(61, 107, 153),
        Color.FromRgb(196, 163, 90),
        Color.FromRgb(139, 90, 60),
        Color.FromRgb(91, 103, 117),
        Color.FromRgb(107, 76, 122)
    ];

    private readonly ActivityStore _store;
    private readonly Func<DateTime> _now;
    private string _searchText = "";
    private bool _todayOnly = true;
    private bool _showHours;
    private ActivityRow? _selected;
    private string _draftNote = "";
    private string _status = "Tracking is on. Leave this running while you work.";

    public DashboardViewModel(ActivityStore store, Func<DateTime>? now = null)
    {
        _store = store;
        _now = now ?? (() => DateTime.Now);
        Refresh();
    }

    public ObservableCollection<ActivityRow> Rows { get; } = [];
    public ObservableCollection<HourRow> HourRows { get; } = [];

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value))
            {
                Refresh();
            }
        }
    }

    public bool TodayOnly
    {
        get => _todayOnly;
        set
        {
            if (Set(ref _todayOnly, value))
            {
                Refresh();
            }
        }
    }

    public bool ShowHours
    {
        get => _showHours;
        set
        {
            if (Set(ref _showHours, value))
            {
                OnPropertyChanged(nameof(ShowList));
                OnPropertyChanged(nameof(Heading));
                OnPropertyChanged(nameof(EmptyMessage));
                OnPropertyChanged(nameof(NotesEnabled));
            }
        }
    }

    public bool ShowList => !_showHours;

    public bool NotesEnabled => ShowList && Selected is { IsBurst: false };

    public ActivityRow? Selected
    {
        get => _selected;
        set
        {
            if (Set(ref _selected, value))
            {
                DraftNote = value is { IsBurst: false } ? value.YourNote : "";
                OnPropertyChanged(nameof(NotesEnabled));
                if (value is { IsBurst: true })
                {
                    Status = "Select a window inside Quick switches to add a note.";
                }
            }
        }
    }

    public string DraftNote
    {
        get => _draftNote;
        set => Set(ref _draftNote, value);
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public string Heading =>
        ShowHours
            ? (TodayOnly ? "Today by hour" : "By hour")
            : (TodayOnly ? "Today" : "Everything");

    public string EmptyMessage
    {
        get
        {
            if (ShowHours)
            {
                return HourRows.Count == 0
                    ? "Nothing here yet. Keep the tracker running and switch between apps — your day will show up here."
                    : "";
            }

            return Rows.Count == 0
                ? "Nothing here yet. Keep the tracker running and switch between apps — your day will show up here."
                : "";
        }
    }

    public void SaveNote()
    {
        if (Selected is null || Selected.IsBurst)
        {
            return;
        }

        _store.SaveNote(Selected.Id, DraftNote);
        Status = "Saved your note.";
        Refresh();
    }

    public void Refresh()
    {
        var now = _now();
        var records = (TodayOnly
                ? _store.ListForDay(now.Date, now)
                : _store.ListRecent(500, now))
            .ToList();

        var needle = SearchText.Trim();
        IEnumerable<ActivityRecord> matched = records;
        if (needle.Length > 0)
        {
            matched = records.Where(r =>
                r.Title.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                r.ExecutableName.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                r.Note.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        var selectedId = Selected?.Id;
        Rows.Clear();
        var entries = TimelineCollapser.Collapse(matched)
            .Reverse()
            .ToList();
        foreach (var entry in entries)
        {
            Rows.Add(ToRow(entry));
        }

        HourRows.Clear();
        foreach (var slice in HourBreakdown.From(matched).Reverse())
        {
            HourRows.Add(ToHourRow(slice));
        }

        Selected = selectedId is long id
            ? FindRow(id)
            : Rows.FirstOrDefault();
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(EmptyMessage));
        OnPropertyChanged(nameof(NotesEnabled));
    }

    private ActivityRow? FindRow(long id)
    {
        foreach (var row in Rows)
        {
            if (row.Id == id)
            {
                return row;
            }

            var child = row.Children.FirstOrDefault(c => c.Id == id);
            if (child != null)
            {
                return child;
            }
        }

        return null;
    }

    private static ActivityRow ToRow(TimelineEntry entry)
    {
        if (!entry.IsBurst)
        {
            return ToRow(entry.Records[0]);
        }

        return new ActivityRow
        {
            Id = entry.Records[0].Id,
            StartedAt = entry.Start.ToString("h:mm tt"),
            TimeSpent = DurationFormatter.ForPeople(entry.TotalDuration),
            App = "Several",
            WhatWasOnScreen = $"Quick switches · {entry.Records.Count} windows",
            YourNote = "",
            IsBurst = true,
            Children = entry.Records.Select(ToRow).ToList()
        };
    }

    private static ActivityRow ToRow(ActivityRecord record) => new()
    {
        Id = record.Id,
        StartedAt = record.Start.ToString("h:mm tt"),
        TimeSpent = DurationFormatter.ForPeople(record.Duration),
        App = FriendlyAppName(record.ExecutableName),
        WhatWasOnScreen = record.Title,
        YourNote = record.Note
    };

    private static HourRow ToHourRow(HourSlice slice)
    {
        var totalTicks = Math.Max(1, slice.Total.Ticks);
        var segments = new List<AppBarSegment>();
        var i = 0;
        foreach (var app in slice.Apps)
        {
            var color = BarPalette[i % BarPalette.Length];
            i++;
            segments.Add(new AppBarSegment
            {
                Name = FriendlyAppName(app.ExecutableName),
                DurationLabel = DurationFormatter.ForPeople(app.Duration),
                Share = app.Duration.Ticks / (double)totalTicks,
                Fill = new SolidColorBrush(color)
            });
        }

        return new HourRow
        {
            HourStart = slice.HourStart,
            Label = slice.HourStart.ToString("h tt"),
            TotalLabel = DurationFormatter.ForPeople(slice.Total),
            Segments = segments
        };
    }

    internal static string FriendlyAppName(string executable)
    {
        if (string.IsNullOrWhiteSpace(executable))
        {
            return "Unknown app";
        }

        var name = Path.GetFileNameWithoutExtension(executable);
        return name.Replace(".exe", "", StringComparison.OrdinalIgnoreCase) switch
        {
            "EXCEL" => "Excel",
            "WINWORD" => "Word",
            "OUTLOOK" => "Outlook",
            "POWERPNT" => "PowerPoint",
            "ms-teams" => "Teams",
            "chrome" => "Chrome",
            "firefox" => "Firefox",
            "Code" => "VS Code",
            "Cursor" => "Cursor",
            _ => name
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
