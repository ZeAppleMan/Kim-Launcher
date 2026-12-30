using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;
using GameLauncher.ViewModels;

namespace GameLauncher.Tests;

public sealed class GameUpdatesTests : IDisposable
{
    private readonly TempDir _t = new();
    public void Dispose() => _t.Dispose();

    [Theory]
    [InlineData("genshin", """{"data":{"game_branches":[{"main":{"tag":"7.3.0"},"pre_download":null}]}}""", "7.3.0")]
    [InlineData("endfield", """{"action":1,"version":"1.7.2","pkg":{}}""", "1.7.2")]
    [InlineData("endfield", """{"version":"<b>ngawur</b>"}""", null)]
    public void ParseLatest_ReadsTheOfficialReply(string id, string json, string? expected) =>
        Assert.Equal(expected, GameUpdates.ParseLatest(id, json));

    [Fact]
    public async Task LatestAsync_UnknownGame_HasNoVersion() => Assert.Null(await GameUpdates.LatestAsync("silver-palace"));

    [Theory]
    [InlineData("7.2.0", "7.3.0", "Ada update 7.3.0", "7.2.0, terbaru 7.3.0", "Update")]
    [InlineData("7.9.0", "7.10.0", "Ada update 7.10.0", "7.9.0, terbaru 7.10.0", "Update")]
    [InlineData("7.3.0", "7.3.0", "Siap", "7.3.0 (terbaru)", "Play")]
    [InlineData("7.4.0", "7.3.0", "Siap", "7.4.0 (terbaru)", "Play")]
    [InlineData(null, "7.3.0", "Siap", "Terbaru 7.3.0", "Play")]
    [InlineData("7.2.0", null, "Siap", null, "Play")]
    public void Game_ShowsUpdateOnlyWhenTheServerIsNewer(string? installed, string? latest, string status, string? version, string button)
    {
        var game = Game(installed);
        game.LatestVersion = latest;
        game.Update(running: false);
        Assert.Equal((status, version, button), (game.StatusText, game.VersionText, game.PlayText));
    }

    [Fact]
    public void Game_NoticesWhenTheLauncherFinishesUpdating()
    {
        var game = Game("7.2.0");
        game.LatestVersion = "7.3.0";
        game.Update(running: false);
        File.WriteAllText(_t.At(@"game\config.ini"), "[General]\r\ngame_version=7.3.0\r\n");
        game.Update(running: false);
        Assert.Equal("Siap", game.StatusText);
    }

    [Theory]
    [InlineData("public.app-category.games\0\0\u0005\0\0\01.7.1\0\0\0", "1.7.1")]
    [InlineData("public.app-category.games\u0003\0\0\01.0\0\u0003\0\0\01.0\0\u0005\0\0\01.0.0", "1.0.0")] // nomor build ikut tertulis di depannya
    [InlineData("2021.3.34f5", null)] // versi Unity, bukan versi game
    public void Endfield_ReadsTheVersionInsideTheUnityFile(string content, string? expected)
    {
        var exe = _t.File(@"ef\Endfield.exe");
        Assert.Null(GameUpdates.Installed("endfield", exe));
        File.WriteAllText(_t.File(@"ef\Endfield_Data\globalgamemanagers"), content, System.Text.Encoding.Latin1);
        Assert.Equal(expected, GameUpdates.Installed("endfield", exe));
    }

    [Theory]
    [InlineData("7.2.0", true, "launcher.exe")]
    [InlineData("7.3.0", true, "GenshinImpact.exe")]
    [InlineData("7.2.0", false, "GenshinImpact.exe")]
    public async Task Play_OpensTheLauncherWhileAnUpdateIsWaiting(string installed, bool hasLauncher, string opened)
    {
        var entry = Game(installed).Entry;
        entry.LauncherPath = hasLauncher ? _t.File("launcher.exe") : null;
        entry.RootPath = _t.At("game");
        var store = new GameStore(_t.At("data"));
        store.Save([entry]);
        var started = new List<string>();
        var vm = new MainViewModel(store, new GameDetector([], (_, _) => null),
            new GameRunner(i => { started.Add(Path.GetFileName(i.FileName)); return null; }, _ => false, _ => false), _ => null, () => null, _ => true);
        vm.Refresh(DateTimeOffset.Now);
        await vm.CheckUpdatesAsync(_ => Task.FromResult<string?>("7.3.0"));
        vm.PlayCommand.Execute(null);
        Assert.Equal([opened], started);
    }

    [Fact]
    public async Task CheckUpdates_FillsEachGame()
    {
        var store = new GameStore(_t.At("data"));
        store.Save([new GameEntry { Id = "genshin", Name = "a" }, new GameEntry { Id = "lain", Name = "b" }]);
        var vm = new MainViewModel(store, new GameDetector([], (_, _) => null), new GameRunner(_ => null, _ => false, _ => false), _ => null, () => null, _ => true);
        await vm.CheckUpdatesAsync(id => Task.FromResult(id == "genshin" ? "7.3.0" : null));
        await vm.CheckUpdatesAsync(_ => Task.FromResult<string?>(null)); // offline sebentar
        Assert.Equal(["Terbaru 7.3.0", null], vm.Games.Select(g => g.VersionText));
    }

    private GameViewModel Game(string? installed)
    {
        var exe = _t.File(@"game\GenshinImpact.exe");
        if (installed is not null) File.WriteAllText(_t.At(@"game\config.ini"), $"[General]\r\ngame_version={installed}\r\nchannel=1\r\n");
        return new GameViewModel(new GameEntry { Id = "genshin", Name = "Genshin Impact", ExePath = exe, LauncherPath = exe });
    }
}
