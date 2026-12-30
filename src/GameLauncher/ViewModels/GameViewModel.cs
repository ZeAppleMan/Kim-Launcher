using System.Globalization;
using System.IO;
using GameLauncher.Models;
using static GameLauncher.Services.L;

namespace GameLauncher.ViewModels;

public enum GameState { Ready, Running, NotFound }

public sealed class GameViewModel(GameEntry entry) : ViewModelBase
{
    public GameEntry Entry { get; } = entry;
    public string Name => Entry.Name;
    public string ExePath => Entry.ExePath;
    public string? BackgroundPath => Entry.BackgroundPath;
    public GameState State { get; private set; }

    public string StatusText => State switch
    {
        GameState.Running => T("Sedang jalan"),
        GameState.NotFound => T("Belum ketemu"),
        _ => T("Siap"),
    };

    public string PlaytimeText
    {
        get
        {
            var time = Entry.Playtime;
            if (time <= TimeSpan.Zero) return T("Belum pernah dimainkan");
            if (time < TimeSpan.FromMinutes(1)) return T("Kurang dari 1 menit");
            return time < TimeSpan.FromHours(1) ? T("{0} menit", time.Minutes) : T("{0} jam {1} menit", (int)time.TotalHours, time.Minutes);
        }
    }

    public string LastPlayedText => Entry.LastPlayed is { } last
        ? last.ToLocalTime().ToString(Current.Code == Default ? "d MMMM yyyy, HH.mm" : "d MMMM yyyy, HH:mm", Culture)
        : T("Belum pernah");

    public void Update(bool running)
    {
        var target = Entry.Mode == LaunchMode.OfficialLauncher ? Entry.LauncherPath : Entry.ExePath;
        State = running ? GameState.Running : File.Exists(target) ? GameState.Ready : GameState.NotFound;
        foreach (var name in new[] { nameof(State), nameof(StatusText), nameof(PlaytimeText), nameof(LastPlayedText) }) Notify(name);
    }

    /// <summary>Dipanggil setelah pengaturan game diubah.</summary>
    public void EntryChanged() => Notify("");
}
