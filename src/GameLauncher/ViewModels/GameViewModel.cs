using System.Globalization;
using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;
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
    private NewsViewModel? _news;

    /// <summary>null sampai beritanya selesai diambil, atau kalau game ini tidak punya berita.</summary>
    public NewsViewModel? News { get => _news; set => Set(ref _news, value); }

    /// <summary>Launcher resmi yang dibuka Play sudah terbuka, jadi Play tidak perlu ditekan lagi.</summary>
    public bool LauncherOpen { get; private set; }

    /// <summary>Versi terbaru dari server resmi; null kalau tidak diketahui.</summary>
    public string? LatestVersion { get; set; }
    private string? _installedVersion;
    private bool HasUpdate => Version.TryParse(_installedVersion, out var installed) && Version.TryParse(LatestVersion, out var latest) && latest > installed;

    public string? VersionText => LatestVersion is null ? null
        : _installedVersion is null ? T("Terbaru {0}", LatestVersion)
        : HasUpdate ? T("{0}, terbaru {1}", _installedVersion, LatestVersion)
        : T("{0} (terbaru)", _installedVersion);

    /// <summary>Tombol Play menjadi Update. Tanpa launcher resmi tidak ada yang bisa dibuka, jadi tetap Play.</summary>
    public bool NeedsUpdate => HasUpdate && Entry.LauncherPath is not null;
    public string PlayText => NeedsUpdate ? "Update" : "Play";
    public string PlayIcon => NeedsUpdate ? "\uE896" : "\uF5B0";

    public string StatusText => State switch
    {
        GameState.Running => T("Sedang jalan"),
        GameState.NotFound when MissingDrive is { } drive => T("Drive {0} tidak terhubung", drive),
        GameState.NotFound => T("Belum ketemu"),
        _ when LauncherOpen => T("Launcher resmi terbuka"),
        _ when HasUpdate => T("Ada update {0}", LatestVersion!),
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
        // Dibaca lagi tiap kali, supaya pemberitahuan hilang begitu launcher resmi selesai mengupdate.
        if (LatestVersion is not null) _installedVersion = GameUpdates.Installed(Entry.Id, Entry.ExePath);
        if (_exeExists != exeExisted) Notify(nameof(IconSource)); // ikonnya bisa diambil lagi
        foreach (var name in new[] { nameof(State), nameof(StatusText), nameof(PlaytimeText), nameof(LastPlayedText), nameof(VersionText), nameof(PlayText), nameof(PlayIcon) }) Notify(name);
    }

    /// <summary>Dipanggil setelah pengaturan game diubah.</summary>
    public void EntryChanged() => Notify("");
}
