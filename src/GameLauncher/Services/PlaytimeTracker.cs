using GameLauncher.Models;

namespace GameLauncher.Services;

public sealed class PlaytimeTracker
{
    /// <summary>Jeda lebih panjang dari ini berarti PC sleep, bukan waktu main.</summary>
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(30);
    private readonly Dictionary<string, DateTimeOffset> _lastTick = [];

    public void Tick(GameEntry game, bool running, DateTimeOffset now)
    {
        if (!running)
        {
            _lastTick.Remove(game.Id);
            return;
        }
        if (_lastTick.TryGetValue(game.Id, out var last) && now - last is var gap && gap > TimeSpan.Zero && gap <= MaxGap)
            game.Playtime += gap;
        _lastTick[game.Id] = now;
        game.LastPlayed = now;
    }
}
