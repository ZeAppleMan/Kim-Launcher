using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameLauncher.Views;

/// <summary>
/// Memutar GIF, karena Image di WPF hanya menampilkan frame pertama. Frame digambar satu per satu
/// ke satu kanvas, jadi GIF panjang tidak menghabiskan memori.
/// </summary>
public sealed class GifAnimation
{
    private readonly BitmapDecoder _decoder;
    private readonly byte[] _canvas;
    private readonly int _stride;
    private byte[]? _saved;
    private Int32Rect _last;
    private int _lastDisposal, _next;

    public GifAnimation(byte[] file)
    {
        _decoder = new GifBitmapDecoder(new MemoryStream(file), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        var first = _decoder.Frames[0];
        var width = Query(_decoder.Metadata, "/logscrdesc/Width", first.PixelWidth);
        var height = Query(_decoder.Metadata, "/logscrdesc/Height", first.PixelHeight);
        Image = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
        _stride = width * 4;
        _canvas = new byte[_stride * height];
    }

    public WriteableBitmap Image { get; }
    public int FrameCount => _decoder.Frames.Count;

    /// <summary>Menggambar frame berikutnya dan mengembalikan lama tampilnya.</summary>
    public TimeSpan Advance()
    {
        if (_next == 0) Array.Clear(_canvas);
        else if (_lastDisposal == 2) ClearLast();
        else if (_lastDisposal == 3) _saved!.CopyTo(_canvas, 0);

        var frame = _decoder.Frames[_next];
        var metadata = frame.Metadata as BitmapMetadata;
        _lastDisposal = Query(metadata, "/grctlext/Disposal", 0);
        if (_lastDisposal == 3) _saved = (byte[])_canvas.Clone();
        Draw(frame, Query(metadata, "/imgdesc/Left", 0), Query(metadata, "/imgdesc/Top", 0));
        Image.WritePixels(new Int32Rect(0, 0, Image.PixelWidth, Image.PixelHeight), _canvas, _stride, 0);

        _next = (_next + 1) % FrameCount;
        var delay = Query(metadata, "/grctlext/Delay", 0) * 10;
        return TimeSpan.FromMilliseconds(delay <= 10 ? 100 : delay); // sama seperti browser
    }

    private void Draw(BitmapSource frame, int left, int top)
    {
        var width = Math.Min(frame.PixelWidth, Image.PixelWidth - left);
        var height = Math.Min(frame.PixelHeight, Image.PixelHeight - top);
        _last = new Int32Rect(left, top, Math.Max(0, width), Math.Max(0, height));
        if (_last.Width == 0 || _last.Height == 0) return;

        var stride = frame.PixelWidth * 4;
        var pixels = new byte[stride * frame.PixelHeight];
        new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0).CopyPixels(pixels, stride, 0);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var from = y * stride + x * 4;
            if (pixels[from + 3] != 0) pixels.AsSpan(from, 4).CopyTo(_canvas.AsSpan((top + y) * _stride + (left + x) * 4));
        }
    }

    private void ClearLast()
    {
        for (var y = 0; y < _last.Height; y++)
            Array.Clear(_canvas, (_last.Y + y) * _stride + _last.X * 4, _last.Width * 4);
    }

    private static int Query(ImageMetadata? metadata, string path, int fallback)
    {
        try
        {
            return metadata is BitmapMetadata bitmap && bitmap.GetQuery(path) is { } value ? Convert.ToInt32(value) : fallback;
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException or IOException)
        {
            return fallback;
        }
    }
}
