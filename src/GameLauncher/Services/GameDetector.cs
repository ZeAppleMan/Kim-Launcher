using System.IO;
using GameLauncher.Models;
using Microsoft.Win32;

namespace GameLauncher.Services;

/// <summary>Roots berisi semua salinan yang ditemukan; user yang memilih kalau lebih dari satu.</summary>
public sealed record DetectedGame(GameEntry Template, IReadOnlyList<string> Roots);

public sealed class GameDetector(IEnumerable<string> driveRoots, Func<string, string, string?> readHkcu)
{
    private const string HypKey = @"Software\Cognosphere\HYP\1_0";

    public static GameDetector ForThisPc() => new(
        DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name),
        ReadRegistry);

    public IReadOnlyList<DetectedGame> Detect()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return
        [
            Build(new GameEntry
            {
                Id = "genshin", Name = "Genshin Impact", ProcessName = "GenshinImpact",
                LauncherPath = LauncherIn(readHkcu(HypKey, "InstallPath"), "launcher.exe"),
                LauncherArguments = "--game=hk4e_global", LauncherProcessNames = ["HYP"],
            }, "GenshinImpact.exe", readHkcu(HypKey + @"\hk4e_global", "GameInstallPath"),
                "Genshin Impact game", @"Genshin Impact\Genshin Impact game"),
            Build(new GameEntry
            {
                Id = "endfield", Name = "Arknights: Endfield", ProcessName = "Endfield",
                LauncherPath = LauncherIn(readHkcu(@"Software\GRYPHLINK\Launcher\*", "install_path"), "Launcher.exe"),
                LauncherArguments = "--game=endfield", LauncherProcessNames = ["Games"],
                // Dibuka langsung, game menolak: "Open the game via the official launcher".
                Mode = LaunchMode.OfficialLauncher,
            }, "Endfield.exe", null, "EndField Game"),
            Build(new GameEntry
            {
                Id = "silver-palace", Name = "Silver Palace", ProcessName = "SilverPalaceClient-Win64-Shipping",
                LauncherPath = LauncherIn(Path.Combine(programFiles, "SilverPalaceLauncherGlobal"), "Launcher.exe"),
                LauncherProcessNames = ["SilverPalaceLauncherGlobal"],
                // Kalau exe-nya dibuka langsung, game menutup diri saat baru mulai.
                Mode = LaunchMode.OfficialLauncher,
            }, "SilverPalaceClient.exe", null, "Silver Palace"),
        ];
    }

    private DetectedGame Build(GameEntry template, string exe, string? registryRoot, params string[] folders)
    {
        template.ExePath = exe; // relatif terhadap root yang nanti dipilih
        var candidates = driveRoots.SelectMany(d => folders.SelectMany(f =>
            new[] { Path.Combine(d, f), Path.Combine(d, "Games", f) }));
        if (!string.IsNullOrWhiteSpace(registryRoot)) candidates = candidates.Prepend(registryRoot);

        var roots = candidates
            .Where(r => File.Exists(Path.Combine(r, exe)))
            .Select(RealPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new DetectedGame(template, roots);
    }

    private static string RealPath(string path) => Path.TrimEndingDirectorySeparator(
        new DirectoryInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? Path.GetFullPath(path));

    private static string? LauncherIn(string? folder, string exe)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        var path = Path.Combine(folder, exe);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Kunci yang berakhiran \* berarti: subkey pertama yang punya nilai itu.</summary>
    private static string? ReadRegistry(string key, string name)
    {
        if (!key.EndsWith(@"\*"))
        {
            using var exact = Registry.CurrentUser.OpenSubKey(key);
            return exact?.GetValue(name) as string;
        }
        using var parent = Registry.CurrentUser.OpenSubKey(key[..^2]);
        foreach (var child in parent?.GetSubKeyNames() ?? [])
        {
            using var sub = parent!.OpenSubKey(child);
            if (sub?.GetValue(name) is string { Length: > 0 } value) return value;
        }
        return null;
    }
}
