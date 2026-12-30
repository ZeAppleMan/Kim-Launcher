using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;
using GameLauncher.ViewModels;

namespace GameLauncher.Tests;

public sealed class MoveGameViewModelTests : IDisposable
{
    private readonly TempDir _t = new();
    private readonly GameStore _store;
    private readonly MoveJournal _journal;
    private readonly GameMover _mover;
    private readonly GameEntry _game;
    private readonly HashSet<string> _running = [];

    public MoveGameViewModelTests()
    {
        _store = new GameStore(_t.At("data"));
        _journal = new MoveJournal(_t.At("data"));
        _mover = new GameMover(_journal, (_, _) => false, _ => new DriveFacts(long.MaxValue, "NTFS"));
        _t.File(@"E\Game\bin\g.exe", "exe");
        _t.Dir("H");
        _game = new GameEntry { Id = "g", Name = "Game", RootPath = _t.At(@"E\Game"), ExePath = _t.At(@"E\Game\bin\g.exe"), ProcessName = "g" };
        _store.Save([_game]);
    }

    public void Dispose() => _t.Dispose();

    private string Dest => _t.At(@"H\Game");

    private MainViewModel Main()
    {
        var vm = new MainViewModel(_store, new GameDetector([], (_, _) => null),
            new GameRunner(_ => null, _running.Contains), _ => null, () => null, _ => true, _mover);
        vm.Refresh(DateTimeOffset.Now);
        return vm;
    }

    private async Task<(MainViewModel Main, MoveGameViewModel Move)> Moved()
    {
        var main = Main();
        var move = main.BeginMove()!;
        await move.ChooseDestinationAsync(_t.At("H"));
        await move.StartAsync();
        return (main, move);
    }

    [Fact]
    public async Task Start_DisabledWhenPlanHasError()
    {
        _running.Add("g");
        var move = Main().BeginMove()!;
        Assert.False(move.StartCommand.CanExecute(null));
        await move.ChooseDestinationAsync(_t.At("H"));
        Assert.NotNull(move.Plan!.Error);
        Assert.False(move.StartCommand.CanExecute(null));

        _running.Clear();
        await move.ChooseDestinationAsync(_t.At("H"));
        Assert.True(move.StartCommand.CanExecute(null));
    }

    [Fact]
    public async Task Start_GameOpenedAfterCheck_DoesNotMove()
    {
        var move = Main().BeginMove()!;
        await move.ChooseDestinationAsync(_t.At("H"));
        _running.Add("g");
        await move.StartAsync();
        Assert.False(Directory.Exists(Dest));
        Assert.NotNull(move.Plan!.Error);
    }

    [Fact]
    public async Task Success_UpdatesRootAndExePathAndSaves()
    {
        var (main, move) = await Moved();
        var saved = _store.Load()!.Single();
        Assert.Equal(Dest, saved.RootPath);
        Assert.Equal(_t.At(@"H\Game\bin\g.exe"), saved.ExePath);
        Assert.Equal(MoveState.AwaitingConfirm, move.State);
        Assert.True(main.HasActiveMove);
        Assert.False(main.RemoveGameCommand.CanExecute(null));
    }

    [Fact]
    public async Task Restore_RevertsPaths()
    {
        var (main, move) = await Moved();
        await move.RestoreAsync();
        var saved = _store.Load()!.Single();
        Assert.Equal(_t.At(@"E\Game"), saved.RootPath);
        Assert.Equal(_t.At(@"E\Game\bin\g.exe"), saved.ExePath);
        Assert.Equal(MoveState.Done, move.State);
        Assert.Contains(Dest, move.Message); // user diberi tahu salinan yang tersisa
        Assert.False(main.HasActiveMove);
    }

    [Fact]
    public async Task Restore_WhileGameRunning_ChangesNothing()
    {
        var (_, move) = await Moved();
        _running.Add("g");
        await move.RestoreAsync();
        Assert.Equal(MoveState.AwaitingConfirm, move.State);
        Assert.Equal(Dest, _store.Load()!.Single().RootPath);
        Assert.NotNull(move.Message);
    }

    [Fact]
    public async Task Restore_Fails_KeepsNewPaths()
    {
        var (_, move) = await Moved();
        Directory.Move(_t.At(@"E\Game.launcher-backup"), _t.At("hilang"));
        await move.RestoreAsync();
        Assert.Equal(Dest, _store.Load()!.Single().RootPath);
        Assert.NotNull(move.Message);
    }

    [Fact]
    public async Task DeleteBackup_FinishesMove()
    {
        var (main, move) = await Moved();
        await move.DeleteBackupAsync();
        Assert.Equal(MoveState.Done, move.State);
        Assert.False(main.HasActiveMove);
        Assert.False(Directory.Exists(_t.At(@"E\Game.launcher-backup")));
    }

    [Fact]
    public async Task Play_DisabledWhileMoving()
    {
        var main = Main();
        var move = main.BeginMove()!;
        await move.ChooseDestinationAsync(_t.At("H"));
        Assert.True(main.PlayCommand.CanExecute(null));

        var moving = move.StartAsync();
        Assert.Equal(MoveState.Working, move.State);
        Assert.False(main.PlayCommand.CanExecute(null));
        await moving;
        Assert.True(main.PlayCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cancel_ReturnsToChoosing()
    {
        File.WriteAllBytes(_t.At(@"E\Game\besar.pak"), new byte[80_000_000]);
        var move = Main().BeginMove()!;
        await move.ChooseDestinationAsync(_t.At("H"));
        var moving = move.StartAsync();
        move.CancelCommand.Execute(null);
        await moving;
        Assert.Equal(MoveState.Choosing, move.State);
        Assert.Equal(_t.At(@"E\Game"), _store.Load()!.Single().RootPath);
        Assert.False(Directory.Exists(Dest));
    }

    [Fact]
    public async Task Startup_InterruptedCopy_CanResumeOrDiscard()
    {
        _journal.Save(new MoveRecord("g", _t.At(@"E\Game"), Dest, _t.At(@"E\Game.launcher-backup"), false, MoveStage.Copying));
        _t.File(@"H\Game\bin\g.exe", "sepotong");

        var move = Main().ActiveMove!;
        Assert.Equal(MoveState.Interrupted, move.State);
        await move.ResumeAsync();
        Assert.Equal(MoveState.AwaitingConfirm, move.State);
        Assert.Equal(Dest, _store.Load()!.Single().RootPath);
    }

    [Fact]
    public async Task Startup_InterruptedCopy_Discard()
    {
        _journal.Save(new MoveRecord("g", _t.At(@"E\Game"), Dest, _t.At(@"E\Game.launcher-backup"), false, MoveStage.Copying));
        _t.File(@"H\Game\bin\g.exe", "sepotong");
        var main = Main();
        await main.ActiveMove!.DiscardAsync();
        Assert.False(main.HasActiveMove);
        Assert.False(Directory.Exists(Dest));
        Assert.True(File.Exists(_game.ExePath));
    }

    [Fact]
    public async Task Startup_MovedButPathsNotSaved_FixesPaths()
    {
        await _mover.MoveAsync(_game, _mover.Check(_game, _t.At("H"), false), null, default);

        var main = Main();

        Assert.Equal(MoveState.AwaitingConfirm, main.ActiveMove!.State);
        Assert.Equal(_t.At(@"H\Game\bin\g.exe"), _store.Load()!.Single().ExePath);
    }

    [Fact]
    public async Task Forget_AvailableAfterFailure_ListsRemainingFolders()
    {
        var (main, move) = await Moved();
        Assert.False(move.CanForget);
        Junction.Remove(_t.At(@"E\Game")); // launcher resmi mengganti junction dengan folder biasa
        _t.File(@"E\Game\baru.txt");

        await move.DeleteBackupAsync();
        Assert.True(move.CanForget);
        await move.ForgetAsync();

        Assert.Equal(MoveState.Done, move.State);
        Assert.False(main.HasActiveMove);
        Assert.Contains(Dest, move.Message);
        Assert.Contains(_t.At(@"E\Game.launcher-backup"), move.Message);
        Assert.True(File.Exists(_t.At(@"E\Game.launcher-backup\bin\g.exe")));
        Assert.Null(_journal.Load());
    }

    [Fact]
    public void Startup_CorruptJournal_TellsUser()
    {
        _t.File(@"data\move-journal.json", "{rusak");
        var main = Main();
        Assert.False(main.HasActiveMove);
        Assert.Contains(".launcher-backup", main.Message);
    }
}
