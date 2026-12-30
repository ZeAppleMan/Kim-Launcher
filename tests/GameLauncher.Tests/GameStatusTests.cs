using System.IO;
using System.Windows.Media.Imaging;
using GameLauncher.Models;
using GameLauncher.ViewModels;
using GameLauncher.Views;

namespace GameLauncher.Tests;

[Collection("Bahasa")]
public class GameStatusTests
{
    private static readonly string Notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    [Fact]
    public void OfficialLauncherGame_OnUnpluggedDrive_IsNotReady()
    {
        var drive = Enumerable.Range('D', 23).Select(c => $"{(char)c}:").Reverse().First(d => !Directory.Exists(d + "\\"));
        var game = new GameViewModel(new GameEntry { Mode = LaunchMode.OfficialLauncher, LauncherPath = Notepad, ExePath = drive + @"\Game\g.exe" });
        game.Update(false);
        Assert.Equal((GameState.NotFound, $"Drive {drive} tidak terhubung"), (game.State, game.StatusText));
    }

    [Fact]
    public void OfficialLauncherGame_WithoutExe_StaysReady()
    {
        var game = new GameViewModel(new GameEntry { Mode = LaunchMode.OfficialLauncher, LauncherPath = Notepad });
        game.Update(false);
        Assert.Equal(GameState.Ready, game.State);
    }

    [Fact]
    public void ExeComesBack_IconIsRefreshed()
    {
        using var t = new TempDir();
        var game = new GameViewModel(new GameEntry { ExePath = t.At("g.exe") });
        game.Update(false);
        var changed = new List<string?>();
        game.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        game.Update(false);
        Assert.DoesNotContain(nameof(game.ExePath), changed);
        t.File("g.exe");
        game.Update(false);
        Assert.Contains(nameof(game.ExePath), changed);
    }

    [Fact]
    public void Icon_IsRememberedWhenExeDisappears()
    {
        using var t = new TempDir();
        var exe = t.At("g.exe");
        File.Copy(Notepad, exe);
        var icons = new ExeIcons(t.At("icons"));
        Assert.NotNull(icons.Load(exe));
        File.Delete(exe);
        var remembered = Assert.IsAssignableFrom<BitmapSource>(new ExeIcons(t.At("icons")).Load(exe));
        Assert.True(remembered.PixelWidth > 0);
        Assert.Null(icons.Load(t.At("lain.exe")));
        Assert.Null(icons.Load(""));
    }
}
