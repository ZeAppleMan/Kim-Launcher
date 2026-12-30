using System.Collections.ObjectModel;
using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;
using static GameLauncher.Services.L;

namespace GameLauncher.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private static readonly TimeSpan LaunchGrace = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SaveInterval = TimeSpan.FromMinutes(1);

    private readonly GameStore _store;
    private readonly GameRunner _runner;
    private readonly Func<string?> _pickExe;
    private readonly Func<GameViewModel, bool> _confirmRemove;
    private readonly GameMover? _mover;
    private readonly Func<GameEntry, PastPlay>? _history;
    private readonly PlaytimeTracker _tracker = new();
    private GameViewModel? _selected;
    private string? _message;
    private DateTimeOffset _now, _launchBlockedUntil, _lastSave;

    public MainViewModel(GameStore store, GameDetector detector, GameRunner runner,
        Func<DetectedGame, string?> chooseRoot, Func<string?> pickExe, Func<GameViewModel, bool> confirmRemove, GameMover? mover = null,
        Func<GameEntry, PastPlay>? history = null)
    {
        (_store, _runner, _pickExe, _confirmRemove, _mover, _history) = (store, runner, pickExe, confirmRemove, mover, history);
        PlayCommand = new RelayCommand(Play, CanPlay);
        OpenLauncherCommand = new RelayCommand(OpenLauncher, () => SelectedGame?.Entry.LauncherPath is not null && !IsMoving(SelectedGame));
        AddGameCommand = new RelayCommand(AddGame);
        RemoveGameCommand = new RelayCommand(RemoveGame, () => CanEdit);

        var saved = store.Load();
        var entries = saved.Count > 0 ? saved : detector.Detect().Select(d => ToEntry(d, chooseRoot)).ToList();
        Games = new(entries.Select(e => new GameViewModel(e)));
        SelectedGame = Games.FirstOrDefault();
        var raised = Games.Count(g => AddHistory(g.Entry)) > 0;
        if (saved.Count == 0 || raised) Save();
        RecoverMove();
    }

    public ObservableCollection<GameViewModel> Games { get; }
    public RelayCommand PlayCommand { get; }
    public RelayCommand OpenLauncherCommand { get; }
    public RelayCommand AddGameCommand { get; }
    public RelayCommand RemoveGameCommand { get; }

    /// <summary>Pemindahan yang sedang jalan atau belum diselesaikan. Hanya satu dalam satu waktu.</summary>
    public MoveGameViewModel? ActiveMove { get; private set; }
    public bool HasActiveMove => ActiveMove is { State: not (MoveState.Choosing or MoveState.Done) };
    public bool AnyGameRunning => Games.Any(g => g.State == GameState.Running);
    public bool HasNoActiveMove => !HasActiveMove;

    /// <summary>Pengaturan dikunci selama folder game ini belum selesai dipindah.</summary>
    public bool CanEdit => SelectedGame is { } game && !(HasActiveMove && ActiveMove!.Game == game.Entry);

    public GameViewModel? SelectedGame
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value)) return;
            Message = null;
            Requery();
        }
    }

    /// <summary>Pemberitahuan singkat di bawah tombol Play.</summary>
    public string? Message { get => _message; set => Set(ref _message, value); }

    /// <summary>Dipanggil berkala: status game, waktu main, dan simpan otomatis.</summary>
    public void Refresh(DateTimeOffset now)
    {
        _now = now;
        var stopped = false;
        foreach (var game in Games)
        {
            var wasRunning = game.State == GameState.Running;
            var running = _runner.IsGameRunning(game.Entry);
            _tracker.Tick(game.Entry, running, now);
            game.Update(running);
            stopped |= wasRunning && !running;
            if (running && !wasRunning && game == SelectedGame) Message = null;
        }
        if (stopped || (AnyGameRunning && now - _lastSave >= SaveInterval)) Save();
        Requery();
    }

    public void Save()
    {
        try
        {
            _store.Save(Games.Select(g => g.Entry).ToList());
            _lastSave = _now;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message = T("Pengaturan gagal disimpan: {0}", e.Message);
        }
    }

    /// <summary>Memakai hasil edit dari dialog pengaturan. Waktu main hanya berubah kalau user mengisinya.</summary>
    public void ApplySettings(GameViewModel game, GameEntry edited, TimeSpan? playtime = null)
    {
        var entry = game.Entry;
        (entry.Name, entry.ExePath, entry.RootPath, entry.Arguments) = (edited.Name, edited.ExePath, edited.RootPath, edited.Arguments);
        (entry.ProcessName, entry.Mode, entry.BackgroundPath) = (edited.ProcessName, edited.Mode, edited.BackgroundPath);
        entry.IconPath = edited.IconPath;
        if (playtime is { } time) entry.Playtime = time;
        (entry.LauncherPath, entry.LauncherArguments) = (edited.LauncherPath, edited.LauncherArguments);
        game.Update(_runner.IsGameRunning(entry));
        game.EntryChanged();
        Save();
        Requery();
    }

    /// <summary>null mengembalikan ikon bawaan game.</summary>
    public void SetIcon(string? path)
    {
        if (SelectedGame is not { } game) return;
        Message = null;
        game.Entry.IconPath = path;
        game.EntryChanged();
        Save();
    }

    /// <summary>null mengembalikan latar bawaan.</summary>
    public void SetBackground(string? path)
    {
        if (SelectedGame is not { } game) return;
        Message = null;
        game.Entry.BackgroundPath = path;
        game.EntryChanged();
        Save();
    }

    /// <summary>Pemindahan yang belum selesai, atau yang baru untuk game terpilih.</summary>
    public MoveGameViewModel? BeginMove()
    {
        if (HasActiveMove) return ActiveMove;
        if (_mover is null || SelectedGame is not { } game) return null;
        SetActiveMove(new MoveGameViewModel(_mover, game.Entry, () => IsBusy(game.Entry), Save));
        return ActiveMove;
    }

    public void LanguageChanged()
    {
        Message = null; // pesan lama masih dalam bahasa sebelumnya
        foreach (var game in Games) game.EntryChanged();
        ActiveMove?.LanguageChanged();
    }

    private void RecoverMove()
    {
        try
        {
            if (_mover?.RecoverSwap() is not { } record) return;
            var entry = Games.FirstOrDefault(g => g.Entry.Id == record.GameId)?.Entry;
            SetActiveMove(new MoveGameViewModel(_mover, entry, () => entry is not null && IsBusy(entry), Save, record));
        }
        catch (Exception e) when (GameMover.IsExpected(e))
        {
            Message = e.Message;
        }
    }

    private void SetActiveMove(MoveGameViewModel move)
    {
        ActiveMove = move;
        move.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "") return; // perubahan status, bukan progress
            Notify(nameof(HasActiveMove));
            Notify(nameof(HasNoActiveMove));
            Games.FirstOrDefault(g => g.Entry == move.Game)?.EntryChanged();
            Requery();
        };
        Notify(nameof(ActiveMove));
        Notify(nameof(HasActiveMove));
        Notify(nameof(HasNoActiveMove));
        Requery();
    }

    /// <summary>Memakai angka terbesar, bukan jumlahnya: Steam dan Windows ikut mencatat waktu yang sama.</summary>
    private bool AddHistory(GameEntry entry)
    {
        if (_history?.Invoke(entry) is not { } past) return false;
        var last = PlaytimeHistory.Later(entry.LastPlayed, past.LastPlayed);
        if (past.Time <= entry.Playtime && last == entry.LastPlayed) return false;
        if (past.Time > entry.Playtime) entry.Playtime = past.Time;
        entry.LastPlayed = last;
        return true;
    }

    private bool IsBusy(GameEntry entry) => _runner.IsGameRunning(entry) || _runner.IsLauncherRunning(entry);
    private bool IsMoving(GameViewModel game) => ActiveMove is { State: MoveState.Working } move && move.Game == game.Entry;

    private bool CanPlay() => SelectedGame?.State == GameState.Ready && !IsMoving(SelectedGame) && _now >= _launchBlockedUntil;

    private void Play()
    {
        var game = SelectedGame!;
        var result = _runner.Launch(game.Entry);
        if (result == LaunchResult.Started) _launchBlockedUntil = _now + LaunchGrace;
        Show(result, game.Entry.Mode == LaunchMode.OfficialLauncher ? T("launcher resmi") : game.Name);
    }

    private void OpenLauncher() => Show(_runner.OpenLauncher(SelectedGame!.Entry), T("launcher resmi"));

    private void Show(LaunchResult result, string what)
    {
        Message = result switch
        {
            LaunchResult.Started => T("Membuka {0}...", what),
            LaunchResult.NotFound => T("File {0} tidak ditemukan. Cek lokasinya di Atur game.", what),
            LaunchResult.Failed => T("Windows gagal membuka {0}.", what),
            _ => null,
        };
        Requery();
    }

    private void AddGame()
    {
        if (_pickExe() is not { } exe) return;
        var game = Games.FirstOrDefault(g => Junction.SamePath(g.ExePath, exe));
        if (game is null)
        {
            var name = Path.GetFileNameWithoutExtension(exe);
            game = new GameViewModel(new GameEntry
            {
                Id = Guid.NewGuid().ToString("N"), Name = name,
            });
            game.Entry.UseExe(exe);
            AddHistory(game.Entry);
            game.Update(_runner.IsGameRunning(game.Entry));
            Games.Add(game);
            Save();
        }
        SelectedGame = game;
    }

    private void RemoveGame()
    {
        var game = SelectedGame!;
        if (!_confirmRemove(game)) return;
        var index = Games.IndexOf(game);
        Games.Remove(game);
        SelectedGame = Games.ElementAtOrDefault(Math.Min(index, Games.Count - 1));
        Save();
    }

    private void Requery()
    {
        PlayCommand.Requery();
        OpenLauncherCommand.Requery();
        RemoveGameCommand.Requery();
        Notify(nameof(CanEdit));
    }

    private static GameEntry ToEntry(DetectedGame found, Func<DetectedGame, string?> chooseRoot)
    {
        var entry = found.Template;
        var root = found.Roots.Count > 1 ? chooseRoot(found) : found.Roots.FirstOrDefault();
        entry.RootPath = root ?? "";
        entry.ExePath = root is null ? "" : Path.Combine(root, entry.ExePath);
        return entry;
    }
}
