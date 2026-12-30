using System.IO;
using System.Text.RegularExpressions;
using GameLauncher.Models;
using Microsoft.Win32;

namespace GameLauncher.Services;

public static class SteamGame
{
    /// <summary>Folder Steam di PC ini; kosong kalau tidak terpasang.</summary>
    public static string Folder { get; } = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string ?? "";

    /// <summary>Nomor akun yang sedang login di Steam; null kalau Steam tertutup.</summary>
    public static string? ActiveAccount() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0) is int id and not 0 ? ((uint)id).ToString() : null;

    public static string? AppId(GameEntry game) => AppId(game.ExePath) ?? game.SteamAppId;

    /// <summary>null kalau exe-nya bukan bagian dari game yang terpasang di Steam.</summary>
    public static string? AppId(string exe)
    {
        var path = Regex.Match(exe, @"^(.+\\steamapps)\\common\\([^\\]+)\\", RegexOptions.IgnoreCase);
        if (!path.Success) return null;
        try
        {
            var manifest = Directory.EnumerateFiles(path.Groups[1].Value, "appmanifest_*.acf").FirstOrDefault(f => string.Equals(
                Regex.Match(ReadShared(f), @"""installdir""\s+""([^""]*)""").Groups[1].Value, path.Groups[2].Value, StringComparison.OrdinalIgnoreCase));
            return manifest is null ? null : Path.GetFileNameWithoutExtension(manifest)["appmanifest_".Length..];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Tetap bisa dibaca saat Steam sedang menulis file-nya.</summary>
    public static string ReadShared(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        return reader.ReadToEnd();
    }
}
