using System.Globalization;
using System.IO;
using GameLauncher.Models;
using static GameLauncher.Services.L;

namespace GameLauncher.ViewModels;

public enum GameState { Ready, Running, NotFound }

public sealed class GameViewModel(GameEntry entry, Func<GameEntry, string?>? findArt = null) : ViewModelBase
{
    public GameEntry Entry { get; } = entry;
    public string Name => Entry.Name;
    public string ExePath => Entry.ExePath;
    public string IconSource => Entry.IconPath ?? Entry.ExePath;

    /// <summary>Pilihan user; kalau belum ada, gambar yang ditemukan otomatis.</summary>
    public string? BackgroundPath => Entry.BackgroundPath ?? findArt?.Invoke(Entry);
    public GameState State { get; private set; }
    private bool _exeExists;

    /// <summary>Launcher resmi yang dibuka Play sudah terbuka, jadi Play tidak perlu ditekan lagi.</summary>
    public bool LauncherOpen { get; private set; }

    public string StatusText => State switch
    {
        GameState.Running => T("Sedang jalan"),
        GameState.NotFound when MissingDrive is { } drive => T("Drive {0} tidak terhubung", drive),
        GameState.NotFound => T("Belum ketemu"),
        _ when LauncherOpen => T("Launcher resmi terbuka"),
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

    public void Update(bool running, bool launcherOpen = false)
    {
        LauncherOpen = launcherOpen && Entry.Mode == LaunchMode.OfficialLauncher;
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
