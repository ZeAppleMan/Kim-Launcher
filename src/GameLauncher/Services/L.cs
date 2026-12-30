using System.ComponentModel;
using System.Globalization;

namespace GameLauncher.Services;

/// <summary>
/// Bahasa aplikasi. Teks Indonesia di kode menjadi kunci terjemahan, jadi bahasa baru cukup
/// satu kamus lagi. Tes memastikan tiap kamus lengkap.
/// </summary>
public sealed partial class L : INotifyPropertyChanged
{
    public const string Default = "id";
    public static readonly IReadOnlyList<(string Code, string Name)> Languages = [(Default, "Bahasa Indonesia"), ("en", "English")];

    private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Translations;

    // Di constructor, karena English ada di file lain dan urutan inisialisasi antar-file tidak pasti.
    static L() => Translations = new() { ["en"] = English };

    private L() { }

    public static L Current { get; } = new();

    /// <summary>Kode bahasa aktif. Tampilan mengikat ke sini supaya langsung berganti.</summary>
    public string Code { get; private set; } = Default;
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("id-ID");

    public event PropertyChangedEventHandler? PropertyChanged;

    public static bool IsKnown(string code) => Languages.Any(l => l.Code == code);

    public static void Use(string code)
    {
        Current.Code = IsKnown(code) ? code : Default;
        Culture = CultureInfo.GetCultureInfo(Current.Code == Default ? "id-ID" : "en-GB");
        Current.PropertyChanged?.Invoke(Current, new(nameof(Code)));
    }

    public static string T(string text, params object?[] args)
    {
        if (Translations.TryGetValue(Current.Code, out var words) && words.TryGetValue(text, out var translated)) text = translated;
        return args.Length == 0 ? text : string.Format(Culture, text, args);
    }

    public static IReadOnlyDictionary<string, string> WordsFor(string code) => Translations[code];
}
