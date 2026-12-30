using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GameLauncher.Views;

public static class DarkTitleBar
{
    private const int UseImmersiveDarkMode = 20, CornerPreference = 33, CaptionColor = 35;
    private const int Round = 2, Panel = 0x231B17; // #171B23 dalam urutan BGR

    public static void Apply(Window window) => window.SourceInitialized += (_, _) =>
    {
        var handle = new WindowInteropHelper(window).Handle;
        // Windows 10 tidak mengenal dua yang terakhir dan mengabaikannya.
        foreach (var (attribute, value) in new[] { (UseImmersiveDarkMode, 1), (CornerPreference, Round), (CaptionColor, Panel) })
        {
            var copy = value;
            _ = DwmSetWindowAttribute(handle, attribute, ref copy, sizeof(int));
        }
    };

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
