using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using GameLauncher.Models;
using GameLauncher.Services;
using GameLauncher.ViewModels;

namespace GameLauncher.Tests;

[CollectionDefinition("Bahasa", DisableParallelization = true)] // bahasa berlaku untuk seluruh app
public class LanguageCollection;

[Collection("Bahasa")]
public sealed class LanguageTests : IDisposable
{
    public void Dispose() => L.Use(L.Default);

    [Fact]
    public void EveryTextInTheApp_IsTranslated()
    {
        var used = UsedTexts();
        Assert.True(used.Count > 100, $"hanya {used.Count} teks yang terbaca");
        foreach (var (code, _) in L.Languages.Where(l => l.Code != L.Default))
        {
            var words = L.WordsFor(code);
            Assert.Empty(used.Except(words.Keys));
            Assert.Empty(words.Keys.Except(used)); // terjemahan basi
            Assert.All(words, w => Assert.Equal(Slots(w.Key), Slots(w.Value)));
        }
    }

    [Fact]
    public void NoTextBypassesTranslation()
    {
        var xaml = Sources("*.xaml").SelectMany(s => Regex.Matches(s, @"\b(?:Text|Content|Title|ToolTip|Header|AutomationProperties\.Name)=""([^""{&]+)""").Select(m => m.Groups[1].Value));
        Assert.Empty(xaml.Except(["Kim Launcher", "Play", "Background", "Logo"]));
    }

    [Fact]
    public void Use_SwitchesTextsAndFormats()
    {
        var game = new GameViewModel(new GameEntry { Playtime = TimeSpan.FromMinutes(90), LastPlayed = new DateTime(2026, 8, 5, 9, 7, 0) });
        Assert.Equal(("1 jam 30 menit", "5 Agustus 2026, 09.07"), (game.PlaytimeText, game.LastPlayedText));
        L.Use("en");
        Assert.Equal(("1 h 30 min", "5 August 2026, 09:07"), (game.PlaytimeText, game.LastPlayedText));
        L.Use("xx");
        Assert.Equal("1 jam 30 menit", game.PlaytimeText);
    }

    [Fact]
    public void Store_RemembersLanguage_AndIgnoresBadFiles()
    {
        using var t = new TempDir();
        var store = new ChoiceStore(t.At("data"), "language", "id", "en");
        Assert.Equal("id", store.Load());
        store.Save("en");
        Assert.Equal("en", store.Load());
        File.WriteAllText(t.At(@"data\language.txt"), "ngawur");
        Assert.Equal("id", store.Load());
    }

    [Fact]
    public void Skin_OnlyOverridesValuesThatExist()
    {
        static string[] Keys(string file) => [.. Sources(file).SelectMany(s => Regex.Matches(s, @"x:Key=""(\w+)""").Select(m => m.Groups[1].Value))];
        Assert.NotEmpty(Keys("Genshin.xaml"));
        Assert.Empty(Keys("Genshin.xaml").Except(Keys("Dark.xaml")));
    }

    private static HashSet<string> UsedTexts() =>
    [
        .. Sources("*.cs").SelectMany(s => Regex.Matches(s, @"\bT\(\s*""((?:[^""\\]|\\.)*)""").Select(m => Regex.Unescape(m.Groups[1].Value))),
        .. Sources("*.xaml").SelectMany(s => Regex.Matches(s, @"\{v:T '([^']*)'\}").Select(m => m.Groups[1].Value)),
    ];

    private static string Slots(string text) => string.Join(",", Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Distinct().Order());

    private static IEnumerable<string> Sources(string pattern, [CallerFilePath] string here = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, @"..\..\src\GameLauncher"));
        return Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\")).Select(File.ReadAllText);
    }
}
