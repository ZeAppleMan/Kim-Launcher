using System.Globalization;
using System.IO;
using GameLauncher.Models;

namespace GameLauncher.ViewModels;

public enum GameState { Ready, Running, NotFound }

public sealed class GameViewModel(GameEntry entry) : ViewModelBase
{
    private static readonly CultureInfo Indonesian = CultureInfo.GetCultureInfo("id-ID");

    public GameEntry Entry { get; } = entry;
    public string Name => Entry.Name;
    public string ExePath => Entry.ExePath;
    public string? BackgroundPath => Entry.BackgroundPath;
    public GameState State { get; private set; }

    public string StatusText => State switch
    {
        GameState.Running => "Sedang jalan",
        GameState.NotFound => "Belum ketemu",
        _ => "Siap",
    };

    public string PlaytimeText
    {
        get
        {
            var time = Entry.Playtime;
            if (time <= TimeSpan.Zero) return "Belum pernah dimainkan";
            if (time < TimeSpan.FromMinutes(1)) return "Kurang dari 1 menit";
            return time < TimeSpan.FromHours(1) ? $"{time.Minutes} menit" : $"{(int)time.TotalHours} jam {time.Minutes} menit";
        }
    }

    public string LastPlayedText => Entry.LastPlayed is { } last
        ? last.ToLocalTime().ToString("d MMMM yyyy, HH.mm", Indonesian)
        : "Belum pernah";

    public void Update(bool running)
    {
        var target = Entry.Mode == LaunchMode.OfficialLauncher ? Entry.LauncherPath : Entry.ExePath;
        State = running ? GameState.Running : File.Exists(target) ? GameState.Ready : GameState.NotFound;
        foreach (var name in new[] { nameof(State), nameof(StatusText), nameof(PlaytimeText), nameof(LastPlayedText) }) Notify(name);
    }

    /// <summary>Dipanggil setelah pengaturan game diubah.</summary>
    public void EntryChanged() => Notify("");
}
