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
    public string? BackgroundPath { get; set; }
    public LaunchMode Mode { get; set; }
    public TimeSpan Playtime { get; set; }
    public DateTimeOffset? LastPlayed { get; set; }
}
