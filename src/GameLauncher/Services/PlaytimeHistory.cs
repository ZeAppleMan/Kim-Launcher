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
/// Catatannya dibaca sekali per objek, jadi pakai satu objek untuk banyak game dan jangan disimpan.
/// </summary>
public sealed partial class PlaytimeHistory(string? steamFolder, Func<string?> steamAccount, Func<IEnumerable<(string Path, byte[] Data)>> windowsUsage)
{
    private const string UsageKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist";
    private static readonly PastPlay None = new(TimeSpan.Zero, null);
    private readonly Lazy<string?> _steamConfig = new(() => ReadSteamConfig(steamFolder, steamAccount()));
    private readonly Lazy<List<(string Path, byte[] Data)>> _windowsUsage = new(() => windowsUsage().ToList());

    public static PlaytimeHistory ForThisPc() => new(SteamGame.Folder, SteamGame.ActiveAccount, ReadWindowsUsage);

    public PastPlay Find(GameEntry game)
    {
        var (steam, windows) = (Try(() => FromSteam(game)), Try(() => FromWindows(game)));
        return new PastPlay(steam.Time > windows.Time ? steam.Time : windows.Time, Later(steam.LastPlayed, windows.LastPlayed));
    }

    public static DateTimeOffset? Later(DateTimeOffset? a, DateTimeOffset? b) => a is null || b > a ? b : a;

    private PastPlay FromSteam(GameEntry game)
    {
        // Hanya akun yang sedang login: PC ini bisa dipakai bergantian, dan angka yang sudah masuk tidak pernah turun lagi.
        if (SteamGame.AppId(game) is not { } id || _steamConfig.Value is not { } config) return None;
        var (minutes, last) = ReadSteamApp(config, id);
        return new PastPlay(TimeSpan.FromMinutes(minutes), last > 0 ? DateTimeOffset.FromUnixTimeSeconds(last) : null);
    }

    private static string? ReadSteamConfig(string? folder, string? account)
    {
        if (string.IsNullOrEmpty(folder) || account is null) return null;
        var file = Path.Combine(folder, "userdata", account, "config", "localconfig.vdf");
        return File.Exists(file) ? SteamGame.ReadShared(file) : null;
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
                        if (key.Equals("Playtime", StringComparison.OrdinalIgnoreCase)) minutes = Math.Max(minutes, number);
                        else if (key.Equals("LastPlayed", StringComparison.OrdinalIgnoreCase)) last = Math.Max(last, number);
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
        foreach (var (path, data) in _windowsUsage.Value)
        {
            if (data.Length < 68 || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !path.EndsWith(exe, StringComparison.OrdinalIgnoreCase)) continue;
            var last = BitConverter.ToInt64(data, 60);
            total = new PastPlay(total.Time + TimeSpan.FromMilliseconds(BitConverter.ToUInt32(data, 12)),
                Later(total.LastPlayed, last > 0 && last <= DateTime.UtcNow.ToFileTimeUtc() ? DateTimeOffset.FromFileTime(last) : null));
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

    [GeneratedRegex("\"((?:[^\"\\\\]|\\\\.)*)\"|[{}]")]
    private static partial Regex Token();
}
