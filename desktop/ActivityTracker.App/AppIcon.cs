using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ActivityTracker.App;

internal static class AppIcon
{
    public const string PackUri = "pack://application:,,,/Assets/app.ico";

    public static ImageSource? TryLoad()
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(PackUri);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }
}
