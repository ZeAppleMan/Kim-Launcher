using System.Windows.Media;
using System.Windows.Controls;
using System.Windows;
using System.IO;
using System.Windows.Media.Imaging;
using GameLauncher.Views;

namespace GameLauncher.Tests;

public class BackgroundTests
{
    [Theory]
    [InlineData("a.JPG", BackgroundKind.Image)]
    [InlineData("a.webp", BackgroundKind.Image)]
    [InlineData("a.GIF", BackgroundKind.Gif)]
    [InlineData("a.mp4", BackgroundKind.Video)]
    [InlineData("a.webm", BackgroundKind.Video)]
    [InlineData("a.txt", BackgroundKind.None)]
    public void KindOf_UsesExtension(string name, BackgroundKind expected)
    {
        using var t = new TempDir();
        Assert.Equal(expected, BackgroundView.KindOf(t.File(name)));
        Assert.Equal(BackgroundKind.None, BackgroundView.KindOf(t.At("hilang-" + name)));
    }

    [Theory]
    [InlineData(false, true, true, false)]  // game jalan, tapi user sedang melihat launcher
    [InlineData(false, false, true, true)]  // user sedang main
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    public void ShouldPause_OnlyWhenNotLookedAt(bool minimized, bool active, bool gameRunning, bool expected) =>
        Assert.Equal(expected, BackgroundView.ShouldPause(minimized, active, gameRunning));

    [Theory]
    [InlineData(1920, 620, 298)]  // banner Steam: utuh, sisanya gelap
    [InlineData(600, 900, 1386)]  // potret: penuh, bawahnya yang terpotong
    public void Image_KeepsFullWidth(int width, int height, double expectedHeight)
    {
        using var t = new TempDir();
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Gray8, null, new byte[width * height], width)) } };
        using (var file = File.Create(t.At("a.png"))) png.Save(file);
        var shown = default(Size);
        var ui = new Thread(() =>
        {
            var view = new BackgroundView { Source = t.At("a.png") };
            view.Measure(new Size(924, 720));
            view.Arrange(new Rect(0, 0, 924, 720));
            shown = ((StackPanel)view.Children[0]).Children[0].RenderSize;
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
        Assert.Equal((924, expectedHeight), (Math.Round(shown.Width), Math.Round(shown.Height)));
    }

    [Fact]
    public void Banner_KeepsFivePhotosAndOneVideo()
    {
        var (photos, video) = Banner.Split("1.png|a.mp4|2.png|1.PNG|3.png|b.gif|4.png|catatan.txt|5.png|6.png");
        Assert.Equal(["1.png", "2.png", "3.png", "4.png", "5.png"], photos);
        Assert.Equal("a.mp4", video);
        Assert.Equal("1.png|2.png|3.png|4.png|5.png|a.mp4", Banner.Join(photos, video));
        Assert.Null(Banner.Join([], Banner.Split(null).Video));
    }

    [Theory]
    [InlineData(BackgroundView.Everything, "a.png,g.gif,b.png,a.png")]
    [InlineData(BackgroundView.Photos, "a.png,b.png,a.png,b.png")]
    [InlineData(BackgroundView.Moving, "g.gif,g.gif,g.gif,g.gif")]
    public void ManyFiles_TakeTurns_FollowingPreference(string preference, string expected)
    {
        using var t = new TempDir();
        var shown = new List<string>();
        var fallback = "";
        var ui = new Thread(() =>
        {
            foreach (var name in new[] { "a.png", "b.png" })
            {
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(1, 1, 96, 96, PixelFormats.Gray8, null, new byte[1], 1)) } };
                using var file = File.Create(t.At(name));
                png.Save(file);
            }
            File.WriteAllBytes(t.At("g.gif"), Gif((0, 0, 2, 2, Disposal: 1, Delay: 5, [0, 0, 0, 0])));
            var view = new BackgroundView { Preference = preference, Source = string.Join('|', t.At("a.png"), t.At("hilang.png"), t.At("g.gif"), t.At("b.png")) };
            for (var i = 0; i < 4; i++, view.Turn()) shown.Add(Path.GetFileName(view.Showing!));
            view.Source = t.At(preference == BackgroundView.Photos ? "g.gif" : "a.png");
            fallback = Path.GetFileName(view.Showing!);
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
        Assert.Equal(expected, string.Join(',', shown));
        Assert.Equal(preference == BackgroundView.Photos ? "g.gif" : "a.png", fallback); // tidak punya jenisnya: yang ada tetap tampil
    }

    // Palet: 0 merah, 1 hijau, 2 biru, 3 transparan
    [Fact]
    public void Gif_ComposesPartialFramesAndLoops()
    {
        var gif = new GifAnimation(Gif(
            (0, 0, 2, 2, Disposal: 1, Delay: 20, [0, 0, 0, 0]),
            (1, 0, 1, 1, Disposal: 1, Delay: 0, [1]),
            (0, 1, 2, 1, Disposal: 1, Delay: 5, [3, 2])));

        Assert.Equal((2, 2, 3), (gif.Image.PixelWidth, gif.Image.PixelHeight, gif.FrameCount));
        Assert.Equal(TimeSpan.FromMilliseconds(200), gif.Advance());
        Assert.Equal("RRRR", Pixels(gif));
        Assert.Equal(TimeSpan.FromMilliseconds(100), gif.Advance()); // jeda 0 dianggap 100 ms
        Assert.Equal("RGRR", Pixels(gif));
        gif.Advance();
        Assert.Equal("RGRB", Pixels(gif));
        gif.Advance();
        Assert.Equal("RRRR", Pixels(gif));
    }

    [Theory]
    [InlineData(2, "R.RR")] // area frame dikosongkan
    [InlineData(3, "RRRR")] // kembali seperti sebelum frame
    public void Gif_HonoursDisposal(int disposal, string expected)
    {
        var gif = new GifAnimation(Gif(
            (0, 0, 2, 2, Disposal: 1, Delay: 5, [0, 0, 0, 0]),
            (1, 0, 1, 1, Disposal: disposal, Delay: 5, [1]),
            (0, 0, 1, 1, Disposal: 1, Delay: 5, [3])));
        gif.Advance();
        gif.Advance();
        gif.Advance();
        Assert.Equal(expected, Pixels(gif));
    }

    private static string Pixels(GifAnimation gif)
    {
        var p = new byte[16];
        gif.Image.CopyPixels(p, 8, 0);
        return string.Concat(Enumerable.Range(0, 4).Select(i => p[i * 4 + 3] == 0 ? '.' : p[i * 4 + 2] > 0 ? 'R' : p[i * 4 + 1] > 0 ? 'G' : 'B'));
    }

    private static byte[] Gif(params (int X, int Y, int W, int H, int Disposal, int Delay, byte[] Pixels)[] frames)
    {
        List<byte> o = [.. "GIF89a"u8, 2, 0, 2, 0, 0x91, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0];
        foreach (var f in frames)
        {
            o.AddRange([0x21, 0xF9, 4, (byte)(f.Disposal << 2 | 1), (byte)f.Delay, 0, 3, 0]);
            o.AddRange([0x2C, (byte)f.X, 0, (byte)f.Y, 0, (byte)f.W, 0, (byte)f.H, 0, 0, 2]);
            int bits = 0, count = 0;
            List<byte> data = [];
            void Code(int code)
            {
                bits |= code << count;
                for (count += 3; count >= 8; count -= 8, bits >>= 8) data.Add((byte)bits);
            }
            foreach (var pixel in f.Pixels) { Code(4); Code(pixel); } // clear sebelum tiap piksel: kode tetap 3 bit
            Code(5);
            if (count > 0) data.Add((byte)bits);
            o.Add((byte)data.Count);
            o.AddRange(data);
            o.Add(0);
        }
        o.Add(0x3B);
        return [.. o];
    }
}
