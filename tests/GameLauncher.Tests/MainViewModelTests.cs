using System.Diagnostics;
using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;
using GameLauncher.ViewModels;

namespace GameLauncher.Tests;

public sealed class MainViewModelTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
    private readonly TempDir _t = new();
    private readonly HashSet<string> _running = [];
    private readonly List<ProcessStartInfo> _started = [];
    private readonly GameStore _store;
    private Func<DetectedGame, string?> _choose = _ => throw new InvalidOperationException("tidak perlu bertanya");
    private string? _pickedExe;

    public MainViewModelTests() => _store = new GameStore(_t.At("data"));
    public void Dispose() => _t.Dispose();

    private MainViewModel Create(params GameEntry[] saved)
    {
        if (saved.Length > 0) _store.Save(saved);
        var vm = new MainViewModel(_store, new GameDetector([_t.At("E"), _t.At("H")], (_, _) => null),
            new GameRunner(i => { _started.Add(i); return null; }, _running.Contains),
            d => _choose(d), () => _pickedExe, _ => true);
        vm.Refresh(T0);
        return vm;
    }

    private GameEntry Installed(string id = "g") => new()
    {
        Id = id, Name = id, ExePath = _t.File($@"game-{id}\{id}.exe"), RootPath = _t.At($"game-{id}"), ProcessName = id,
    };

    [Fact]
    public void Status_FollowsFilesAndProcesses()
    {
        var game = Installed();
        var vm = Create(game);
        Assert.Equal("Siap", vm.SelectedGame!.StatusText);

        _running.Add("g");
        vm.Refresh(T0.AddSeconds(5));
        Assert.Equal("Sedang jalan", vm.SelectedGame.StatusText);

        _running.Clear();
        File.Delete(game.ExePath);
        vm.Refresh(T0.AddSeconds(10));
        Assert.Equal("Belum ketemu", vm.SelectedGame.StatusText);
    }

    [Fact]
    public void Status_OfficialMode_DependsOnLauncher()
    {
        var game = Installed();
        game.Mode = LaunchMode.OfficialLauncher;
        Assert.Equal("Belum ketemu", Create(game).SelectedGame!.StatusText);
        game.LauncherPath = _t.File("launcher.exe");
        Assert.Equal("Siap", Create(game).SelectedGame!.StatusText);
    }

    [Fact]
    public void Play_DisabledUnlessReady()
    {
        var vm = Create(Installed());
        Assert.True(vm.PlayCommand.CanExecute(null));
        _running.Add("g");
        vm.Refresh(T0.AddSeconds(5));
        Assert.False(vm.PlayCommand.CanExecute(null));
    }

    [Fact]
    public void Play_DoubleClick_StartsOnce()
    {
        var vm = Create(Installed());
        vm.PlayCommand.Execute(null);
        Assert.False(vm.PlayCommand.CanExecute(null));
        vm.PlayCommand.Execute(null);
        Assert.Single(_started);
        vm.Refresh(T0.AddSeconds(20)); // game gagal terbuka: boleh dicoba lagi
        Assert.True(vm.PlayCommand.CanExecute(null));
    }

    [Fact]
    public void FirstRun_MultipleRoots_AsksUser()
    {
        _t.File(@"E\Silver Palace\SilverPalaceClient.exe");
        var exe = _t.File(@"H\Silver Palace\SilverPalaceClient.exe");
        _choose = d => d.Roots[1];

        var vm = Create();

        var game = vm.Games.Single(g => g.Entry.Id == "silver-palace");
        Assert.Equal(exe, game.Entry.ExePath);
        Assert.Equal(_t.At(@"H\Silver Palace"), game.Entry.RootPath);
        Assert.Equal(3, _store.Load().Count);
    }

    [Fact]
    public void FirstRun_ChoiceSkipped_IsNotFound()
    {
        _t.File(@"E\Genshin Impact game\GenshinImpact.exe");
        _t.File(@"H\Genshin Impact game\GenshinImpact.exe");
        _choose = _ => null;
        Assert.Equal("Belum ketemu", Create().Games.Single(g => g.Entry.Id == "genshin").StatusText);
    }

    [Fact]
    public void Add_CreatesGameFromExe_AndSameExeIsNotAddedTwice()
    {
        var vm = Create(Installed());
        _pickedExe = _t.File(@"Reverse 1999\reverse1999.exe");
        vm.AddGameCommand.Execute(null);
        vm.AddGameCommand.Execute(null);

        Assert.Equal(2, vm.Games.Count);
        var added = vm.SelectedGame!.Entry;
        Assert.Equal("reverse1999", added.Name);
        Assert.Equal("reverse1999", added.ProcessName);
        Assert.Equal(_t.At("Reverse 1999"), added.RootPath);
        Assert.Equal(2, _store.Load().Count);
    }

    [Fact]
    public void Remove_DoesNotTouchGameFiles()
    {
        var game = Installed();
        var vm = Create(game, Installed("lain"));
        vm.RemoveGameCommand.Execute(null);
        Assert.Equal(["lain"], _store.Load().Select(g => g.Id));
        Assert.Equal("lain", vm.SelectedGame!.Entry.Id);
        Assert.True(File.Exists(game.ExePath));
    }

    [Fact]
    public void ApplySettings_SavesEditsAndKeepsPlaytime()
    {
        var game = Installed();
        game.Playtime = TimeSpan.FromHours(3);
        var vm = Create(game);
        var edit = vm.SelectedGame!.Entry.Clone();
        edit.Name = "Baru";
        edit.Arguments = "-dx12";
        edit.Playtime = TimeSpan.Zero; // waktu main bertambah selama dialog terbuka: jangan ditimpa

        vm.ApplySettings(vm.SelectedGame, edit);

        var saved = _store.Load().Single();
        Assert.Equal(("Baru", "-dx12", TimeSpan.FromHours(3)), (saved.Name, saved.Arguments, saved.Playtime));
    }

    [Fact]
    public void SetBackground_SavesAndCanBeCleared()
    {
        var vm = Create(Installed());
        vm.SetBackground(@"C:\a.mp4");
        Assert.Equal(@"C:\a.mp4", _store.Load().Single().BackgroundPath);
        Assert.Equal(@"C:\a.mp4", vm.SelectedGame!.BackgroundPath);
        vm.SetBackground(null);
        Assert.Null(_store.Load().Single().BackgroundPath);
    }

    [Fact]
    public void SetIcon_SavesAndFallsBackToExe()
    {
        var vm = Create(Installed());
        var exe = vm.SelectedGame!.ExePath;
        Assert.Equal(exe, vm.SelectedGame.IconSource);
        vm.SetIcon(@"C:\logo.png");
        Assert.Equal(@"C:\logo.png", _store.Load().Single().IconPath);
        Assert.Equal(@"C:\logo.png", vm.SelectedGame.IconSource);

        var edited = vm.SelectedGame.Entry.Clone();
        edited.IconPath = null;
        vm.ApplySettings(vm.SelectedGame, edited);
        Assert.Null(_store.Load().Single().IconPath);
        Assert.Equal(exe, vm.SelectedGame.IconSource);
    }

    [Fact]
    public void PastPlaytime_RaisesButNeverLowersOrDoubles()
    {
        var game = Installed();
        game.Playtime = TimeSpan.FromHours(5);
        var past = new PastPlay(TimeSpan.FromHours(80), T0.AddDays(-1));
        MainViewModel Open() => new(_store, new GameDetector([], (_, _) => null), new GameRunner(_ => null, _ => false), _ => null, () => null, _ => true, history: _ => past);

        _store.Save([game]);
        Assert.Equal(TimeSpan.FromHours(80), Open().Games[0].Entry.Playtime);
        Assert.Equal(T0.AddDays(-1), _store.Load()[0].LastPlayed);
        Assert.Equal(TimeSpan.FromHours(80), Open().Games[0].Entry.Playtime);
        past = new PastPlay(TimeSpan.FromHours(1), T0.AddDays(-9));
        var entry = Open().Games[0].Entry;
        Assert.Equal((TimeSpan.FromHours(80), (DateTimeOffset?)T0.AddDays(-1)), (entry.Playtime, entry.LastPlayed));
    }

    [Fact]
    public void ApplySettings_ChangesPlaytimeOnlyWhenAsked()
    {
        var vm = Create(Installed());
        var game = vm.SelectedGame!;
        var edited = game.Entry.Clone();
        game.Entry.Playtime = TimeSpan.FromMinutes(7); // bertambah selama dialog terbuka
        vm.ApplySettings(game, edited);
        Assert.Equal(TimeSpan.FromMinutes(7), game.Entry.Playtime);
        vm.ApplySettings(game, edited, TimeSpan.FromHours(300));
        Assert.Equal(TimeSpan.FromHours(300), _store.Load().Single().Playtime);
    }

    [Fact]
    public void AnyGameRunning_FollowsProcesses()
    {
        var vm = Create(Installed());
        Assert.False(vm.AnyGameRunning);
        _running.Add("g");
        vm.Refresh(T0.AddSeconds(5));
        Assert.True(vm.AnyGameRunning);
    }

    [Fact]
    public void UseExe_UpdatesDerivedFieldsOnlyWhenNeeded()
    {
        var game = new GameEntry { ExePath = @"E:\Silver Palace\SilverPalaceClient.exe", RootPath = @"E:\Silver Palace", ProcessName = "SilverPalaceClient-Win64-Shipping" };
        game.UseExe(@"H:\Silver Palace\SilverPalaceClient.exe");
        Assert.Equal((@"H:\Silver Palace", "SilverPalaceClient-Win64-Shipping"), (game.RootPath, game.ProcessName));

        var manual = new GameEntry { ExePath = @"E:\A\a.exe", RootPath = @"E:\A", ProcessName = "a" };
        manual.UseExe(@"E:\A\bin\b.exe");
        Assert.Equal((@"E:\A", "b"), (manual.RootPath, manual.ProcessName));
    }

    [Fact]
    public void Refresh_SavesPlaytimeWhenGameStops()
    {
        var vm = Create(Installed());
        _running.Add("g");
        vm.Refresh(T0.AddSeconds(5));
        vm.Refresh(T0.AddSeconds(10));
        _running.Clear();
        vm.Refresh(T0.AddSeconds(15));
        Assert.Equal(TimeSpan.FromSeconds(5), _store.Load().Single().Playtime);
    }

    [Theory]
    [InlineData(0, "Belum pernah dimainkan")]
    [InlineData(20, "Kurang dari 1 menit")]
    [InlineData(45 * 60, "45 menit")]
    [InlineData(90 * 60, "1 jam 30 menit")]
    [InlineData(100 * 3600, "100 jam 0 menit")]
    public void PlaytimeText(int seconds, string expected)
    {
        var game = Installed();
        game.Playtime = TimeSpan.FromSeconds(seconds);
        Assert.Equal(expected, new GameViewModel(game).PlaytimeText);
    }
}
