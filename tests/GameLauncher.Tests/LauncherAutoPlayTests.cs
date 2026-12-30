using GameLauncher.Models;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public class LauncherAutoPlayTests
{
    private readonly GameEntry _game = new() { ProcessName = "g" };
    private int _clicks, _looks;

    private Task<AutoPlayResult> Play(Func<int, bool> visible, bool running = false, bool opens = true, Action? click = null) => new LauncherAutoPlay(
        new GameRunner(_ => null, _ => running || (opens && _clicks > 0)),
        _ => visible(++_looks) ? () => { _clicks++; click?.Invoke(); } : null,
        TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(300)).PlayAsync(_game);

    [Fact]
    public async Task Play_ButtonAppearsLater_ClicksOnce()
    {
        Assert.Equal(AutoPlayResult.Started, await Play(look => look >= 3));
        Assert.Equal((1, 4), (_clicks, _looks));
    }

    [Fact]
    public async Task Play_ButtonFlickers_WaitsUntilSteady()
    {
        Assert.Equal(AutoPlayResult.Started, await Play(look => look is 1 or >= 3));
        Assert.Equal((1, 4), (_clicks, _looks));
    }

    [Fact]
    public async Task Play_NoButton_GivesUp()
    {
        Assert.Equal(AutoPlayResult.NoButton, await Play(_ => false));
        Assert.Equal(0, _clicks);
    }

    [Fact]
    public async Task Play_GameAlreadyRunning_DoesNotClick()
    {
        Assert.Equal(AutoPlayResult.Started, await Play(_ => true, running: true));
        Assert.Equal(0, _clicks);
    }

    [Fact]
    public async Task Play_LauncherHoldsAfterClick_ReportsAndNeverClicksAgain()
    {
        Assert.Equal(AutoPlayResult.NotStarted, await Play(_ => true, opens: false));
        Assert.Equal(1, _clicks);
    }

    [Fact]
    public async Task Play_ClickFails_IsNotRepeated()
    {
        Assert.Equal(AutoPlayResult.NoButton, await Play(_ => true, opens: false, click: () => throw new InvalidOperationException()));
        Assert.Equal(1, _clicks);
    }
}
