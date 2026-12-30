namespace GameLauncher.Views;

/// <summary>Isi banner satu game: beberapa foto yang bergantian dan satu video atau GIF, disimpan sebagai satu teks.</summary>
public static class Banner
{
    public const int MaxPhotos = 5;

    public static (List<string> Photos, string? Video) Split(string? saved)
    {
        var files = (saved ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries);
        return ([.. files.Where(f => BackgroundView.KindByName(f) == BackgroundKind.Image).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxPhotos)],
            files.FirstOrDefault(f => BackgroundView.KindByName(f) is BackgroundKind.Gif or BackgroundKind.Video));
    }

    /// <summary>null berarti kosong, jadi app memakai gambar otomatis.</summary>
    public static string? Join(IEnumerable<string> photos, string? video)
    {
        var files = video is null ? photos : photos.Append(video);
        return files.Any() ? string.Join('|', files) : null;
    }
}
