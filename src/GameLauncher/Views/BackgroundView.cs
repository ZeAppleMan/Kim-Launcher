using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameLauncher.Services;

namespace GameLauncher.Views;

public enum BackgroundKind { None, Image, Gif, Video }

/// <summary>Background berupa foto, GIF, atau video tanpa suara yang berulang. Kosong kalau file-nya tidak bisa dibuka.</summary>
public sealed class BackgroundView : Grid
{
    public const string Everything = "all", Photos = "photo", Moving = "video";
    public static readonly string[] Preferences = [Everything, Photos, Moving];

    private const string Images = "*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.tif;*.tiff";
    private const string Videos = "*.mp4;*.m4v;*.mov;*.webm;*.mkv;*.wmv;*.avi";
    public static string FileFilter =>
        $"{L.T("Foto, GIF, dan video")}|{Images};*.gif;{Videos}|{L.T("Foto")}|{Images}|GIF|*.gif|Video|{Videos}";

    public static string PhotoFilter => $"{L.T("Foto")}|{Images}";
    public static string MovingFilter => $"{L.T("Video atau GIF")}|{Videos};*.gif";

    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(nameof(Source), typeof(string),
        typeof(BackgroundView), new PropertyMetadata(null, (view, _) => ((BackgroundView)view).Restart()));

    private static readonly Brush Surface = CreateSurface(); // sama dengan Surface di Dark.xaml
    private static readonly Brush FadeOut = CreateFadeOut();

    private readonly DispatcherTimer _gifTimer = new(DispatcherPriority.Background);
    private GifAnimation? _gif;
    private MediaElement? _video;
    private bool _paused, _videoPlayed;
    private List<string> _files = [];
    private string _preference = Everything;

    public BackgroundView()
    {
        ClipToBounds = true;
        _gifTimer.Tick += (_, _) => AdvanceGif();
    }

    /// <summary>File ada, tapi Windows tidak bisa menampilkannya.</summary>
    public event Action<string>? Failed;

    public string? Source { get => (string?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

    /// <summary>Menghentikan animasi supaya tidak memakan GPU, misalnya saat game jalan.</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            if (_paused == value) return;
            _paused = value;
            if (value)
            {
                _gifTimer.Stop();
                _video?.Pause();
            }
            else
            {
                if (_gif is { FrameCount: > 1 }) _gifTimer.Start();
                _video?.Play();
            }
        }
    }

    /// <summary>Selama game jalan, animasi hanya diputar kalau user sedang memakai launcher.</summary>
    public static bool ShouldPause(bool minimized, bool active, bool gameRunning) => minimized || (gameRunning && !active);

    public static BackgroundKind KindOf(string? path) => File.Exists(path) ? KindByName(path) : BackgroundKind.None;

    public static BackgroundKind KindByName(string path)
    {
        var pattern = "*" + Path.GetExtension(path).ToLowerInvariant();
        if (pattern == "*.gif") return BackgroundKind.Gif;
        if (Images.Split(';').Contains(pattern)) return BackgroundKind.Image;
        return Videos.Split(';').Contains(pattern) ? BackgroundKind.Video : BackgroundKind.None;
    }

    /// <summary>Foto saja, video dan GIF saja, atau semuanya. Kalau game tidak punya jenis itu, yang ada tetap tampil.</summary>
    public string Preference { get => _preference; set { _preference = value; Restart(); } }

    /// <summary>File yang sedang tampil.</summary>
    public string? Showing { get; private set; }

    /// <summary>Ada file lain yang menunggu giliran. Video ditunggu selesai dulu.</summary>
    public bool CanTurn => !Paused && (_video is null || _videoPlayed) && Next() is { } next && next != Showing;

    public void Turn() => Open(Next());

    private string? Next()
    {
        var usable = _files.Where(f => KindOf(f) != BackgroundKind.None).ToList();
        var wanted = usable.Where(f => _preference == Everything || (KindOf(f) == BackgroundKind.Image) == (_preference == Photos)).ToList();
        if (wanted.Count == 0) wanted = usable;
        return wanted.Count == 0 ? null : wanted[(wanted.IndexOf(Showing ?? "") + 1) % wanted.Count];
    }

    private void Restart()
    {
        Showing = null;
        _files = [.. (Source ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries)];
        Turn();
    }

    private void Open(string? path)
    {
        Clear();
        Showing = path;
        try
        {
            switch (KindOf(path))
            {
                case BackgroundKind.Image: Show(LoadImage(path!)); break;
                case BackgroundKind.Gif: OpenGif(path!); break;
                case BackgroundKind.Video: OpenVideo(path!); break;
            }
        }
        catch (Exception e) when (IsBadFile(e))
        {
            Fail(path!);
        }
    }

    private void Clear()
    {
        _gifTimer.Stop();
        _gif = null;
        _video?.Close();
        _video = null;
        _videoPlayed = false;
        Children.Clear();
    }

    /// <summary>Lebar gambar selalu utuh; bawahnya memudar ke warna gelap app.</summary>
    // StackPanel tidak membatasi tinggi, jadi gambar mengikuti lebar jendela dan yang terlalu tinggi terpotong di bawah.
    private void Show(ImageSource image) => Children.Add(new StackPanel
    {
        Background = Surface, Children = { new Image { Source = image, OpacityMask = FadeOut } },
    });

    private void OpenGif(string path)
    {
        _gif = new GifAnimation(File.ReadAllBytes(path));
        _gifTimer.Interval = _gif.Advance();
        Show(_gif.Image);
        if (!Paused && _gif.FrameCount > 1) _gifTimer.Start();
    }

    private void AdvanceGif()
    {
        try { _gifTimer.Interval = _gif!.Advance(); }
        catch (Exception e) when (IsBadFile(e)) { _gifTimer.Stop(); } // frame rusak: berhenti di gambar terakhir
    }

    private void OpenVideo(string path)
    {
        var video = _video = new MediaElement
        {
            LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, IsMuted = true, ScrubbingEnabled = true,
            Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Source = new Uri(path),
        };
        video.MediaEnded += (_, _) => { _videoPlayed = true; video.Position = TimeSpan.Zero; if (!Paused) video.Play(); };
        video.MediaOpened += (_, _) => { if (!video.HasVideo && video == _video) Fail(path); };
        video.MediaFailed += (_, _) => { if (video == _video) Fail(path); };
        Children.Add(video);
        video.Play();
        if (Paused) video.Pause();
    }

    private void Fail(string path)
    {
        Clear();
        _files.Remove(path); // jangan dicoba lagi tiap putaran
        Showing = null;
        Failed?.Invoke(path);
    }

    private static SolidColorBrush CreateSurface()
    {
        var brush = new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x19));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush CreateFadeOut()
    {
        var brush = new LinearGradientBrush(Colors.Black, Colors.Transparent, 90) { GradientStops = { [0] = new(Colors.Black, 0.7) } };
        brush.Freeze();
        return brush;
    }

    /// <summary>null kalau file hilang atau tidak bisa dibuka.</summary>
    public static ImageSource? Thumbnail(string path)
    {
        try { return LoadImage(path, 240); }
        catch (Exception e) when (IsBadFile(e)) { return null; }
    }

    private static BitmapImage LoadImage(string path, int width = 1920)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad; // jangan mengunci file milik user
        image.DecodePixelWidth = width;
        image.UriSource = new Uri(path);
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static bool IsBadFile(Exception e) => e is IOException or NotSupportedException or FileFormatException
        or UnauthorizedAccessException or ArgumentException or InvalidOperationException or OverflowException or COMException;
}
