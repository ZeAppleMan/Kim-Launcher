using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public sealed class PlaytimeHistoryTests : IDisposable
{
    private readonly TempDir _t = new();
    public void Dispose() => _t.Dispose();

    private string Write(string path, string text)
    {
        var file = _t.File(path);
        File.WriteAllText(file, text);
        return file;
    }

    private GameEntry SteamGame()
    {
        Write(@"lib\steamapps\appmanifest_1.acf", "\"AppState\" { \"appid\" \"1\" \"installdir\" \"Lain\" }");
        Write(@"lib\steamapps\appmanifest_33.acf", "\"AppState\"\n{\n\t\"appid\"\t\t\"33\"\n\t\"installdir\"\t\t\"GIRLS' X\"\n}");
        return new GameEntry { ExePath = _t.At(@"lib\steamapps\common\GIRLS' X\bin\x.exe"), RootPath = _t.At(@"lib\steamapps\common\GIRLS' X\bin"), ProcessName = "x" };
    }

    private static byte[] Usage(TimeSpan focus, DateTime? last = null)
    {
        var data = new byte[72];
        BitConverter.GetBytes((uint)focus.TotalMilliseconds).CopyTo(data, 12);
        if (last is { } l) BitConverter.GetBytes(l.ToFileTime()).CopyTo(data, 60);
        return data;
    }

    [Fact]
    public void Steam_ReadsTotalOfThatGameOnly()
    {
        var game = SteamGame();
        Write(@"steam\userdata\7\config\localconfig.vdf", """
            "Root" { "Other" { "33" { "x" "1" } }
              "apps" { "1" { "Playtime" "9999" }
                "33" { "cloud" { "Playtime" "8888" } "LastPlayed" "1700000000" "Playtime2wks" "66" "Playtime" "4811" } } }
            """);
        Write(@"steam\userdata\8\config\localconfig.vdf", "\"33\" { \"Playtime\" \"10\" }");
        var past = new PlaytimeHistory(_t.At("steam"), () => []).Find(game);
        Assert.Equal(TimeSpan.FromMinutes(4811), past.Time);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), past.LastPlayed);
    }

    [Fact]
    public void Steam_MissingOrBroken_IsIgnored()
    {
        var game = SteamGame();
        Assert.Equal(TimeSpan.Zero, new PlaytimeHistory(null, () => []).Find(game).Time);
        Assert.Equal(TimeSpan.Zero, new PlaytimeHistory(_t.At("tidak-ada"), () => []).Find(game).Time);
        Write(@"steam\userdata\7\config\localconfig.vdf", "\"33\" { \"Playtime\" \"ngawur");
        Assert.Equal(TimeSpan.Zero, new PlaytimeHistory(_t.At("steam"), () => []).Find(game).Time);
    }

    [Fact]
    public void Windows_CountsOnlyThisGamesProcess()
    {
        var last = new DateTime(2026, 5, 1, 8, 0, 0);
        var game = new GameEntry { ExePath = @"E:\Palace\Client.exe", RootPath = @"E:\Palace", ProcessName = "Client-Shipping" };
        var past = new PlaytimeHistory(null, () =>
        [
            (@"E:\Palace\Bin\Client-Shipping.exe", Usage(TimeSpan.FromHours(2), last)),
            (@"E:\Palace\Client.exe", Usage(TimeSpan.FromHours(50))),
            (@"E:\Palace2\Client-Shipping.exe", Usage(TimeSpan.FromHours(60))),
            (@"E:\Palace\Bin\Client-Shipping.exe", new byte[8]),
        ]).Find(game);
        Assert.Equal((TimeSpan.FromHours(2), (DateTimeOffset?)last), (past.Time, past.LastPlayed));
        Assert.Equal(TimeSpan.Zero, new PlaytimeHistory(null, () => throw new IOException()).Find(game).Time);
    }

    [Theory]
    [InlineData("120", 120.0)]
    [InlineData("1,5", 1.5)]
    [InlineData(" 1.5 ", 1.5)]
    [InlineData("0", 0.0)]
    [InlineData("-1", null)]
    [InlineData("abc", null)]
    [InlineData("", null)]
    [InlineData("9999999", null)]
    public void ParseHours_AcceptsBothSeparators(string text, double? hours) =>
        Assert.Equal(hours is { } h ? TimeSpan.FromHours(h) : null, PlaytimeHistory.ParseHours(text));
}
