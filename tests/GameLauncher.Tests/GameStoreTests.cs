using System.IO;
using System.Text.Json;
using GameLauncher.Models;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public class GameStoreTests
{
    [Fact]
    public void Load_NoFile_ReturnsNull()
    {
        using var t = new TempDir();
        Assert.Null(new GameStore(t.At("belum-ada")).Load());
    }

    [Fact]
    public void SaveThenLoad_KeepsAllFields()
    {
        using var t = new TempDir();
        var game = new GameEntry
        {
            Id = "genshin", Name = "Genshin Impact", ExePath = @"E:\a\g.exe", RootPath = @"E:\a",
            Arguments = "-x 1", ProcessName = "g", LauncherPath = @"C:\l.exe",
            LauncherArguments = "--game=1", BackgroundPath = @"C:\b.png",
            LauncherProcessNames = ["HYP", "X"], Mode = LaunchMode.OfficialLauncher, AutoPlay = true,
            Playtime = TimeSpan.FromMinutes(90),
            LastPlayed = new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.FromHours(7)),
        };
        var store = new GameStore(t.At("data"));

        store.Save([game]);

        var loaded = Assert.Single(store.Load()!);
        Assert.Equal(JsonSerializer.Serialize(game), JsonSerializer.Serialize(loaded));
        Assert.Equal(TimeSpan.FromMinutes(90), loaded.Playtime);
        Assert.Equal(LaunchMode.OfficialLauncher, loaded.Mode);
    }

    [Fact]
    public void Load_CorruptJson_BacksUpAndReturnsNull()
    {
        using var t = new TempDir();
        t.File("games.json", "{rusak");

        var store = new GameStore(t.Path);
        Assert.Null(store.Load());

        var backup = Assert.Single(Directory.GetFiles(t.Path, "games.json.corrupt-*"));
        Assert.Equal("{rusak", File.ReadAllText(backup));
        Assert.Equal(backup, store.CorruptBackup);
    }

    [Fact]
    public void Load_NullEntry_IsSkipped()
    {
        using var t = new TempDir();
        t.File("games.json", "[null]");
        Assert.Empty(new GameStore(t.Path).Load()!);
    }
}
