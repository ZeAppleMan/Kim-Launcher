using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using GameLauncher.Models;

namespace GameLauncher.Services;

public enum LaunchResult { Started, Cancelled, NotFound, Failed }

public sealed class GameRunner(Func<ProcessStartInfo, Process?> start, Func<string, bool> isRunning, Func<string, bool>? hasWindow = null,
    string steamExe = "", Func<string, IEnumerable<string?>>? paths = null)
{
    private const int ErrorCancelled = 1223;

    public static GameRunner ForThisPc()
    {
        var processes = new ProcessList();
        return new(Process.Start, processes.IsRunning, processes.HasWindow, Path.Combine(SteamGame.Folder, "steam.exe"), processes.Paths);
    }

    public LaunchResult Launch(GameEntry game)
    {
        if (game.Mode == LaunchMode.OfficialLauncher) return OpenLauncher(game);
        // Dibuka lewat Steam, supaya waktu mainnya ikut tercatat di sana.
        return File.Exists(game.ExePath) && File.Exists(steamExe) && SteamGame.AppId(game) is { } id
            ? Start(steamExe, $"-applaunch {id} {game.Arguments}".TrimEnd())
            : Start(game.ExePath, game.Arguments);
    }

    public LaunchResult OpenLauncher(GameEntry game) => Start(game.LauncherPath, game.LauncherArguments);

    public bool IsGameRunning(GameEntry game) =>
        game.ProcessName.Length > 0 && isRunning(game.ProcessName) && !IsAnotherCopy(game);

    /// <summary>
    /// Prosesnya milik game lain yang nama exe-nya sama. Kalau tidak yakin jawabannya false,
    /// karena game yang dikira tidak jalan bisa ikut dipindahkan foldernya.
    /// </summary>
    private bool IsAnotherCopy(GameEntry game)
    {
        if (paths is null || !string.Equals(Path.GetFileNameWithoutExtension(game.ExePath), game.ProcessName, StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            var folders = new[] { game.RootPath, Path.GetDirectoryName(game.ExePath) }.Where(f => !string.IsNullOrEmpty(f))
                .Select(f => Path.TrimEndingDirectorySeparator(GameMover.ResolveLinks(f!)) + Path.DirectorySeparatorChar).ToList();
            var running = paths(game.ProcessName).ToList();
            return running.Count > 0 && running.All(p => p is not null && !folders.Any(f => p.StartsWith(f, StringComparison.OrdinalIgnoreCase)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public bool IsLauncherRunning(GameEntry game) => game.LauncherProcesses().Any(isRunning);

    /// <summary>Jendelanya terlihat; launcher yang cuma ada di tray tidak dihitung.</summary>
    public bool IsLauncherOpen(GameEntry game) => hasWindow is not null && game.LauncherProcesses().Any(hasWindow);

    private LaunchResult Start(string? path, string? arguments)
    {
        if (!File.Exists(path)) return LaunchResult.NotFound;
        try
        {
            // UseShellExecute wajib, supaya Windows bisa menampilkan UAC untuk game yang butuh admin.
            using var process = start(new ProcessStartInfo(path)
            {
                Arguments = arguments ?? "",
                WorkingDirectory = Path.GetDirectoryName(path)!,
                UseShellExecute = true,
            });
            return LaunchResult.Started;
        }
        catch (Win32Exception e)
        {
            return e.NativeErrorCode == ErrorCancelled ? LaunchResult.Cancelled : LaunchResult.Failed;
        }
    }
}
