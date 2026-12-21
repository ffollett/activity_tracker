using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ActivityTracker.Core;
using Hardcodet.Wpf.TaskbarNotification;

namespace ActivityTracker.App;

public partial class App : System.Windows.Application
{
    internal static string DatabasePath { get; private set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ActivityTracker", "windows.db");

    internal static TimeSpan PollInterval { get; private set; } = TimeSpan.FromSeconds(3);

    private ActivityStore? _store;
    private CancellationTokenSource? _cts;
    private TaskbarIcon? _tray;
    private MainWindow? _window;

    private void OnAppStartup(object sender, StartupEventArgs e)
    {
        ParseArgs(e.Args);
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        _store = new ActivityStore(DatabasePath);
        _cts = new CancellationTokenSource();
        var watcher = new WindowWatcher(_store, new Win32WindowProbe(), new SystemClock(), PollInterval);
        _ = Task.Run(() => RunWatcher(watcher, _cts.Token));

        var vm = new DashboardViewModel(_store);
        _window = new MainWindow(vm);
        _window.Show();

        _tray = new TaskbarIcon
        {
            ToolTipText = "Activity Tracker is watching which app you’re in.",
            IconSource = AppIcon.TryLoad() ?? CreateTrayIcon(),
            Visibility = Visibility.Visible
        };
        _tray.TrayMouseDoubleClick += (_, _) =>
        {
            _window.Show();
            _window.Activate();
        };
        var menu = new System.Windows.Controls.ContextMenu();
        var open = new System.Windows.Controls.MenuItem { Header = "Open my day" };
        open.Click += (_, _) =>
        {
            _window.Show();
            _window.Activate();
        };
        var quit = new System.Windows.Controls.MenuItem { Header = "Stop tracking" };
        quit.Click += (_, _) => Shutdown();
        menu.Items.Add(open);
        menu.Items.Add(quit);
        _tray.ContextMenu = menu;
    }

    private void OnAppExit(object sender, ExitEventArgs e)
    {
        _cts?.Cancel();
        _tray?.Dispose();
        _store?.Dispose();
    }

    private static async Task RunWatcher(WindowWatcher watcher, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                watcher.Poll();
                await Task.Delay(watcher.PollInterval, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(watcher.PollInterval, CancellationToken.None);
            }
        }
    }

    private static void ParseArgs(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--db" && i + 1 < args.Length)
            {
                DatabasePath = args[++i];
            }
            else if (args[i] == "--poll-ms" && i + 1 < args.Length && int.TryParse(args[i + 1], out var ms))
            {
                PollInterval = TimeSpan.FromMilliseconds(Math.Max(200, ms));
                i++;
            }
        }
    }

    private static ImageSource CreateTrayIcon()
    {
        var visual = new System.Windows.Shapes.Ellipse
        {
            Width = 16,
            Height = 16,
            Fill = new SolidColorBrush(Color.FromRgb(47, 93, 80))
        };
        visual.Measure(new Size(16, 16));
        visual.Arrange(new Rect(0, 0, 16, 16));
        var bitmap = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
