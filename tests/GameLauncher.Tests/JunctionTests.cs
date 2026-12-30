using System.IO;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public class JunctionTests
{
    [Fact]
    public void Create_LinkShowsTargetFiles()
    {
        using var t = new TempDir();
        t.File(@"target\a.txt", "isi");

        Junction.Create(t.At("link"), t.At("target"));

        Assert.True(Junction.IsJunction(t.At("link")));
        Assert.False(Junction.IsJunction(t.At("target")));
        Assert.Equal(t.At("target"), Junction.GetTarget(t.At("link")));
        Assert.Equal("isi", File.ReadAllText(t.At(@"link\a.txt")));
    }

    [Theory]
    [InlineData("a b")]
    [InlineData("a&b")]
    [InlineData("%TEMP%")]
    [InlineData("a[1]")]
    public void Create_PathWithSpecialCharacters_Works(string name)
    {
        using var t = new TempDir();
        t.File($@"target {name}\a.txt", "isi");
        var link = t.At($"link {name}");

        Junction.Create(link, t.At($"target {name}"));

        Assert.Equal(t.At($"target {name}"), Junction.GetTarget(link));
        Assert.Equal("isi", File.ReadAllText(Path.Combine(link, "a.txt")));
    }

    [Fact]
    public void Create_ExistingFolder_ThrowsAndKeepsIt()
    {
        using var t = new TempDir();
        t.Dir("target");
        t.File(@"link\milik-user.txt");

        Assert.Throws<IOException>(() => Junction.Create(t.At("link"), t.At("target")));

        Assert.True(File.Exists(t.At(@"link\milik-user.txt")));
    }

    [Fact]
    public void Remove_KeepsTargetFiles()
    {
        using var t = new TempDir();
        t.File(@"target\a.txt");
        Junction.Create(t.At("link"), t.At("target"));

        Junction.Remove(t.At("link"));

        Assert.False(Directory.Exists(t.At("link")));
        Assert.True(File.Exists(t.At(@"target\a.txt")));
    }

    [Fact]
    public void Remove_RealFolder_Throws()
    {
        using var t = new TempDir();
        t.File(@"asli\a.txt");
        t.Dir("kosong");

        Assert.Throws<IOException>(() => Junction.Remove(t.At("asli")));
        Assert.Throws<IOException>(() => Junction.Remove(t.At("kosong")));

        Assert.True(File.Exists(t.At(@"asli\a.txt")));
        Assert.True(Directory.Exists(t.At("kosong")));
    }
}
