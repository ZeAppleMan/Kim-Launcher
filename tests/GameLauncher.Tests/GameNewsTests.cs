using System.Windows.Media;
using GameLauncher.Models;
using GameLauncher.Services;
using GameLauncher.ViewModels;

namespace GameLauncher.Tests;

public sealed class GameNewsTests : IDisposable
{
    private readonly TempDir _t = new();
    public void Dispose() => _t.Dispose();

    [Fact]
    public void Genshin_ReadsBannersAndPosts_AndDropsUnsafeLinks()
    {
        var news = GameNews.ParseGenshin("""
            {"data":{"content":{
              "banners":[{"image":{"url":"https://a/1.png","link":"https://a/1"}},{"image":{"url":"https://a/2.png","link":"file:///C:/Windows/System32/calc.exe"}}],
              "posts":[{"title":"Versi 7.3","link":"https://a/p","date":"12/16"},{"title":"Jahat","link":"calc.exe","date":"12/16"}]}}}
            """);
        Assert.Equal([new NewsBanner("https://a/1.png", "https://a/1")], news.Banners);
        Assert.Equal(("Versi 7.3", "16 Des"), (Assert.Single(news.Items).Title, news.Items[0].DateText));
    }

    [Fact]
    public void Endfield_ShowsTheNewestAnnouncementsFromAllTabs()
    {
        string Post(int day) => $$"""{"content":"hari {{day}}","jump_url":"https://a/{{day}}","start_ts":"{{new DateTimeOffset(2026, 12, day, 12, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds()}}" }""";
        var news = GameNews.ParseEndfield("""
            {"proxy_rsps":[
              {"kind":"get_banner","get_banner_rsp":{"banners":[{"url":"https://a/1.jpg","jump_url":"https://a/1?dari=banner"},{"url":"https://a/2.jpg","jump_url":"https://a/lain"}]}},
              {"kind":"get_announcement","get_announcement_rsp":{"tabs":[{"announcements":[TAB1]},{"announcements":[TAB2]}]}}]}
            """.Replace("TAB1", $"{Post(3)},{Post(9)},{Post(5)}").Replace("TAB2", $"{Post(7)},{Post(1)}"));
        Assert.Equal(["hari 1", ""], news.Banners.Select(b => b.Title)); // termasuk berita yang tidak masuk empat teratas
        Assert.Equal(["hari 9", "hari 7", "hari 5", "hari 3"], news.Items.Select(i => i.Title));
    }

    [Fact]
    public void Steam_ReadsAnnouncements()
    {
        var news = GameNews.ParseSteam("""{"appnews":{"appid":1,"newsitems":[{"title":"Patch","url":"https://a/1","date":1797998215}]}}""");
        Assert.Equal(new NewsItem("Patch", DateTimeOffset.FromUnixTimeSeconds(1797998215).LocalDateTime, "https://a/1"), Assert.Single(news.Items));
    }

    [Fact]
    public async Task UnknownGame_HasNoNews() => Assert.Null(await GameNews.LoadAsync(new GameEntry { Id = "lain", ExePath = _t.File("a.exe") }));

    [Theory]
    [InlineData("Version 7.3 \"The World She Loves\" Trailer | Genshin Impact  #TeyvatVSPhanes #TeamCryoArchon", "Version 7.3 \"The World She Loves\" Trailer")]
    [InlineData("Genshin Impact Special EP - MV #Anastasya", "Genshin Impact Special EP - MV")]
    [InlineData("Lagu #1 di Teyvat", "Lagu #1 di Teyvat")]
    public void VideoTitle_LosesTrailingTags(string title, string expected) => Assert.Equal(expected, GameNews.CleanVideoTitle(title));

    [Fact]
    public async Task BannerTitle_WithoutNews_NamesTheSite()
    {
        Assert.Equal("Judul", await GameNews.TitleAsync(new NewsBanner("i", "https://x.com/a", "Judul")));
        Assert.Equal("Lihat di x.com", await GameNews.TitleAsync(new NewsBanner("i", "https://www.x.com/a")));
    }

    [Fact]
    public async Task Banners_TurnBothWays_AndSkipBrokenImages()
    {
        var loads = new List<string>();
        var news = new NewsViewModel(new News([new("1", "u1"), new("rusak", "u2"), new("3", "u3")], []), banner =>
        {
            loads.Add(banner.Image);
            return Task.FromResult<(ImageSource?, string)>((banner.Image == "rusak" ? null : new DrawingImage(), "judul " + banner.Url));
        });
        var seen = new List<string?>();
        foreach (var step in new[] { 1, 1, 1, 1, -1 })
        {
            await news.TurnAsync(step);
            seen.Add(news.BannerUrl);
            Assert.Equal("judul " + news.BannerUrl, news.BannerTitle);
        }
        Assert.Equal(["u1", "u1", "u3", "u1", "u3"], seen);
        Assert.Equal(["1", "rusak", "3"], loads); // tiap gambar diunduh sekali
    }

    [Fact]
    public async Task Banners_BrokenOnce_AreTriedAgain()
    {
        var online = false;
        var news = new NewsViewModel(new News([new("1", "u1"), new("2", "u2")], []), _ => Task.FromResult<(ImageSource?, string)>((online ? new DrawingImage() : null, "")));
        await news.TurnAsync(1);
        Assert.Null(news.BannerImage);
        online = true;
        await news.TurnAsync(1);
        await news.TurnAsync(1);
        Assert.Equal("u1", news.BannerUrl);
    }

    [Fact]
    public async Task News_LoadOncePerGame_AndAgainAfterLanguageChange()
    {
        var store = new GameStore(_t.At("data"));
        store.Save([new GameEntry { Id = "a", Name = "a" }, new GameEntry { Id = "b", Name = "b" }]);
        var vm = new MainViewModel(store, new GameDetector([], (_, _) => null), new GameRunner(_ => null, _ => false, _ => false), _ => null, () => null, _ => true);
        var loads = new List<string>();
        Task Load() => vm.LoadNewsAsync(g => { loads.Add(g.Id); return Task.FromResult<News?>(new News([], [new("t", null, "https://a")])); }, _ => Task.FromResult<(ImageSource?, string)>((null, "")));
        await Load();
        await Load();
        vm.SelectedGame = vm.Games[1];
        await Load();
        vm.LanguageChanged();
        await Load();
        Assert.Equal(["a", "b", "b"], loads);
        Assert.Equal("t", Assert.Single(vm.SelectedGame.News!.Items).Title);

        var edit = vm.SelectedGame.Entry.Clone();
        edit.ExePath = _t.File("lain.exe");
        vm.ApplySettings(vm.SelectedGame, edit);
        Assert.Null(vm.SelectedGame.News); // berita game sebelumnya
    }
}
