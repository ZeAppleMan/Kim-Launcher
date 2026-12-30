using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace GameLauncher.Views;

/// <summary>Ikon dari file .exe. Salinannya disimpan, supaya tetap tampil saat drive game dilepas.</summary>
public sealed class ExeIcons(string directory)
{
    public BitmapSource? Load(string path)
    {
        if (path.Length == 0) return null;
        var copy = Path.Combine(directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..16] + ".png");
        try
        {
            if (File.Exists(path) && Extract(path) is { } icon)
            {
                if (!File.Exists(copy) || File.GetLastWriteTimeUtc(copy) < File.GetLastWriteTimeUtc(path)) TrySave(icon, copy);
                return icon;
            }
            return File.Exists(copy) ? Read(copy) : null;
        }
        catch (Exception e) when (IsBadFile(e))
        {
            return null; // ikon hanya hiasan
        }
    }

    private void TrySave(BitmapSource icon, string copy)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(icon) } };
            using var file = File.Create(copy);
            png.Save(file);
        }
        catch (Exception e) when (IsBadFile(e)) { }
    }

    private static BitmapSource Read(string copy)
    {
        using var file = File.OpenRead(copy);
        var icon = BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        icon.Freeze();
        return icon;
    }

    private static BitmapSource? Extract(string path)
    {
        if (PrivateExtractIcons(path, 0, 96, 96, out var handle, out _, 1, 0) is 0 or uint.MaxValue || handle == 0) return null;
        try
        {
            var icon = Imaging.CreateBitmapSourceFromHIcon(handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            icon.Freeze();
            return icon;
        }
        finally { DestroyIcon(handle); }
    }

    private static bool IsBadFile(Exception e) =>
        e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or COMException;

    [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(string file, int index, int width, int height, out nint icon, out uint id, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);
}
