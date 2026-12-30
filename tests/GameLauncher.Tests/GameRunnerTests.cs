using System.ComponentModel;
using System.Diagnostics;
using GameLauncher.Models;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public class GameRunnerTests
{
    private readonly List<ProcessStartInfo> _started = [];

    private GameRunner Runner(params string[] running) =>
        new(info => { _started.Add(info); return null; }, running.Contains);

    private static GameEntry Game(TempDir t) => new()
    {
        ExePath = t.File(@"game\g.exe"), Arguments = "-windowed", ProcessName = "g-shipping",
        LauncherPath = t.File(@"resmi\launcher.exe"), LauncherArguments = "--game=g",
        LauncherProcessNames = ["HYP"],
    };

    [Fact]
    public void Launch_Direct_UsesShellExecuteAndExeFolder()
    {
        using var t = new TempDir();
        Assert.Equal(LaunchResult.Started, Runner().Launch(Game(t)));

        var info = Assert.Single(_started);
        Assert.True(info.UseShellExecute);
        Assert.Equal(t.At(@"game\g.exe"), info.FileName);
        Assert.Equal(t.At("game"), info.WorkingDirectory);
        Assert.Equal("-windowed", info.Arguments);
    }

    [Theory]
    [InlineData("Game", true, "-applaunch 22 -windowed")]
    [InlineData("Game", false, "-windowed")]   // Steam tidak terpasang
    [InlineData("Lain", true, "-windowed")]    // folder yang tidak dikenal Steam
    public void Launch_SteamGame_GoesThroughSteam(string folder, bool hasSteam, string arguments)
    {
        using var t = new TempDir();
        t.File(@"steamapps\appmanifest_22.acf", "\"installdir\"\t\t\"Game\"");
        var game = new GameEntry { ExePath = t.File($@"steamapps\common\{folder}\g.exe"), Arguments = "-windowed" };
        var steam = hasSteam ? t.File("steam.exe") : t.At("steam.exe");

        var runner = new GameRunner(info => { _started.Add(info); return null; }, _ => false, steamExe: steam);
        Assert.Equal(LaunchResult.Started, runner.Launch(game));

        var info = Assert.Single(_started);
        Assert.Equal(arguments, info.Arguments);
        Assert.Equal(arguments.StartsWith("-applaunch") ? steam : game.ExePath, info.FileName);

        _started.Clear();
        System.IO.File.Delete(game.ExePath);
        Assert.Equal(LaunchResult.NotFound, runner.Launch(game));
        Assert.Empty(_started);
    }

    [Theory]
    [InlineData(@"Penuh\bin\g.exe", true)]
    [InlineData(@"Tautan\bin\g.exe", true)]  // game ditambahkan lewat folder penghubung
    [InlineData(@"Prologue\g.exe", false)]    // game lain, nama exe sama
    [InlineData(null, true)]                  // lokasi tidak diketahui: anggap jalan
    public void IsGameRunning_SameExeName_ChecksFolder(string? running, bool expected)
    {
        using var t = new TempDir();
        t.File(@"Penuh\bin\g.exe");
        Junction.Create(t.At("Tautan"), t.At("Penuh"));
        var root = running?.StartsWith("Tautan") == true ? "Tautan" : "Penuh";
        var process = running?.Replace("Tautan", "Penuh"); // Windows melaporkan lokasi aslinya
        var game = new GameEntry { RootPath = t.At(root), ExePath = t.At(root + @"\bin\g.exe"), ProcessName = "g" };
        var runner = new GameRunner(_ => null, _ => true, paths: _ => [process is null ? null : t.At(process)]);
        Assert.Equal(expected, runner.IsGameRunning(game));

        game.ProcessName = "g-shipping"; // nama khusus dari user atau template: folder tidak dicek
        Assert.True(runner.IsGameRunning(game));
    }

    [Fact]
    public void ProcessList_SeesThisProcess()
    {
        var me = Process.GetCurrentProcess();
        var list = new ProcessList();
        Assert.True(list.IsRunning(me.ProcessName.ToUpperInvariant()));
        Assert.Contains(Environment.ProcessPath, list.Paths(me.ProcessName), StringComparer.OrdinalIgnoreCase);
        Assert.False(list.IsRunning("tidak-ada-proses-ini"));
        Assert.False(list.HasWindow("tidak-ada-proses-ini"));
    }

    [Fact]
    public void Launch_OfficialMode_StartsLauncherWithItsArguments()
    {
        using var t = new TempDir();
        var game = Game(t);
        game.Mode = LaunchMode.OfficialLauncher;

        Assert.Equal(LaunchResult.Started, Runner().Launch(game));

        var info = Assert.Single(_started);
        Assert.Equal(game.LauncherPath, info.FileName);
        Assert.Equal("--game=g", info.Arguments);
    }

    [Theory]
    [InlineData(1223, LaunchResult.Cancelled)] // user menolak UAC
    [InlineData(5, LaunchResult.Failed)]
    public void Launch_UacCancelled_ReturnsCancelled(int error, LaunchResult expected)
    {
        using var t = new TempDir();
        var runner = new GameRunner(_ => throw new Win32Exception(error), _ => false);
        Assert.Equal(expected, runner.Launch(Game(t)));
    }

    [Fact]
    public void Launch_MissingExe_ReturnsNotFound()
    {
        using var t = new TempDir();
        var game = Game(t);
        game.ExePath = t.At("hilang.exe");
        game.LauncherPath = null;

        Assert.Equal(LaunchResult.NotFound, Runner().Launch(game));
        Assert.Equal(LaunchResult.NotFound, Runner().OpenLauncher(game));
        Assert.Empty(_started);
    }

    [Fact]
    public void IsRunning_ChecksGameAndLauncherByProcessName()
    {
        using var t = new TempDir();
        var game = Game(t);
        Assert.True(Runner("g-shipping").IsGameRunning(game));
        Assert.False(Runner("HYP").IsGameRunning(game));
        Assert.True(Runner("HYP").IsLauncherRunning(game));
        Assert.False(Runner("g-shipping").IsLauncherRunning(game));
    }

    [Fact]
    public void IsLauncherRunning_LauncherPickedByUser_UsesItsFileName()
    {
        var game = new GameEntry { LauncherPath = @"C:\Toko\Toko.exe" };
        Assert.True(Runner("Toko").IsLauncherRunning(game));
        Assert.False(Runner("lain").IsLauncherRunning(game));
        Assert.False(Runner("").IsLauncherRunning(new GameEntry()));
    }
}
