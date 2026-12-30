using System.IO;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public class GameDetectorTests
{
    private const string Hyp = @"Software\Cognosphere\HYP\1_0";

    private static DetectedGame Find(string id, string[] drives, Dictionary<(string, string), string>? registry = null) =>
        new GameDetector(drives, (key, name) => registry?.GetValueOrDefault((key, name)))
            .Detect().Single(g => g.Template.Id == id);

    [Fact]
    public void Detect_UsesGenshinRegistryPath()
    {
        using var t = new TempDir();
        t.File(@"Kikir Impact\Genshin Impact game\GenshinImpact.exe");
        var root = t.At(@"Kikir Impact\Genshin Impact game");

        var game = Find("genshin", [], new() { [(Hyp + @"\hk4e_global", "GameInstallPath")] = root });

        Assert.Equal([root], game.Roots);
        Assert.Equal("GenshinImpact", game.Template.ProcessName);
        Assert.Equal("--game=hk4e_global", game.Template.LauncherArguments);
    }

    [Fact]
    public void Detect_RegistryPathWithoutExe_IsIgnored()
    {
        using var t = new TempDir();
        var game = Find("genshin", [], new() { [(Hyp + @"\hk4e_global", "GameInstallPath")] = t.Dir("kosong") });
        Assert.Empty(game.Roots);
    }

    [Fact]
    public void Detect_TwoSilverPalaceCopies_ReturnsBoth()
    {
        using var t = new TempDir();
        t.File(@"E\Silver Palace\SilverPalaceClient.exe");
        t.File(@"H\Games\Silver Palace\SilverPalaceClient.exe");

        var game = Find("silver-palace", [t.At("E"), t.At("H")]);

        Assert.Equal(2, game.Roots.Count);
    }

    [Fact]
    public void Detect_JunctionToSameFolder_ReturnsOne()
    {
        using var t = new TempDir();
        t.Dir("E");
        t.File(@"H\EndField Game\Endfield.exe");
        Junction.Create(t.At(@"E\EndField Game"), t.At(@"H\EndField Game"));

        var game = Find("endfield", [t.At("E"), t.At("H")]);

        Assert.Equal([t.At(@"H\EndField Game")], game.Roots);
    }

    [Fact]
    public void Detect_FindsOfficialLaunchersFromRegistry()
    {
        using var t = new TempDir();
        var hyp = t.File(@"HoYoPlay\launcher.exe");
        var gryph = t.File(@"GRYPHLINK\Launcher.exe");
        var registry = new Dictionary<(string, string), string>
        {
            [(Hyp, "InstallPath")] = t.At("HoYoPlay"),
            [(@"Software\GRYPHLINK\Launcher\*", "install_path")] = t.At("GRYPHLINK"),
        };

        Assert.Equal(hyp, Find("genshin", [], registry).Template.LauncherPath);
        Assert.Equal(gryph, Find("endfield", [], registry).Template.LauncherPath);
    }

    [Theory]
    [InlineData(@"SILVERPALACE\Silver Palace")]
    [InlineData(@"Games\SILVERPALACE\Silver Palace")]
    public void Detect_GameInsideAnotherFolder_IsFound(string folder)
    {
        using var t = new TempDir();
        t.File(Path.Combine(folder, "SilverPalaceClient.exe"));

        Assert.Equal([t.At(folder)], Find("silver-palace", [t.Path]).Roots);
    }

    [Fact]
    public void Detect_EndfieldInsideItsLauncherFolder_IsFound()
    {
        using var t = new TempDir();
        t.File(@"Endfields\GRYPHLINK\games\EndField Game\Endfield.exe");

        var game = Find("endfield", [], new() { [(@"Software\GRYPHLINK\Launcher\*", "install_path")] = t.At(@"Endfields\GRYPHLINK") });

        Assert.Equal([t.At(@"Endfields\GRYPHLINK\games\EndField Game")], game.Roots);
    }

    [Fact]
    public void Detect_FindsSilverPalaceLauncherFromRegistry()
    {
        using var t = new TempDir();
        var launcher = t.File(@"SILVERPALACE\Launcher.exe");

        var game = Find("silver-palace", [], new()
        {
            [(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\SilverPalaceLauncherGlobal", "InstallLocation")] = t.At("SILVERPALACE"),
        });

        Assert.Equal(launcher, game.Template.LauncherPath);
    }

    [Fact]
    public void Detect_NothingInstalled_ReturnsThreeWithEmptyRoots()
    {
        var games = new GameDetector([@"Q:\tidak-ada\"], (_, _) => null).Detect();

        Assert.Equal(GameDetector.KnownIds, games.Select(g => g.Template.Id));
        Assert.All(games, g => Assert.Empty(g.Roots));
    }

    [Fact]
    public void Detect_GamesThatRefuseDirectLaunch_UseOfficialLauncher()
    {
        var modes = new GameDetector([], (_, _) => null).Detect().ToDictionary(g => g.Template.Id, g => g.Template.Mode);
        Assert.Equal(Models.LaunchMode.OfficialLauncher, modes["silver-palace"]);
        Assert.Equal(Models.LaunchMode.OfficialLauncher, modes["endfield"]);
        Assert.Equal(Models.LaunchMode.Direct, modes["genshin"]);
    }
}
