using System.IO;
using GameLauncher.Models;

namespace GameLauncher.Services;

/// <summary>Background bawaan dari gambar yang sudah disimpan Steam atau launcher resmi di PC ini. Tidak mengunduh apa pun.</summary>
public sealed class GameArt(string steam, string silverPalace)
{
    public static GameArt ForThisPc() => new(
        SteamGame.Folder,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SilverPalaceLauncherGlobal"));

    public string? Find(GameEntry game)
    {
        try { return game.Id == "silver-palace" ? FromSilverPalace() : FromSteam(game); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; } // gambar hanya hiasan
    }

    private string? FromSteam(GameEntry game)
    {
        if (steam.Length == 0 || SteamGame.AppId(game) is not { } id) return null;
        // Game baru menyimpannya di subfolder yang namanya berubah setiap gambarnya diganti.
        return Directory.EnumerateFiles(Path.Combine(steam, "appcache", "librarycache", id), "library_hero.*", SearchOption.AllDirectories)
            .MaxBy(File.GetLastWriteTimeUtc);
    }

    private string? FromSilverPalace() => Directory
        .EnumerateFiles(Path.Combine(silverPalace, "template", "localization", L.Current.Code == "id" ? "id_ID" : "en_US", "assets"), "*.jpg")
        .MaxBy(f => new FileInfo(f).Length);
}
