using GameLauncher.Models;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public class PlaytimeTrackerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
    private readonly PlaytimeTracker _tracker = new();
    private readonly GameEntry _game = new() { Id = "g" };

    private void Tick(int seconds, bool running = true) => _tracker.Tick(_game, running, T0.AddSeconds(seconds));

    [Fact]
    public void Tick_TwoRunningTicks_AddsElapsed()
    {
        Tick(0);
        Tick(5);
        Assert.Equal(TimeSpan.FromSeconds(5), _game.Playtime);
        Assert.Equal(T0.AddSeconds(5), _game.LastPlayed);
    }

    [Fact]
    public void Tick_GapOver30Seconds_AddsNothing()
    {
        Tick(0);
        Tick(3600); // PC sleep
        Assert.Equal(TimeSpan.Zero, _game.Playtime);
        Tick(3605);
        Assert.Equal(TimeSpan.FromSeconds(5), _game.Playtime);
    }

    [Fact]
    public void Tick_AfterStopped_StartsFresh()
    {
        Tick(0);
        Tick(5);
        Tick(10, running: false);
        Tick(15);
        Assert.Equal(TimeSpan.FromSeconds(5), _game.Playtime);
    }

    [Fact]
    public void Tick_ClockMovedBack_AddsNothing()
    {
        Tick(100);
        Tick(0);
        Assert.Equal(TimeSpan.Zero, _game.Playtime);
    }
}
