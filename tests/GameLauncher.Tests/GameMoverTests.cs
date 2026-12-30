using System.IO;
using GameLauncher.Models;
using GameLauncher.Services;

namespace GameLauncher.Tests;

public sealed class GameMoverTests : IDisposable
{
    private readonly TempDir _t = new();
    private readonly MoveJournal _journal;
    private readonly string _source, _parent, _dest, _backup;
    private DriveFacts _facts = new(long.MaxValue, "NTFS");
    private string _sourceFormat = "NTFS";

    public GameMoverTests()
    {
        _journal = new MoveJournal(_t.At("data"));
        _source = _t.At(@"E\Game");
        _parent = _t.Dir("H");
        _dest = _t.At(@"H\Game");
        _backup = _source + ".launcher-backup";
        _t.File(@"E\Game\g.exe", "exe");
        _t.File(@"E\Game\data\a.pak", new string('a', 5000));
        _t.Dir(@"E\Game\kosong");
        File.SetAttributes(_t.File(@"E\Game\data\ro.ini", "ro"), FileAttributes.ReadOnly | FileAttributes.Hidden);
    }

    public void Dispose()
    {
        foreach (var f in Directory.GetFiles(_t.Path, "ro.ini", SearchOption.AllDirectories))
            File.SetAttributes(f, FileAttributes.Normal);
        _t.Dispose();
    }

    private GameMover Mover(bool sameVolume = false) => new(_journal, (_, _) => sameVolume, p => p.StartsWith(_source) ? new DriveFacts(long.MaxValue, _sourceFormat) : _facts);
    private GameEntry Game(string? root = null) => new() { Id = "g", RootPath = root ?? _source, ExePath = Path.Combine(root ?? _source, "g.exe") };
    private MovePlan Check(string? parent = null, bool running = false) => Mover().Check(Game(), parent ?? _parent, running);

    private async Task<MoveRecord> Move(bool sameVolume = false)
    {
        var mover = Mover(sameVolume);
        var plan = mover.Check(Game(), _parent, false);
        Assert.Null(plan.Error);
        return await mover.MoveAsync(Game(), plan, null, default);
    }

    private static Dictionary<string, string> Snapshot(string root) =>
        Directory.GetFileSystemEntries(root, "*", SearchOption.AllDirectories)
            .ToDictionary(p => Path.GetRelativePath(root, p), p => File.Exists(p) ? File.ReadAllText(p) : "<dir>");

    private void AssertRejected(MovePlan plan, Dictionary<string, string> before)
    {
        Assert.False(string.IsNullOrWhiteSpace(plan.Error));
        Assert.Equal(before, Snapshot(_t.Path));
    }

    private void AssertSourceIntact(Dictionary<string, string> before)
    {
        Assert.False(Junction.IsJunction(_source));
        Assert.Equal(before, Snapshot(_source));
        Assert.False(Directory.Exists(_dest));
        Assert.False(Directory.Exists(_backup));
        Assert.Null(_journal.Load());
    }

    // ---- Check ----

    [Fact]
    public void Check_ValidMove_HasNoErrorAndCorrectSize()
    {
        var plan = Check();
        Assert.Null(plan.Error);
        Assert.Equal(_source, plan.Source);
        Assert.Equal(_dest, plan.Destination);
        Assert.Equal(5005, plan.Bytes);
        Assert.False(plan.SameVolume);
    }

    [Fact]
    public void Check_GameRunning_Rejected()
    {
        var before = Snapshot(_t.Path);
        AssertRejected(Check(running: true), before);
    }

    [Fact]
    public void Check_NotEnoughSpace_RejectedOnlyAcrossDrives()
    {
        _facts = new(5005 + (1L << 30) - 1, "NTFS");
        var before = Snapshot(_t.Path);
        AssertRejected(Check(), before);
        Assert.Null(Mover(sameVolume: true).Check(Game(), _parent, false).Error);
        _facts = new(5005 + (1L << 30), "NTFS");
        Assert.Null(Check().Error);
    }

    [Fact]
    public void Check_DestinationHasFiles_Rejected()
    {
        _t.File(@"H\Game\milik-user.txt");
        var before = Snapshot(_t.Path);
        AssertRejected(Check(), before);
    }

    [Theory]
    [InlineData(@"E\Game")]
    [InlineData(@"E\Game\data")]
    [InlineData("E")]
    public void Check_DestinationInsideOrSameAsSource_Rejected(string parent)
    {
        var before = Snapshot(_t.Path);
        AssertRejected(Check(_t.At(parent)), before);
    }

    [Fact]
    public void Check_DestinationInsideSourceThroughJunction_Rejected()
    {
        Junction.Create(_t.At("jalan-pintas"), _t.At(@"E\Game\data"));
        Assert.NotNull(Check(_t.At("jalan-pintas")).Error);
    }

    [Fact]
    public void Check_Fat32Destination_Rejected()
    {
        _facts = new(long.MaxValue, "FAT32");
        var before = Snapshot(_t.Path);
        AssertRejected(Check(), before);
    }

    [Fact]
    public void Check_ExFatDestination_IsLinked()
    {
        _facts = new(long.MaxValue, "exFAT");
        var plan = Check();
        Assert.Null(plan.Error);
        Assert.True(plan.Linked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExFatSource_MovesWithoutLink_AndCanBeRestored(bool sameVolume)
    {
        _sourceFormat = "exFAT";
        var before = Snapshot(_source);
        Assert.False(Check().Linked);

        var record = await Move(sameVolume);

        Assert.False(Path.Exists(_source));
        Assert.Equal(before, Snapshot(_dest));
        Assert.Equal(MoveStage.AwaitingConfirm, record.Stage);

        Mover(sameVolume).Restore(record);
        Assert.Equal(before, Snapshot(_source));
    }

    [Fact]
    public async Task ExFatSource_DeleteBackup_KeepsNewLocation()
    {
        _sourceFormat = "exFAT";
        var before = Snapshot(_source);
        Mover().DeleteBackup(await Move());
        Assert.False(Directory.Exists(_backup));
        Assert.Equal(before, Snapshot(_dest));
        Assert.Null(_journal.Load());
    }

    [Fact]
    public async Task Resume_TimestampRoundedByExFat_DoesNotCopyAgain()
    {
        var copy = _t.File(@"H\Game\data\a.pak", new string('a', 5000));
        var rounded = File.GetLastWriteTimeUtc(_t.At(@"E\Game\data\a.pak")).AddMilliseconds(7);
        File.SetLastWriteTimeUtc(copy, rounded);
        await Mover().ResumeAsync(Interrupted(MoveStage.Copying), null, default);
        Assert.Equal(rounded, File.GetLastWriteTimeUtc(copy));
    }

    [Fact]
    public void Check_ProtectedSources_Rejected()
    {
        string[] roots =
        [
            Path.GetPathRoot(Environment.SystemDirectory)!,
            Environment.SystemDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        ];
        Assert.All(roots, r => Assert.NotNull(Mover().Check(Game(r), _parent, false).Error));
    }

    [Fact]
    public void Check_SourceIsJunction_Rejected()
    {
        Junction.Create(_t.At("link"), _source);
        Assert.NotNull(Mover().Check(Game(_t.At("link")), _parent, false).Error);
    }

    [Fact]
    public void Check_JunctionInsideSource_Rejected()
    {
        _t.Dir("lain");
        Junction.Create(_t.At(@"E\Game\link"), _t.At("lain"));
        Assert.NotNull(Check().Error);
    }

    [Fact]
    public void Check_ExeOutsideRoot_Rejected()
    {
        var game = Game();
        game.ExePath = _t.File("luar.exe");
        Assert.NotNull(Mover().Check(game, _parent, false).Error);
    }

    [Fact]
    public void Check_BackupNameTaken_Rejected()
    {
        _t.Dir(@"E\Game.launcher-backup");
        var before = Snapshot(_t.Path);
        AssertRejected(Check(), before);
    }

    [Fact]
    public async Task Check_UnfinishedMove_Rejected()
    {
        await Move();
        Assert.NotNull(Mover().Check(Game(_dest), _t.Dir("lain"), false).Error);
    }

    // ---- Move ----

    [Fact]
    public async Task Move_CrossVolume_CopiesAndLinks()
    {
        var before = Snapshot(_source);
        var time = File.GetLastWriteTimeUtc(_t.At(@"E\Game\g.exe"));

        var record = await Move();

        Assert.Equal(before, Snapshot(_dest));
        Assert.Equal(before, Snapshot(_backup));
        Assert.True(Junction.SamePath(_dest, Junction.GetTarget(_source)));
        Assert.Equal(time, File.GetLastWriteTimeUtc(Path.Combine(_dest, "g.exe")));
        Assert.True(File.GetAttributes(Path.Combine(_dest, @"data\ro.ini")).HasFlag(FileAttributes.ReadOnly));
        Assert.Equal(MoveStage.AwaitingConfirm, record.Stage);
        Assert.Equal(record, _journal.Load());
    }

    [Fact]
    public async Task Move_SameVolume_RenamesAndLinks()
    {
        var before = Snapshot(_source);
        var record = await Move(sameVolume: true);

        Assert.Null(record.Backup);
        Assert.Equal(before, Snapshot(_dest));
        Assert.False(Directory.Exists(_backup));
        Assert.True(Junction.SamePath(_dest, Junction.GetTarget(_source)));
    }

    [Fact]
    public async Task Move_ReportsProgressUpToTotal()
    {
        var reports = new List<MoveProgress>();
        var mover = Mover();
        await mover.MoveAsync(Game(), mover.Check(Game(), _parent, false), new Sync(reports.Add), default);
        Assert.Equal(["Menyalin", "Memeriksa"], reports.Select(r => r.Phase).Distinct());
        Assert.Equal(5005, reports.Last().DoneBytes);
        Assert.Equal(5005, reports.Last().TotalBytes);
    }

    private sealed class Sync(Action<MoveProgress> action) : IProgress<MoveProgress>
    {
        public void Report(MoveProgress value) => action(value);
    }

    [Theory]
    [InlineData("Menyalin")]
    [InlineData("Memeriksa")]
    public async Task Move_Cancelled_KeepsSourceIntact(string phase)
    {
        var before = Snapshot(_source);
        var mover = Mover();
        using var cts = new CancellationTokenSource();
        var progress = new Sync(p => { if (p.Phase == phase) cts.Cancel(); });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            mover.MoveAsync(Game(), mover.Check(Game(), _parent, false), progress, cts.Token));

        AssertSourceIntact(before);
    }

    [Fact]
    public async Task Move_LockedSourceFile_KeepsSourceIntact()
    {
        var before = Snapshot(_source);
        var mover = Mover();
        var plan = mover.Check(Game(), _parent, false);
        using (new FileStream(_t.At(@"E\Game\g.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
            await Assert.ThrowsAnyAsync<IOException>(() => mover.MoveAsync(Game(), plan, null, default));
        AssertSourceIntact(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Move_SwapFails_PutsSourceBack(bool sameVolume)
    {
        var before = Snapshot(_source);
        var mover = Mover(sameVolume);
        var plan = mover.Check(Game(), _parent, false);
        // File terbuka dengan FileShare.Read: bisa disalin, tapi foldernya tidak bisa di-rename.
        using (new FileStream(_t.At(@"E\Game\g.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsAnyAsync<IOException>(() => mover.MoveAsync(Game(), plan, null, default));
        AssertSourceIntact(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Move_BackToOriginalJunction_Works(bool sameVolume)
    {
        var before = Snapshot(_source);
        var mover = Mover(sameVolume);
        mover.DeleteBackup(await Move(sameVolume));

        var plan = mover.Check(Game(_dest), _t.At("E"), false);
        Assert.Null(plan.Error);
        await mover.MoveAsync(Game(_dest), plan, null, default);

        Assert.False(Junction.IsJunction(_source));
        Assert.Equal(before, Snapshot(_source));
        Assert.True(Junction.SamePath(_source, Junction.GetTarget(_dest)));
    }

    [Fact]
    public async Task Move_BackCancelled_RecreatesOldJunction()
    {
        var mover = Mover();
        mover.DeleteBackup(await Move());
        using var cts = new CancellationTokenSource();
        var plan = mover.Check(Game(_dest), _t.At("E"), false);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            mover.MoveAsync(Game(_dest), plan, new Sync(_ => cts.Cancel()), cts.Token));

        Assert.True(Junction.SamePath(_dest, Junction.GetTarget(_source)));
        Assert.True(File.Exists(Path.Combine(_dest, "g.exe")));
    }

    [Fact]
    public async Task Move_FileAppearsAtDestinationAfterCheck_IsNotTouched()
    {
        var mover = Mover();
        var plan = mover.Check(Game(), _parent, false);
        var file = _t.File(@"H\Game\milik-user.txt", "penting");
        await Assert.ThrowsAnyAsync<IOException>(() => mover.MoveAsync(Game(), plan, null, default));
        Assert.Equal("penting", File.ReadAllText(file));
    }

    // ---- Lanjut & batal setelah app mati ----

    private MoveRecord Interrupted(MoveStage stage, bool sameVolume = false)
    {
        var record = new MoveRecord("g", _source, _dest, sameVolume ? null : _backup, sameVolume, stage);
        _journal.Save(record);
        return record;
    }

    [Fact]
    public async Task Resume_PartialCopy_Finishes()
    {
        var before = Snapshot(_source);
        _t.File(@"H\Game\data\a.pak", "sepotong");
        var record = await Mover().ResumeAsync(Interrupted(MoveStage.Copying), null, default);
        Assert.Equal(MoveStage.AwaitingConfirm, record.Stage);
        Assert.Equal(before, Snapshot(_dest));
    }

    [Fact]
    public async Task Resume_CorruptedCopy_FailsVerification()
    {
        var before = Snapshot(_source);
        var bad = _t.File(@"H\Game\data\a.pak", new string('b', 5000));
        File.SetLastWriteTimeUtc(bad, File.GetLastWriteTimeUtc(_t.At(@"E\Game\data\a.pak")));
        var record = Interrupted(MoveStage.Copying);

        await Assert.ThrowsAnyAsync<IOException>(() => Mover().ResumeAsync(record, null, default));

        AssertSourceIntact(before);
    }

    [Fact]
    public void Discard_RemovesOnlyTheCopy()
    {
        var before = Snapshot(_source);
        _t.File(@"H\Game\g.exe", "sepotong");
        _t.File(@"H\lain.txt");
        Mover().Discard(Interrupted(MoveStage.Copying));
        AssertSourceIntact(before);
        Assert.True(File.Exists(_t.At(@"H\lain.txt")));
    }

    [Fact]
    public async Task Discard_AfterSwap_RefusesToDeleteTheOnlyLinkedCopy()
    {
        var record = await Move();
        Assert.ThrowsAny<InvalidOperationException>(() => Mover().Discard(record with { Stage = MoveStage.Copying }));
        Assert.True(File.Exists(Path.Combine(_dest, "g.exe")));
    }

    [Fact]
    public void RecoverSwap_NoJournal_ReturnsNull() => Assert.Null(Mover().RecoverSwap());

    [Fact]
    public void RecoverSwap_SourceMissingBackupExists_RestoresName()
    {
        _t.File(@"H\Game\g.exe", "exe");
        Interrupted(MoveStage.Swapping);
        Directory.Move(_source, _backup);

        Assert.Equal(MoveStage.Copying, Mover().RecoverSwap()!.Stage);
        Assert.True(File.Exists(Path.Combine(_source, "g.exe")));
        Assert.False(Directory.Exists(_backup));
    }

    [Fact]
    public void RecoverSwap_SourceLinked_AwaitsConfirm()
    {
        _t.File(@"H\Game\g.exe", "exe");
        Interrupted(MoveStage.Swapping);
        Directory.Move(_source, _backup);
        Junction.Create(_source, _dest);

        Assert.Equal(MoveStage.AwaitingConfirm, Mover().RecoverSwap()!.Stage);
        Assert.Equal(MoveStage.AwaitingConfirm, _journal.Load()!.Stage);
    }

    [Fact]
    public void RecoverSwap_SameVolumeMovedWithoutLink_CreatesLink()
    {
        Interrupted(MoveStage.Swapping, sameVolume: true);
        Directory.Move(_source, _dest);

        Assert.Equal(MoveStage.AwaitingConfirm, Mover(true).RecoverSwap()!.Stage);
        Assert.True(Junction.SamePath(_dest, Junction.GetTarget(_source)));
    }

    [Fact]
    public void RecoverSwap_SourceUntouched_ReturnsToCopying()
    {
        Interrupted(MoveStage.Swapping);
        Assert.Equal(MoveStage.Copying, Mover().RecoverSwap()!.Stage);
    }

    [Fact]
    public void RecoverSwap_DriveMissing_ChangesNothing()
    {
        var record = new MoveRecord("g", _t.At("x"), _t.At("y"), _t.At("z"), false, MoveStage.Swapping);
        _journal.Save(record);
        Assert.Equal(record, Mover().RecoverSwap());
        Assert.Equal(record, _journal.Load());
    }

    // ---- Hapus cadangan & kembalikan ----

    [Fact]
    public async Task DeleteBackup_KeepsNewLocation()
    {
        var before = Snapshot(_source);
        Mover().DeleteBackup(await Move());

        Assert.False(Directory.Exists(_backup));
        Assert.Equal(before, Snapshot(_dest));
        Assert.True(Junction.IsJunction(_source));
        Assert.Null(_journal.Load());
    }

    [Fact]
    public async Task DeleteBackup_NewLocationMissing_KeepsBackup()
    {
        var record = await Move();
        Directory.Move(_dest, _t.At("dipindah-user"));
        Assert.ThrowsAny<InvalidOperationException>(() => Mover().DeleteBackup(record));
        Assert.True(File.Exists(Path.Combine(_backup, "g.exe")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Restore_BringsBackSource(bool sameVolume)
    {
        var before = Snapshot(_source);
        Mover(sameVolume).Restore(await Move(sameVolume));

        Assert.False(Junction.IsJunction(_source));
        Assert.Equal(before, Snapshot(_source));
        Assert.Equal(!sameVolume, Directory.Exists(_dest)); // beda drive: salinan baru dibiarkan
        Assert.Null(_journal.Load());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Restore_FileInUse_KeepsLinkAndCanRetry(bool sameVolume)
    {
        var before = Snapshot(_source);
        var record = await Move(sameVolume);
        using (new FileStream(Path.Combine(record.Backup ?? _dest, "g.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<IOException>(() => Mover(sameVolume).Restore(record));
        Assert.True(Junction.SamePath(_dest, Junction.GetTarget(_source)));

        Mover(sameVolume).Restore(record);
        Assert.Equal(before, Snapshot(_source));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoverSwap_RestoreAlreadyFinished_ClearsJournal(bool sameVolume)
    {
        var record = await Move(sameVolume);
        Mover(sameVolume).Restore(record);
        _journal.Save(record); // app mati tepat sebelum journal dihapus
        Assert.Null(Mover(sameVolume).RecoverSwap());
        Assert.Null(_journal.Load());
    }

    [Fact]
    public async Task Restore_HalfDeletedBackup_Refused()
    {
        var record = await Move();
        Assert.ThrowsAny<InvalidOperationException>(() =>
            Mover().Restore(record with { Stage = MoveStage.DeletingBackup }));
        Assert.True(Junction.IsJunction(_source));
    }

    // ---- Temuan review akhir ----

    private void AssertOnlyCopySurvives(string file) => Assert.Equal("exe", File.ReadAllText(file));

    [Fact]
    public void RecoverSwap_SameVolume_EmptyFolderRecreated_CompletesMove()
    {
        Interrupted(MoveStage.Swapping, sameVolume: true);
        Directory.Move(_source, _dest);
        Directory.CreateDirectory(_source); // dibuat lagi oleh launcher resmi

        Assert.Equal(MoveStage.AwaitingConfirm, Mover(true).RecoverSwap()!.Stage);
        AssertOnlyCopySurvives(Path.Combine(_dest, "g.exe"));
        Assert.True(Junction.SamePath(_dest, Junction.GetTarget(_source)));
    }

    [Fact]
    public void RecoverSwap_SameVolume_FilledFolderRecreated_ChangesNothing()
    {
        var record = Interrupted(MoveStage.Swapping, sameVolume: true);
        Directory.Move(_source, _dest);
        _t.File(@"E\Game\baru.txt");

        Assert.Equal(record, Mover(true).RecoverSwap());
        AssertOnlyCopySurvives(Path.Combine(_dest, "g.exe"));
    }

    [Fact]
    public async Task SameVolume_DiscardAndResume_NeverDeleteFilledDestination()
    {
        var record = Interrupted(MoveStage.Copying, sameVolume: true);
        Directory.Move(_source, _dest);
        _t.File(@"E\Game\baru.txt");

        Assert.ThrowsAny<InvalidOperationException>(() => Mover(true).Discard(record));
        await Assert.ThrowsAnyAsync<IOException>(() => Mover(true).ResumeAsync(record, null, default));
        AssertOnlyCopySurvives(Path.Combine(_dest, "g.exe"));
    }

    [Fact]
    public void RecoverSwap_CrossVolume_EmptyFolderRecreated_RestoresBackup()
    {
        _t.File(@"H\Game\g.exe", "exe");
        Interrupted(MoveStage.Swapping);
        Directory.Move(_source, _backup);
        Directory.CreateDirectory(_source);

        Assert.Equal(MoveStage.Copying, Mover().RecoverSwap()!.Stage);
        AssertOnlyCopySurvives(Path.Combine(_source, "g.exe"));
    }

    [Fact]
    public void RecoverSwap_CrossVolume_FilledFolderRecreated_ChangesNothing()
    {
        _t.File(@"H\Game\g.exe", "exe");
        var record = Interrupted(MoveStage.Swapping);
        Directory.Move(_source, _backup);
        _t.File(@"E\Game\baru.txt");

        Assert.Equal(record, Mover().RecoverSwap());
        Assert.ThrowsAny<InvalidOperationException>(() => Mover().Discard(record with { Stage = MoveStage.Copying }));
        AssertOnlyCopySurvives(Path.Combine(_backup, "g.exe"));
        AssertOnlyCopySurvives(Path.Combine(_dest, "g.exe"));
    }

    [Fact]
    public void Discard_SourceEmptied_KeepsCopy()
    {
        _t.File(@"H\Game\g.exe", "exe");
        var record = Interrupted(MoveStage.Copying);
        Directory.Move(_source, _t.At("hilang"));
        Directory.CreateDirectory(_source);
        Assert.ThrowsAny<InvalidOperationException>(() => Mover().Discard(record));
        AssertOnlyCopySurvives(Path.Combine(_dest, "g.exe"));
    }

    [Fact]
    public async Task Move_ToOldJunctionWithDeadTarget_Works()
    {
        Junction.Create(_dest, _t.Dir("lama"));
        Directory.Delete(_t.At("lama"));
        await Move();
        Assert.False(Junction.IsJunction(_dest));
        AssertOnlyCopySurvives(Path.Combine(_dest, "g.exe"));
    }

    [Fact]
    public void Check_EmptyExeOrNetworkFolder_Rejected()
    {
        Assert.NotNull(Mover().Check(new GameEntry { RootPath = _source }, _parent, false).Error);
        Assert.NotNull(new GameMover(_journal).Check(Game(), @"\\localhost\C$", false).Error);
    }

    [Theory]
    [InlineData("g.exe")]       // exe hilang
    [InlineData(@"data\a.pak")] // sebagian besar isi hilang
    public async Task DeleteBackup_NewLocationLostFiles_KeepsBackup(string lost)
    {
        var record = await Move();
        File.Delete(Path.Combine(_dest, lost));
        Assert.ThrowsAny<InvalidOperationException>(() => Mover().DeleteBackup(record));
        AssertOnlyCopySurvives(Path.Combine(_backup, "g.exe"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Move_SourceChangedOrLauncherOpenedDuringCopy_Aborts(bool fileChanged)
    {
        var mover = Mover();
        var busy = false;
        var progress = new Sync(p =>
        {
            if (p.Phase != "Memeriksa" || p.DoneBytes != p.TotalBytes) return;
            if (fileChanged) File.WriteAllText(_t.At(@"E\Game\update.pak"), "baru");
            else busy = true;
        });
        await Assert.ThrowsAnyAsync<IOException>(() =>
            mover.MoveAsync(Game(), mover.Check(Game(), _parent, false), progress, default, () => busy));
        Assert.False(Junction.IsJunction(_source));
        Assert.Equal(fileChanged, File.Exists(_t.At(@"E\Game\update.pak")));
        Assert.Null(_journal.Load());
    }

    [Fact]
    public void Discard_DestinationDriveUnplugged_KeepsJournal()
    {
        var record = new MoveRecord("g", _source, @"Q:\Game", _backup, false, MoveStage.Copying);
        _journal.Save(record);
        Assert.ThrowsAny<IOException>(() => Mover().Discard(record));
        Assert.Equal(record, _journal.Load());
    }

    [Fact]
    public void CorruptJournal_IsBackedUpAndReportedOnce()
    {
        _t.File(@"data\move-journal.json", "{rusak");
        Assert.ThrowsAny<IOException>(() => _journal.Load());
        Assert.Null(_journal.Load());
        Assert.Single(Directory.GetFiles(_t.At("data"), "move-journal.json.corrupt-*"));
    }

    [Fact]
    public void Forget_ClearsJournalOnly()
    {
        var before = Snapshot(_source);
        Interrupted(MoveStage.Copying);
        Mover().Forget();
        Assert.Null(_journal.Load());
        Assert.Equal(before, Snapshot(_source));
    }
}
