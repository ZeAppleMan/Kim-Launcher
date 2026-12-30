using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameLauncher.Models;

namespace GameLauncher.Services;

/// <summary>Title kosong kalau server tidak punya berita dengan tautan yang sama.</summary>
public sealed record NewsBanner(string Image, string Url, string Title = "");

public sealed record NewsItem(string Title, DateTime? Date, string Url)
{
    public string DateText => Date?.ToString("d MMM", L.Culture) ?? "";
}

public sealed record News(IReadOnlyList<NewsBanner> Banners, IReadOnlyList<NewsItem> Items);

/// <summary>Berita dari server resmi launcher dan Steam, tanpa login. Kegagalan apa pun berarti tidak ada berita.</summary>
public static class GameNews
{
    private const int MaxItems = 4;
    private static readonly HttpClient NoRedirect = new(new HttpClientHandler { AllowAutoRedirect = false });

    public static async Task<News?> LoadAsync(GameEntry game)
    {
        try
        {
            var news = await FetchAsync(game, L.Current.Code == L.Default ? "id-id" : "en-us");
            return news is { Banners.Count: 0, Items.Count: 0 } ? null : news;
        }
        catch (Exception) { return null; } // offline, atau jawaban server berubah
    }

    private static async Task<News?> FetchAsync(GameEntry game, string language)
    {
        var http = GameUpdates.Http;
        if (game.Id == "genshin")
            return ParseGenshin(await http.GetStringAsync(
                $"https://sg-hyp-api.hoyoverse.com/hyp/hyp-connect/api/getGameContent?launcher_id={GameUpdates.HoYoPlayId}&game_id={GameUpdates.GenshinId}&language={language}"));
        if (game.Id == "endfield")
        {
            var about = $$"""{"appcode":"{{GameUpdates.EndfieldId}}","language":"{{language}}","channel":"6","sub_channel":"6","platform":"Windows","source":"launcher"}""";
            var body = $$"""{"seq":"1","proxy_reqs":[{"kind":"get_banner","get_banner_req":{{about}}},{"kind":"get_announcement","get_announcement_req":{{about}}}]}""";
            using var reply = await http.PostAsync("https://launcher.gryphline.com/api/proxy/web/batch_proxy", new StringContent(body, Encoding.UTF8, "application/json"));
            return ParseEndfield(await reply.EnsureSuccessStatusCode().Content.ReadAsStringAsync());
        }
        return SteamGame.AppId(game) is { } id
            ? ParseSteam(await http.GetStringAsync(
                $"https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid={id}&count={MaxItems}&maxlength=1&feeds=steam_community_announcements"))
            : null;
    }

    /// <summary>Judul berita, judul video YouTube, atau situs tujuannya. Judul tidak pernah dikarang.</summary>
    public static async Task<string> TitleAsync(NewsBanner banner)
    {
        if (banner.Title.Length > 0) return banner.Title;
        var target = new Uri(banner.Url);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2)); // gambarnya menunggu judul ini
        try
        {
            if (target.Host == "hoyo.link")
            {
                using var reply = await NoRedirect.GetAsync(target, HttpCompletionOption.ResponseHeadersRead, limit.Token);
                if (reply.Headers.Location is { IsAbsoluteUri: true } location) target = location;
            }
            if (target.Host is "youtu.be" or "www.youtube.com")
            {
                using var video = JsonDocument.Parse(await GameUpdates.Http.GetStringAsync(
                    "https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString(target.AbsoluteUri), limit.Token));
                if (CleanVideoTitle(Text(video.RootElement, "title")) is { Length: > 0 } title) return title;
            }
        }
        catch (Exception) { } // judul tidak sepenting gambarnya
        return L.T("Lihat di {0}", target.Host.StartsWith("www.") ? target.Host[4..] : target.Host);
    }

    /// <summary>Membuang tagar dan nama game di ujung, karena tempatnya cuma satu baris.</summary>
    public static string CleanVideoTitle(string title) => Regex.Replace(title, @"(\s*\|\s*Genshin Impact)?(\s*#\S+)*\s*$", "");

    public static News ParseGenshin(string json)
    {
        using var document = JsonDocument.Parse(json);
        var content = document.RootElement.GetProperty("data").GetProperty("content");
        return Create(
            content.GetProperty("banners").EnumerateArray().Select(b => b.GetProperty("image")).Select(i => new NewsBanner(Text(i, "url"), Text(i, "link"))),
            content.GetProperty("posts").EnumerateArray().Select(p => new NewsItem(Text(p, "title"),
                DateTime.TryParseExact(Text(p, "date"), "MM/dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null, Text(p, "link"))));
    }

    public static News ParseEndfield(string json)
    {
        using var document = JsonDocument.Parse(json);
        var replies = document.RootElement.GetProperty("proxy_rsps").EnumerateArray().ToDictionary(r => Text(r, "kind"));
        return Create(
            replies["get_banner"].GetProperty("get_banner_rsp").GetProperty("banners").EnumerateArray().Select(b => new NewsBanner(Text(b, "url"), Text(b, "jump_url"))),
            replies["get_announcement"].GetProperty("get_announcement_rsp").GetProperty("tabs").EnumerateArray()
                .SelectMany(t => t.GetProperty("announcements").EnumerateArray())
                .Select(a => new NewsItem(Text(a, "content"), DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(Text(a, "start_ts"))).LocalDateTime, Text(a, "jump_url")))
                .OrderByDescending(i => i.Date));
    }

    public static News ParseSteam(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Create([], document.RootElement.GetProperty("appnews").GetProperty("newsitems").EnumerateArray().Select(n =>
            new NewsItem(Text(n, "title"), DateTimeOffset.FromUnixTimeSeconds(n.GetProperty("date").GetInt64()).LocalDateTime, Text(n, "url"))));
    }

    /// <summary>Alamat dari server dibuka lewat Windows, jadi selain https (misalnya file atau program) dibuang.</summary>
    private static News Create(IEnumerable<NewsBanner> banners, IEnumerable<NewsItem> items)
    {
        var safe = items.Where(i => i.Title.Length > 0 && IsWeb(i.Url)).ToList();
        return new(
            banners.Where(b => IsWeb(b.Image) && IsWeb(b.Url)).Select(b => b with { Title = safe.Find(i => Page(i.Url) == Page(b.Url))?.Title ?? "" }).ToList(),
            safe.Take(MaxItems).ToList());
    }

    private static string Page(string url) => new Uri(url).GetLeftPart(UriPartial.Path);

    private static bool IsWeb(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString() ?? "";
}
