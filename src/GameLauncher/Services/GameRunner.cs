using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using GameLauncher.Models;

namespace GameLauncher.Services;

public enum LaunchResult { Started, Cancelled, NotFound, Failed }

public sealed class GameRunner(Func<ProcessStartInfo, Process?> start, Func<string, bool> isRunning)
{
    private const int ErrorCancelled = 1223;

    public static GameRunner ForThisPc() => new(Process.Start, ProcessExists);

    public LaunchResult Launch(GameEntry game) => game.Mode == LaunchMode.OfficialLauncher
        ? OpenLauncher(game)
        : Start(game.ExePath, game.Arguments);

    public LaunchResult OpenLauncher(GameEntry game) => Start(game.LauncherPath, game.LauncherArguments);

    public bool IsGameRunning(GameEntry game) => game.ProcessName.Length > 0 && isRunning(game.ProcessName);

    public bool IsLauncherRunning(GameEntry game) => game.LauncherProcessNames.Any(isRunning);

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

    private static bool ProcessExists(string name)
    {
        var found = Process.GetProcessesByName(name);
        foreach (var process in found) process.Dispose();
        return found.Length > 0;
    }
}
