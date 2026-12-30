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
}
