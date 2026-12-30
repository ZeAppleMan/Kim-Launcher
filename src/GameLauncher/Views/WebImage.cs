using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameLauncher.Services;

namespace GameLauncher.Views;

public static class WebImage
{
    /// <summary>null kalau gagal diunduh atau bukan gambar.</summary>
    public static async Task<ImageSource?> LoadAsync(string url)
    {
        try
        {
            using var stream = new MemoryStream(await GameUpdates.Http.GetByteArrayAsync(url));
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 576; // dua kali lebar kartunya, supaya tajam di layar 200%
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception) { return null; }
    }
}
