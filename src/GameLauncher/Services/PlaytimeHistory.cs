using System.Globalization;
using System.IO;
using System.Security;
using System.Text.RegularExpressions;
using GameLauncher.Models;
using Microsoft.Win32;

namespace GameLauncher.Services;

public sealed record PastPlay(TimeSpan Time, DateTimeOffset? LastPlayed);

/// <summary>
/// Waktu main yang sudah dicatat Steam dan Windows. Hanya membaca, dan hanya angka waktunya.
/// Steam akurat. Windows (UserAssist) menghitung saat jendela aktif saja, jadi angkanya bisa jauh di bawah yang sebenarnya.
/// </summary>
public sealed partial class PlaytimeHistory(string? steamFolder, Func<IEnumerable<(string Path, byte[] Data)>> windowsUsage)
{
    private const string UsageKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist";
    private const double MaxHours = 200_000;
    private static readonly PastPlay None = new(TimeSpan.Zero, null);

    public static PlaytimeHistory ForThisPc() => new(ReadSteamFolder(), ReadWindowsUsage);

    public PastPlay Find(GameEntry game)
    {
        var (steam, windows) = (Try(() => FromSteam(game)), Try(() => FromWindows(game)));
        return new PastPlay(steam.Time > windows.Time ? steam.Time : windows.Time, Later(steam.LastPlayed, windows.LastPlayed));
    }

    public static DateTimeOffset? Later(DateTimeOffset? a, DateTimeOffset? b) => a is null || b > a ? b : a;

    /// <summary>Jam dari isian user, dengan koma atau titik; null kalau bukan angka yang masuk akal.</summary>
    public static TimeSpan? ParseHours(string text) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var hours) && hours <= MaxHours
            ? TimeSpan.FromHours(hours)
            : null;

    private PastPlay FromSteam(GameEntry game)
    {
        if (steamFolder is null || SteamAppId(game.ExePath) is not { } id) return None;
        var best = None;
        // Satu folder per akun Steam di PC ini.
        foreach (var account in Directory.EnumerateDirectories(Path.Combine(steamFolder, "userdata")))
        {
            var file = Path.Combine(account, "config", "localconfig.vdf");
            if (!File.Exists(file)) continue;
            var (minutes, last) = ReadSteamApp(ReadShared(file), id);
            var time = TimeSpan.FromMinutes(minutes);
            best = new PastPlay(time > best.Time ? time : best.Time, Later(best.LastPlayed, last > 0 ? DateTimeOffset.FromUnixTimeSeconds(last) : null));
        }
        return best;
    }

    /// <summary>Game Steam ada di steamapps\common\(installdir); nomornya ada di appmanifest di sebelahnya.</summary>
    private static string? SteamAppId(string exe)
    {
        const string marker = @"\steamapps\common\";
        var at = exe.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return null;
        var folder = exe[(at + marker.Length)..].Split('\\')[0];
        var library = exe[..(at + @"\steamapps".Length)];
        foreach (var manifest in Directory.EnumerateFiles(library, "appmanifest_*.acf"))
            if (InstallDir().Match(ReadShared(manifest)) is { Success: true } m && m.Groups[1].Value.Equals(folder, StringComparison.OrdinalIgnoreCase))
                return Path.GetFileNameWithoutExtension(manifest)["appmanifest_".Length..];
        return null;
    }

    private static (long Minutes, long Last) ReadSteamApp(string config, string id)
    {
        long minutes = 0, last = 0;
        foreach (Match block in Regex.Matches(config, $"\"{Regex.Escape(id)}\"\\s*\\{{"))
        {
            var depth = 1;
            string? key = null;
            for (var token = Token().Match(config, block.Index + block.Length); token.Success && depth > 0; token = token.NextMatch())
            {
                if (token.Value is "{" or "}")
                {
                    depth += token.Value == "{" ? 1 : -1;
                    key = null;
                }
                else if (key is null) key = token.Groups[1].Value;
                else
                {
                    if (depth == 1 && long.TryParse(token.Groups[1].Value, out var number) && number is > 0 and < int.MaxValue)
                    {
                        if (key == "Playtime") minutes = Math.Max(minutes, number);
                        else if (key == "LastPlayed") last = Math.Max(last, number);
                    }
                    key = null;
                }
            }
        }
        return (minutes, last);
    }

    private PastPlay FromWindows(GameEntry game)
    {
        if (game.ProcessName.Length == 0 || game.RootPath.Length == 0) return None;
        var (root, exe) = (Path.TrimEndingDirectorySeparator(game.RootPath) + "\\", "\\" + game.ProcessName + ".exe");
        var total = None;
        foreach (var (path, data) in windowsUsage())
        {
            if (data.Length < 68 || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !path.EndsWith(exe, StringComparison.OrdinalIgnoreCase)) continue;
            var last = BitConverter.ToInt64(data, 60);
            total = new PastPlay(total.Time + TimeSpan.FromMilliseconds(BitConverter.ToUInt32(data, 12)),
                Later(total.LastPlayed, last > 0 ? DateTimeOffset.FromFileTime(last) : null));
        }
        return total;
    }

    private static PastPlay Try(Func<PastPlay> read)
    {
        try { return read(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException)
        {
            return None; // catatan pihak lain hanya pelengkap
        }
    }

    private static string ReadShared(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        return reader.ReadToEnd();
    }

    private static string? ReadSteamFolder()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        return key?.GetValue("SteamPath") as string;
    }

    private static List<(string, byte[])> ReadWindowsUsage()
    {
        var found = new List<(string, byte[])>();
        using var root = Registry.CurrentUser.OpenSubKey(UsageKey);
        foreach (var name in root?.GetSubKeyNames() ?? [])
        {
            using var count = root!.OpenSubKey(name + @"\Count");
            foreach (var value in count?.GetValueNames() ?? [])
                if (count!.GetValue(value) is byte[] data) found.Add((RealPath(Rot13(value)), data));
        }
        return found;
    }

    /// <summary>Windows menyamarkan nama program dengan ROT13.</summary>
    private static string Rot13(string text) => string.Concat(text.Select(c =>
        c is >= 'a' and <= 'z' ? (char)((c - 'a' + 13) % 26 + 'a') : c is >= 'A' and <= 'Z' ? (char)((c - 'A' + 13) % 26 + 'A') : c));

    private static string RealPath(string path) => path
        .Replace("{6D809377-6AF0-444B-8957-A3773F02200E}", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))
        .Replace("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));

    [GeneratedRegex("\"installdir\"\\s+\"([^\"]+)\"")]
    private static partial Regex InstallDir();

    [GeneratedRegex("\"((?:[^\"\\\\]|\\\\.)*)\"|[{}]")]
    private static partial Regex Token();
}
