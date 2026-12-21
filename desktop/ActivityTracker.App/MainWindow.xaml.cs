using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ActivityTracker.App;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _refreshTimer;

    public MainWindow(DashboardViewModel viewModel)
    {
        InitializeComponent();
        if (AppIcon.TryLoad() is { } icon)
        {
            Icon = icon;
        }
        DataContext = viewModel;
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _refreshTimer.Tick += (_, _) => viewModel.Refresh();
        _refreshTimer.Start();
        Closing += (_, args) =>
        {
            args.Cancel = true;
            Hide();
        };
    }

    private void OnSaveNote(object sender, RoutedEventArgs e)
    {
        if (DataContext is DashboardViewModel vm)
        {
            vm.SaveNote();
        }
    }

    private void OnShowList(object sender, RoutedEventArgs e)
    {
        if (DataContext is DashboardViewModel vm)
        {
            vm.ShowHours = false;
        }
    }

    private void OnShowHours(object sender, RoutedEventArgs e)
    {
        if (DataContext is DashboardViewModel vm)
        {
            vm.ShowHours = true;
        }
    }

    private void OnBurstChildSelected(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is DashboardViewModel vm && sender is DataGrid grid && grid.SelectedItem is ActivityRow row)
        {
            vm.Selected = row;
        }
    }
}
