using System.Globalization;
using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;
using static GameLauncher.Services.L;

namespace GameLauncher.ViewModels;

/// <summary>Stuck: folder asal dan cadangan sama-sama tidak terlihat, misalnya karena drive dilepas.</summary>
public enum MoveState { Choosing, Working, Interrupted, AwaitingConfirm, Stuck, Done }

public sealed class MoveGameViewModel : ViewModelBase
{
    private readonly GameMover _mover;
    private readonly GameEntry? _game;
    private readonly Func<bool> _isBusy;
    private readonly Action _saveGames;
    private CancellationTokenSource? _cancel;
    private MoveRecord? _record;
    private MovePlan? _plan;
    private MoveProgress? _progress;
    private MoveState _state;
    private string? _message;
    private bool _failed;

    /// <param name="game">null kalau game dari pemindahan terputus sudah tidak ada di daftar.</param>
    /// <param name="isBusy">Apakah game atau launcher resminya sedang jalan.</param>
    public MoveGameViewModel(GameMover mover, GameEntry? game, Func<bool> isBusy, Action saveGames, MoveRecord? interrupted = null)
    {
        (_mover, _game, _isBusy, _saveGames) = (mover, game, isBusy, saveGames);
        StartCommand = new RelayCommand(() => _ = StartAsync(), () => State == MoveState.Choosing && Plan is { Error: null });
        CancelCommand = new RelayCommand(() => _cancel?.Cancel(), () => State == MoveState.Working && _cancel is not null);
        ResumeCommand = new RelayCommand(() => _ = ResumeAsync(), () => State == MoveState.Interrupted);
        DiscardCommand = new RelayCommand(() => _ = DiscardAsync(), () => State == MoveState.Interrupted);
        DeleteBackupCommand = new RelayCommand(() => _ = DeleteBackupAsync(), () => State == MoveState.AwaitingConfirm);
        RestoreCommand = new RelayCommand(() => _ = RestoreAsync(), () => State == MoveState.AwaitingConfirm && _record?.Stage == MoveStage.AwaitingConfirm);
        if (interrupted is not null) Adopt(interrupted);
    }

    public RelayCommand StartCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand ResumeCommand { get; }
    public RelayCommand DiscardCommand { get; }
    public RelayCommand DeleteBackupCommand { get; }
    public RelayCommand RestoreCommand { get; }

    public GameEntry? Game => _game;
    public string Name => _game?.Name ?? "Game";
    public void LanguageChanged() => Notify("");
    public string Heading => T("Pindahkan {0}", Name);
    public string Source => _record?.Source ?? _game?.RootPath ?? "";
    public string? Destination => _record?.Destination ?? Plan?.Destination;
    public string? Backup => _record?.Backup;

    public MoveState State
    {
        get => _state;
        private set
        {
            _state = value;
            Notify("");
            foreach (var command in new[] { StartCommand, CancelCommand, ResumeCommand, DiscardCommand, DeleteBackupCommand, RestoreCommand })
                command.Requery();
        }
    }

    public MovePlan? Plan
    {
        get => _plan;
        private set { _plan = value; Notify(""); StartCommand.Requery(); }
    }

    public MoveProgress? Progress
    {
        get => _progress;
        private set { _progress = value; Notify(nameof(Percent)); Notify(nameof(ProgressText)); Notify(nameof(Summary)); }
    }

    public string? Message { get => _message; private set => Set(ref _message, value); }
    public double Percent => Progress is { TotalBytes: > 0 } p ? 100.0 * p.DoneBytes / p.TotalBytes : 0;
    public string ProgressText => Progress is { } p ? T("{0}: {1} dari {2}", p.Phase, Size(p.DoneBytes), Size(p.TotalBytes)) : T("Menyiapkan...");
    public string? SizeText => Plan is { Error: null } p ? T("{0}, sisa ruang di tujuan {1}", Size(p.Bytes), Size(p.FreeBytes)) : null;

    public string? Warning => Plan is { Error: null, Linked: false }
        ? T("Drive asal bukan NTFS, jadi path lama tidak bisa dihubungkan. Setelah pindah, launcher resmi harus diarahkan ke lokasi baru lewat pengaturannya.")
        : null;

    /// <summary>Kalimat untuk banner di jendela utama.</summary>
    public string Summary => State switch
    {
        MoveState.Working => T("Memindahkan {0}. {1}", Name, ProgressText),
        MoveState.Interrupted => T("Pemindahan {0} terputus.", Name),
        MoveState.AwaitingConfirm when _record?.Stage == MoveStage.DeletingBackup => T("Salinan lama {0} belum selesai dihapus.", Name),
        MoveState.AwaitingConfirm => T("{0} sudah dipindah. Coba mainkan dulu sebelum menyelesaikannya.", Name),
        MoveState.Stuck when Directory.Exists(_record?.Backup) =>
            T("Pemindahan {0} terputus. Game yang asli aman di {1}, tapi folder lamanya sudah terisi file lain.", Name, _record!.Backup),
        MoveState.Stuck when Directory.Exists(_record?.Destination) =>
            T("Pemindahan {0} terputus. Game ada di {1}, tapi folder lamanya sudah terisi file lain.", Name, _record!.Destination),
        MoveState.Stuck => T("Folder {0} tidak terlihat. Sambungkan lagi drive-nya, lalu buka ulang launcher.", Name),
        _ => "",
    };

    public string FinishText => _record?.Backup is null ? T("Selesai") : T("Hapus salinan lama");

    public async Task ChooseDestinationAsync(string parent)
    {
        Message = null;
        _parent = parent;
        Plan = await CheckAsync();
    }

    private string _parent = "";

    private Task<MovePlan> CheckAsync()
    {
        var busy = _isBusy();
        return Task.Run(() => _mover.Check(_game!, _parent, busy));
    }

    public Task StartAsync() => !StartCommand.CanExecute(null) ? Task.CompletedTask : TransferAsync(async (progress, ct) =>
    {
        // Keadaan bisa berubah sejak folder dipilih, misalnya game baru dibuka.
        var plan = await CheckAsync();
        Plan = plan;
        return plan.Error is null ? await _mover.MoveAsync(_game!, plan, progress, ct, _isBusy) : null;
    });

    public Task ResumeAsync() => !ResumeCommand.CanExecute(null) ? Task.CompletedTask : TransferAsync(async (progress, ct) =>
    {
        if (_isBusy()) throw new InvalidOperationException(T("Tutup dulu game dan launcher resminya."));
        return await _mover.ResumeAsync(_record!, progress, ct, _isBusy);
    });

    public async Task DiscardAsync()
    {
        if (await TryAsync(() => _mover.Discard(_record!))) Finish(T("Pemindahan dibatalkan. Game tetap di lokasi lama."));
    }

    public async Task DeleteBackupAsync()
    {
        if (await TryAsync(() => _mover.DeleteBackup(_record!))) Finish(T("Pemindahan selesai."));
    }

    public async Task RestoreAsync()
    {
        if (_isBusy())
        {
            Message = T("Tutup dulu game dan launcher resminya.");
            return;
        }
        var record = _record!;
        // Path disimpan lebih dulu: kalau app mati di tengah, saat mulai lagi path disesuaikan dengan catatan pemindahan.
        MovePaths(record.Destination, record.Source);
        if (await TryAsync(() => _mover.Restore(record)))
        {
            Finish(record.SameVolume
                ? T("Game sudah kembali ke lokasi lama.")
                : T("Game sudah kembali ke lokasi lama. Salinan di {0} tidak dihapus; hapus sendiri kalau tidak diperlukan.", record.Destination));
            return;
        }
        MovePaths(record.Source, record.Destination);
    }

    /// <summary>Jalan keluar terakhir kalau pemindahan tidak bisa diselesaikan maupun dibatalkan.</summary>
    public bool CanForget => State == MoveState.Stuck || (_failed && State is (MoveState.Interrupted or MoveState.AwaitingConfirm));

    /// <summary>Tidak menghapus apa pun; user diberi tahu folder mana saja yang tersisa.</summary>
    public async Task ForgetAsync()
    {
        var record = _record!;
        if (!await TryAsync(_mover.Forget)) return;
        var left = new[] { record.Source, record.Destination, record.Backup }.Where(Path.Exists);
        Finish(T("Tidak ada yang dihapus. Folder yang tersisa:\n") + string.Join("\n", left) +
            T("\nCek lokasi game di Atur game."));
    }

    private async Task TransferAsync(Func<IProgress<MoveProgress>, CancellationToken, Task<MoveRecord?>> transfer)
    {
        Message = null;
        Progress = null;
        _cancel = new CancellationTokenSource();
        State = MoveState.Working;
        try
        {
            var record = await transfer(new Progress<MoveProgress>(p => Progress = p), _cancel.Token);
            if (record is null) State = MoveState.Choosing;
            else Adopt(record);
        }
        catch (OperationCanceledException)
        {
            AfterFailure(T("Pemindahan dibatalkan. Game tetap di lokasi lama."));
        }
        catch (Exception e) when (GameMover.IsExpected(e))
        {
            AfterFailure(Describe(e));
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
        }
    }

    private void AfterFailure(string message)
    {
        MoveRecord? pending = null;
        try { pending = _mover.RecoverSwap(); }
        catch (Exception e) when (GameMover.IsExpected(e)) { message += " " + Describe(e); }

        _failed = true;
        if (pending is not null) Adopt(pending);
        else
        {
            _record = null;
            State = _game is null ? MoveState.Done : MoveState.Choosing;
        }
        Message = message;
    }

    private async Task<bool> TryAsync(Action action)
    {
        var before = State;
        Message = null;
        Progress = null;
        State = MoveState.Working;
        try
        {
            await Task.Run(action);
            return true;
        }
        catch (Exception e) when (GameMover.IsExpected(e))
        {
            // Penghapusan yang gagal di tengah mengubah tahapnya: "Kembalikan" tidak boleh aktif lagi.
            try { _record = _mover.RecoverSwap() ?? _record; }
            catch (Exception inner) when (GameMover.IsExpected(inner)) { }
            _failed = true;
            State = before;
            Message = Describe(e);
            return false;
        }
    }

    private void Adopt(MoveRecord record)
    {
        _record = record;
        if (record.Stage is MoveStage.AwaitingConfirm or MoveStage.DeletingBackup) MovePaths(record.Source, record.Destination);
        State = record.Stage switch
        {
            MoveStage.Copying => MoveState.Interrupted,
            MoveStage.Swapping => MoveState.Stuck,
            _ => MoveState.AwaitingConfirm,
        };
    }

    private void Finish(string message)
    {
        State = MoveState.Done;
        Message = message;
    }

    private void MovePaths(string from, string to)
    {
        if (_game is null) return;
        _game.MoveRoot(from, to);
        _saveGames();
    }

    private static string Describe(Exception e) => e is UnauthorizedAccessException
        ? T("Windows menolak akses ke folder ini. Tutup launcher, lalu klik kanan dan pilih Run as administrator. ({0})", e.Message)
        : e.Message;

    private static string Size(long bytes) => bytes >= 1L << 30
        ? string.Format(Culture, "{0:N1} GB", bytes / (double)(1L << 30))
        : string.Format(Culture, "{0:N0} MB", bytes / (double)(1L << 20));
}
