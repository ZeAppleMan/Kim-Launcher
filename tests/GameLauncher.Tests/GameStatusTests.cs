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
        Assert.DoesNotContain(nameof(game.IconSource), changed);
        t.File("g.exe");
        game.Update(false);
        Assert.Contains(nameof(game.IconSource), changed);
    }

    [Fact]
    public void Icon_IsRememberedWhenExeDisappears()
    {
        using var t = new TempDir();
        var exe = t.At("g.exe");
        File.Copy(Notepad, exe);
        var icons = new GameIcons(t.At("icons"));
        Assert.NotNull(icons.Load(exe));
        File.Delete(exe);
        var remembered = Assert.IsAssignableFrom<BitmapSource>(new GameIcons(t.At("icons")).Load(exe));
        Assert.True(remembered.PixelWidth > 0);
        Assert.Null(icons.Load(t.At("lain.exe")));
        Assert.Null(icons.Load(""));
    }

    [Fact]
    public void Logo_IsCroppedSquare_AndSurvivesDeletedFile()
    {
        using var t = new TempDir();
        var file = t.At("logo.png");
        // kiri merah, tengah hijau, kanan merah: yang dipakai bagian tengah
        var pixels = Enumerable.Range(0, 600 * 200).SelectMany(i => i % 600 is >= 200 and < 400 ? new byte[] { 0, 255, 0, 255 } : [0, 0, 255, 255]).ToArray();
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(600, 200, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, pixels, 2400)) } };
        using (var stream = File.Create(file)) png.Save(stream);

        var logo = new GameIcons(t.At("icons")).Load(file)!;
        Assert.Equal((128, 128), (logo.PixelWidth, logo.PixelHeight));
        var middle = new byte[4];
        foreach (var x in new[] { 4, 64, 123 })
        {
            logo.CopyPixels(new System.Windows.Int32Rect(x, 64, 1, 1), middle, 4, 0);
            Assert.True(middle[1] > 200 && middle[2] < 50, $"x={x}: {string.Join(",", middle)}");
        }

        File.Delete(file);
        Assert.NotNull(new GameIcons(t.At("icons")).Load(file));
    }

    [Fact]
    public void Logo_BadFile_IsRejected()
    {
        using var t = new TempDir();
        Assert.Null(new GameIcons(t.At("icons")).Load(t.File("rusak.png")));
    }
}
