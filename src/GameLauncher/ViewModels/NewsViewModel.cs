using System.Windows.Media;
using GameLauncher.Services;

namespace GameLauncher.ViewModels;

public sealed class NewsViewModel(News news, Func<NewsBanner, Task<(ImageSource? Image, string Title)>> load) : ViewModelBase
{
    private readonly Dictionary<NewsBanner, (ImageSource? Image, string Title)> _loaded = [];
    private int _index = -1;
    private bool _loading;

    public IReadOnlyList<NewsItem> Items { get; } = news.Items;

    /// <summary>Gambar, judul, dan tautan selalu berganti bersamaan.</summary>
    public string? BannerUrl { get; private set; }
    public string? BannerTitle { get; private set; }
    public ImageSource? BannerImage { get; private set; }
    public bool HasManyBanners => news.Banners.Count > 1;

    /// <summary>Gambar diunduh saat gilirannya. Yang gagal dilewati, lalu dicoba lagi di putaran berikutnya.</summary>
    public async Task TurnAsync(int step)
    {
        if (_loading || news.Banners.Count == 0) return;
        _loading = true;
        _index = (_index + step + news.Banners.Count) % news.Banners.Count;
        var banner = news.Banners[_index];
        if (!_loaded.TryGetValue(banner, out var loaded)) loaded = await load(banner);
        _loading = false;
        if (loaded.Image is null) return;
        _loaded[banner] = loaded;
        (BannerUrl, BannerTitle, BannerImage) = (banner.Url, loaded.Title, loaded.Image);
        Notify("");
    }
}
