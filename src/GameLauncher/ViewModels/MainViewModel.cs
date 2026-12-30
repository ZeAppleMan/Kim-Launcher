using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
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
    private readonly Func<GameEntry, Task<AutoPlayResult>>? _autoPlay;
    private readonly Func<GameEntry, string?>? _findArt;
    private readonly Func<Func<GameEntry, PastPlay>>? _history;
    private readonly PlaytimeTracker _tracker = new();
    private GameViewModel? _selected;
    private string? _message;
    private bool _autoPlaying;
    private DateTimeOffset _now, _launchBlockedUntil, _lastSave;

    public MainViewModel(GameStore store, GameDetector detector, GameRunner runner,
        Func<DetectedGame, string?> chooseRoot, Func<string?> pickExe, Func<GameViewModel, bool> confirmRemove, GameMover? mover = null,
        Func<GameEntry, Task<AutoPlayResult>>? autoPlay = null, Func<GameEntry, string?>? findArt = null, Func<Func<GameEntry, PastPlay>>? history = null)
    {
        (_store, _runner, _pickExe, _confirmRemove, _mover) = (store, runner, pickExe, confirmRemove, mover);
        (_autoPlay, _findArt, _history) = (autoPlay, findArt, history);
        PlayCommand = new RelayCommand(Play, CanPlay);
        OpenLauncherCommand = new RelayCommand(OpenLauncher, () => SelectedGame?.Entry.LauncherPath is not null && !IsMoving(SelectedGame));
        AddGameCommand = new RelayCommand(AddGame);
        RemoveGameCommand = new RelayCommand(RemoveGame, () => CanEdit);

        var saved = store.Load();
        if (saved is not null) FillMissing(saved, detector);
        var entries = saved ?? detector.Detect().Select(d => ToEntry(d, chooseRoot)).ToList();
        Games = new(entries.Select(e => new GameViewModel(e, findArt)));
        SelectedGame = Games.FirstOrDefault();
        var raised = AddHistory(Games.Select(g => g.Entry));
        if (saved is null || raised) Save();
        if (store.CorruptBackup is { } backup) Message = T("Daftar game rusak dan dibuat ulang. File lamanya disimpan di {0}", backup);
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
            game.Update(running, _runner.IsLauncherOpen(game.Entry));
            stopped |= wasRunning && !running;
            if (running && !wasRunning && game == SelectedGame) Message = null;
        }
        if (stopped || (AnyGameRunning && now - _lastSave >= SaveInterval)) Save();
        Requery();
    }

    /// <summary>Kalau server tidak menjawab, versi yang sudah diketahui tetap dipakai.</summary>
    public Task CheckUpdatesAsync(Func<string, Task<string?>> latest) => Task.WhenAll(Games.ToList().Select(async game =>
    {
        if (await latest(game.Entry.Id) is not { } version) return;
        game.LatestVersion = version;
        game.Update(_runner.IsGameRunning(game.Entry), _runner.IsLauncherOpen(game.Entry));
    }));

    /// <summary>Berita game terpilih, diambil sekali per game selama app terbuka.</summary>
    public async Task LoadNewsAsync(Func<GameEntry, Task<News?>> load, Func<NewsBanner, Task<(ImageSource? Image, string Title)>> loadBanner)
    {
        if (SelectedGame is not { News: null } game) return;
        var language = Current.Code;
        if (await load(game.Entry) is not { } news || language != Current.Code) return;
        var shown = new NewsViewModel(news, loadBanner);
        await shown.TurnAsync(1);
        if (language == Current.Code) game.News = shown;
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

    /// <summary>Memakai hasil edit dari dialog pengaturan. Waktu main tidak ikut, karena hanya boleh berasal dari catatan.</summary>
    public void ApplySettings(GameViewModel game, GameEntry edited)
    {
        var entry = game.Entry;
        if (entry.ExePath != edited.ExePath) game.News = null; // bisa jadi game lain
        (entry.Name, entry.ExePath, entry.RootPath, entry.Arguments) = (edited.Name, edited.ExePath, edited.RootPath, edited.Arguments);
        (entry.ProcessName, entry.Mode, entry.BackgroundPath) = (edited.ProcessName, edited.Mode, edited.BackgroundPath);
        (entry.IconPath, entry.SteamAppId) = (edited.IconPath, edited.SteamAppId);
        (entry.LauncherPath, entry.LauncherArguments, entry.AutoPlay) = (edited.LauncherPath, edited.LauncherArguments, edited.AutoPlay);
        game.Update(_runner.IsGameRunning(entry), _runner.IsLauncherOpen(entry));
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

    /// <summary>null mengembalikan gambar otomatis atau latar bawaan.</summary>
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
        foreach (var game in Games)
        {
            game.News = null; // beritanya masih dalam bahasa sebelumnya
            game.EntryChanged();
        }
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
    private bool AddHistory(IEnumerable<GameEntry> entries) => _history?.Invoke() is { } find && entries.Count(e => Raise(e, find(e))) > 0;

    private static bool Raise(GameEntry entry, PastPlay past)
    {
        var last = PlaytimeHistory.Later(entry.LastPlayed, past.LastPlayed);
        if (past.Time <= entry.Playtime && last == entry.LastPlayed) return false;
        if (past.Time > entry.Playtime) entry.Playtime = past.Time;
        entry.LastPlayed = last;
        return true;
    }

    private bool IsBusy(GameEntry entry) => _runner.IsGameRunning(entry) || _runner.IsLauncherRunning(entry);
    private bool IsMoving(GameViewModel game) => ActiveMove is { State: MoveState.Working } move && move.Game == game.Entry;

    private bool CanPlay() => SelectedGame is { State: GameState.Ready, LauncherOpen: false } && !IsMoving(SelectedGame) && !_autoPlaying && _now >= _launchBlockedUntil;

    private void Play()
    {
        var game = SelectedGame!;
        if (game.NeedsUpdate)
        {
            OpenLauncher();
            return;
        }
        var result = _runner.Launch(game.Entry);
        if (result == LaunchResult.Started) _launchBlockedUntil = _now + LaunchGrace;
        Show(result, game.Entry.Mode == LaunchMode.OfficialLauncher ? T("launcher resmi") : game.Name);
        if (result == LaunchResult.Started && _autoPlay is not null && game.Entry is { Mode: LaunchMode.OfficialLauncher, AutoPlay: true })
            _ = AutoPlayAsync(game);
    }

    private async Task AutoPlayAsync(GameViewModel game)
    {
        _autoPlaying = true;
        Requery();
        var result = AutoPlayResult.NoButton;
        try { result = await _autoPlay!(game.Entry); }
        catch (Exception) { } // error apa pun berarti gagal diklik; Play tidak boleh terkunci terus
        _autoPlaying = false;
        if (result != AutoPlayResult.Started && game == SelectedGame)
            Message = result == AutoPlayResult.NoButton
                ? T("Tombol Play di launcher resmi tidak ketemu. Klik sendiri di sana.")
                : T("Play di launcher resmi sudah diklik, tapi game belum kebuka. Cek launcher resminya.");
        Requery();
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
            }, _findArt);
            game.Entry.UseExe(exe);
            AddHistory([game.Entry]);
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

    /// <summary>Melengkapi lokasi yang dulu belum ketemu. Lokasi yang sudah terisi tidak diubah.</summary>
    private static void FillMissing(List<GameEntry> saved, GameDetector detector)
    {
        if (!saved.Any(g => GameDetector.KnownIds.Contains(g.Id) && (g.ExePath.Length == 0 || g.LauncherPath is null))) return;
        foreach (var found in detector.Detect())
        {
            if (saved.Find(g => g.Id == found.Template.Id) is not { } entry) continue;
            entry.LauncherPath ??= found.Template.LauncherPath;
            if (entry.ExePath.Length > 0 || found.Roots.Count != 1) continue;
            entry.RootPath = found.Roots[0];
            entry.ExePath = Path.Combine(entry.RootPath, found.Template.ExePath);
        }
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
