using System.Windows;

namespace GameLauncher.Views;

/// <summary>Tampilan yang bisa dipilih. Selain bawaan, tiap skin adalah kamus yang menimpa nilai di Themes/Dark.xaml.</summary>
public static class Skin
{
    public const string Classic = "classic", Genshin = "genshin";
    public static readonly string[] Codes = [Classic, Genshin];

    public static string Current { get; private set; } = Classic;

    public static void Use(string code)
    {
        Current = code;
        var themes = Application.Current.Resources.MergedDictionaries;
        while (themes.Count > 1) themes.RemoveAt(1);
        if (code == Genshin) themes.Add(new ResourceDictionary { Source = new Uri($"/{typeof(Skin).Assembly.GetName().Name};component/Themes/Genshin.xaml", UriKind.Relative) });
    }
}
