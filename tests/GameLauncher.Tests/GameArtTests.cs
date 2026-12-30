using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;
using GameLauncher.ViewModels;

namespace GameLauncher.Tests;

[Collection("Bahasa")]
public sealed class GameArtTests : IDisposable
{
    private readonly TempDir _t = new();
    private readonly GameArt _art;

    public GameArtTests()
    {
        _art = new GameArt(_t.At("Steam"), _t.At("SP"));
        _t.File(@"Lib\steamapps\appmanifest_1.acf", "\"AppState\"\n{\n\t\"appid\"\t\t\"1\"\n\t\"installdir\"\t\t\"Lain\"\n}");
        _t.File(@"Lib\steamapps\appmanifest_22.acf", "\"AppState\"\n{\n\t\"appid\"\t\t\"22\"\n\t\"installdir\"\t\t\"Hollow Knight\"\n}");
    }

    public void Dispose() => _t.Dispose();

    private GameEntry Game(string exe = @"Lib\SteamApps\common\hollow knight\bin\hk.exe") => new() { Id = "x", ExePath = _t.At(exe) };

    [Fact]
    public void Steam_UsesNewestHeroOfThatGame()
    {
        _t.File(@"Steam\appcache\librarycache\1\library_hero.jpg");
        _t.File(@"Steam\appcache\librarycache\22\b\library_hero_blur.jpg");
        File.SetLastWriteTimeUtc(_t.File(@"Steam\appcache\librarycache\22\a\library_hero.jpg"), DateTime.UtcNow.AddDays(-1));
        var newest = _t.File(@"Steam\appcache\librarycache\22\b\library_hero.jpg");
        Assert.Equal(newest, _art.Find(Game()));
    }

    [Fact]
    public void NoArt_ReturnsNull()
    {
        Assert.Null(_art.Find(Game())); // Steam belum menyimpan gambarnya
        Assert.Null(_art.Find(Game(@"Lib\steamapps\common\Dihapus\g.exe")));
        Assert.Null(_art.Find(Game(@"Hilang\steamapps\common\Game\g.exe")));
        Assert.Null(_art.Find(Game("biasa.exe")));
        Assert.Null(_art.Find(new GameEntry { Id = "genshin" }));
        Assert.Null(_art.Find(new GameEntry { Id = "silver-palace" }));
    }

    [Theory]
    [InlineData(true, "22")]
    [InlineData(false, null)] // tanpa folder penghubung Steam tidak bisa membukanya lagi
    public void Steam_IsRememberedAfterMove(bool linked, string? expected)
    {
        var game = Game(@"Lib\steamapps\common\Hollow Knight\hk.exe");
        game.RootPath = _t.At(@"Lib\steamapps\common\Hollow Knight");
        if (linked) _t.Dir(@"Lib\steamapps\common\Hollow Knight");
        game.MoveRoot(game.RootPath, _t.At("H"));
        Assert.Equal((_t.At(@"H\hk.exe"), expected), (game.ExePath, SteamGame.AppId(game)));

        game.UseExe(_t.At(@"Lain\x.exe"));
        Assert.Null(SteamGame.AppId(game));
    }

    [Fact]
    public void SilverPalace_UsesLargestPictureInCurrentLanguage()
    {
        const string assets = @"SP\template\localization\id_ID\assets\";
        _t.File(assets + "kecil.jpg");
        _t.File(assets + @"carousel\iklan.jpg", new string('x', 99));
        var background = _t.File(assets + "latar.jpg", "xxxx");
        Assert.Equal(background, _art.Find(new GameEntry { Id = "silver-palace" }));
    }

    [Fact]
    public void Background_ChosenByUser_BeatsAutomaticOne()
    {
        var game = new GameViewModel(new GameEntry { BackgroundPath = @"C:\a.png" }, _ => @"C:\auto.jpg");
        Assert.Equal(@"C:\a.png", game.BackgroundPath);
        game.Entry.BackgroundPath = null;
        Assert.Equal(@"C:\auto.jpg", game.BackgroundPath);
    }
}
