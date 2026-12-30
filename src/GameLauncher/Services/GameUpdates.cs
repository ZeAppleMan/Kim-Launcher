using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameLauncher.Services;

/// <summary>
/// Membaca versi terbaru dari server launcher resmi, tanpa login dan tanpa mengunduh game.
/// Alamatnya tidak didokumentasikan publisher, jadi kegagalan apa pun hanya berarti versinya tidak ditampilkan.
/// </summary>
public static class GameUpdates
{
    internal const string HoYoPlayId = "VYTpXlbWo8", GenshinId = "gopR6Cufr3", EndfieldId = "YDUTE5gscDZ229CW";
    internal static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 8 << 20 };

    public static async Task<string?> LatestAsync(string gameId)
    {
        var url = gameId switch
        {
            "genshin" => $"https://sg-hyp-api.hoyoverse.com/hyp/hyp-connect/api/getGameBranches?launcher_id={HoYoPlayId}&game_ids[]={GenshinId}",
            "endfield" => $"https://launcher.gryphline.com/api/game/get_latest?appcode={EndfieldId}&launcher_appcode=TiaytKBUIEdoEwRT&channel=6&sub_channel=6&launcher_sub_channel=6",
            _ => null,
        };
        try { return url is null ? null : ParseLatest(gameId, await Http.GetStringAsync(url)); }
        catch (Exception) { return null; } // offline, atau jawaban server berubah
    }

    public static string? ParseLatest(string gameId, string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var version = gameId == "genshin"
            ? root.GetProperty("data").GetProperty("game_branches")[0].GetProperty("main").GetProperty("tag")
            : root.GetProperty("version");
        return Version.TryParse(version.GetString(), out var parsed) ? parsed.ToString() : null;
    }

    /// <summary>Genshin: config.ini dari HoYoPlay. Endfield: file Unity, karena config.ini-nya terenkripsi.</summary>
    public static string? Installed(string gameId, string exePath)
    {
        if (Path.GetDirectoryName(exePath) is not { Length: > 0 } folder) return null;
        try
        {
            var match = gameId == "genshin"
                ? Regex.Match(SteamGame.ReadShared(Path.Combine(folder, "config.ini")), @"^game_version=([\d.]+)", RegexOptions.Multiline)
                : Regex.Match(ReadStart(Path.Combine(folder, Path.GetFileNameWithoutExtension(exePath) + "_Data", "globalgamemanagers")),
                    @"public\.app-category\.games.{0,300}?(\d+\.\d+\.\d+)", RegexOptions.Singleline);
            return Version.TryParse(match.Groups[1].Value, out var version) ? version.ToString() : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Versi game ada di 5 KB pertama, jadi file-nya tidak perlu dibaca semua.</summary>
    private static string ReadStart(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var start = new byte[64 * 1024];
        return Encoding.Latin1.GetString(start, 0, file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false));
    }
}
