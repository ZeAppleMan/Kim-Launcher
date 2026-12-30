using System.IO;
using GameLauncher.Services;

namespace GameLauncher.Models;

public enum LaunchMode { Direct, OfficialLauncher }

public sealed class GameEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ExePath { get; set; } = "";

    /// <summary>Folder yang dipindah saat game dipindahkan; exe bisa ada di subfoldernya.</summary>
    public string RootPath { get; set; } = "";
    public string Arguments { get; set; } = "";

    /// <summary>Nama proses yang dipantau, tanpa .exe.</summary>
    public string ProcessName { get; set; } = "";
    public string? LauncherPath { get; set; }
    public string? LauncherArguments { get; set; }
    public string[] LauncherProcessNames { get; set; } = [];

    /// <summary>Beberapa file dipisah |, karena tanda itu tidak bisa ada di nama file. Tampil bergantian.</summary>
    public string? BackgroundPath { get; set; }

    /// <summary>Logo pilihan user; null berarti memakai ikon dari exe.</summary>
    public string? IconPath { get; set; }
    public LaunchMode Mode { get; set; }

    /// <summary>Klik tombol Play di launcher resmi secara otomatis.</summary>
    public bool AutoPlay { get; set; }

    /// <summary>Nomor game di Steam, disimpan saat foldernya dipindah keluar dari steamapps.</summary>
    public string? SteamAppId { get; set; }
    public TimeSpan Playtime { get; set; }
    public DateTimeOffset? LastPlayed { get; set; }

    /// <summary>Proses launcher resmi. Launcher pilihan user belum punya daftar, jadi nama file-nya yang dipakai.</summary>
    public string[] LauncherProcesses() => LauncherProcessNames.Length > 0 || LauncherPath is null
        ? LauncherProcessNames
        : [Path.GetFileNameWithoutExtension(LauncherPath)];

    public GameEntry Clone() => (GameEntry)MemberwiseClone();

    /// <summary>Mengganti exe. Folder root dan nama proses ikut berubah hanya kalau tidak cocok lagi.</summary>
    public void UseExe(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        var insideRoot = RootPath.Length > 0 && path.StartsWith(
            Path.TrimEndingDirectorySeparator(RootPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (!insideRoot) (RootPath, SteamAppId) = (folder, null);
        if (ProcessName.Length == 0 || ProcessName == Path.GetFileNameWithoutExtension(ExePath))
            ProcessName = Path.GetFileNameWithoutExtension(path);
        ExePath = path;
    }

    /// <summary>Menyesuaikan path setelah folder game pindah.</summary>
    public void MoveRoot(string from, string to)
    {
        if (!string.Equals(Path.TrimEndingDirectorySeparator(RootPath), from, StringComparison.OrdinalIgnoreCase)) return;
        // Tanpa folder penghubung, Steam menganggap game-nya hilang dan menawarkan pasang ulang.
        SteamAppId = Directory.Exists(from) ? SteamGame.AppId(this) : null;
        ExePath = Path.Combine(to, Path.GetRelativePath(RootPath, ExePath));
        RootPath = to;
    }
}
