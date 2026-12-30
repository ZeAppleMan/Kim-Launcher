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
    public string IconSource => Entry.IconPath ?? Entry.ExePath;
    public GameState State { get; private set; }
    private bool _exeExists;

    public string StatusText => State switch
    {
        GameState.Running => T("Sedang jalan"),
        GameState.NotFound when MissingDrive is { } drive => T("Drive {0} tidak terhubung", drive),
        GameState.NotFound => T("Belum ketemu"),
        _ => T("Siap"),
    };

    private string? MissingDrive => Path.GetPathRoot(Entry.ExePath) is { Length: 3 } root && !Directory.Exists(root) ? root[..2] : null;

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
        var exeExisted = _exeExists;
        _exeExists = File.Exists(Entry.ExePath);
        // Launcher resmi yang ada belum berarti game-nya ada, misalnya kalau drive game dilepas.
        var ready = Entry.Mode == LaunchMode.OfficialLauncher
            ? File.Exists(Entry.LauncherPath) && (_exeExists || Entry.ExePath.Length == 0)
            : _exeExists;
        State = running ? GameState.Running : ready ? GameState.Ready : GameState.NotFound;
        if (_exeExists != exeExisted) Notify(nameof(IconSource)); // ikonnya bisa diambil lagi
        foreach (var name in new[] { nameof(State), nameof(StatusText), nameof(PlaytimeText), nameof(LastPlayedText) }) Notify(name);
    }

    /// <summary>Dipanggil setelah pengaturan game diubah.</summary>
    public void EntryChanged() => Notify("");
}
