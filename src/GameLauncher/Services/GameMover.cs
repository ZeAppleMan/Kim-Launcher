using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using GameLauncher.Models;
using static GameLauncher.Services.L;

namespace GameLauncher.Services;

/// <param name="Error">Alasan ditolak untuk ditampilkan ke user, atau null kalau boleh dipindah.</param>
/// <param name="Linked">false kalau path lama tidak akan berfungsi lagi, jadi launcher resmi harus diarahkan manual.</param>
public sealed record MovePlan(string Source, string Destination, long Bytes, long FreeBytes, bool SameVolume, string? Error, bool Linked = true);
public sealed record MoveProgress(string Phase, long DoneBytes, long TotalBytes);
public sealed record DriveFacts(long FreeBytes, string Format);

/// <summary>
/// Memindahkan folder game. Folder asal tidak disentuh sampai salinannya terbukti identik,
/// dan cadangannya hanya dihapus lewat <see cref="DeleteBackup"/>.
/// </summary>
public sealed class GameMover(MoveJournal journal, Func<string, string, bool>? sameVolume = null,
    Func<string, DriveFacts>? driveFacts = null)
{
    private const string BackupSuffix = ".launcher-backup";
    private const long SpareBytes = 1L << 30;
    private const int BufferSize = 1 << 20;

    /// <summary>exFAT membulatkan waktu file.</summary>
    private static readonly TimeSpan TimeStampTolerance = TimeSpan.FromSeconds(2);

    private readonly Func<string, string, bool> _sameVolume = sameVolume ?? ((a, b) =>
        string.Equals(Path.GetPathRoot(a), Path.GetPathRoot(b), StringComparison.OrdinalIgnoreCase));

    private readonly Func<string, DriveFacts> _driveFacts = driveFacts ?? (path =>
    {
        var drive = new DriveInfo(Path.GetPathRoot(path)!);
        return new DriveFacts(drive.AvailableFreeSpace, drive.DriveFormat);
    });

    public MovePlan Check(GameEntry game, string destinationParent, bool gameOrLauncherRunning)
    {
        var plan = new MovePlan(game.RootPath, "", 0, 0, false, null);
        MovePlan Reject(string reason) => plan with { Error = reason };
        try
        {
            if (journal.Load() is not null) return Reject(T("Masih ada pemindahan game yang belum selesai."));
            if (gameOrLauncherRunning) return Reject(T("Tutup dulu game dan launcher resminya."));
            if (game.ExePath.Length == 0) return Reject(T("File .exe game belum dipilih. Pilih dulu di Atur game."));
            if (IsNetwork(game.RootPath) || IsNetwork(destinationParent)) return Reject(T("Pilih folder di drive komputer ini, bukan folder jaringan."));
            if (!Directory.Exists(game.RootPath)) return Reject(T("Folder game tidak ditemukan."));
            if (!Directory.Exists(destinationParent)) return Reject(T("Folder tujuan tidak ditemukan."));

            var source = Clean(game.RootPath);
            plan = plan with { Source = source };
            if (IsProtected(source)) return Reject(T("Folder ini dipakai Windows atau berisi file lain, jadi tidak bisa dipindahkan."));
            if (Junction.IsJunction(source)) return Reject(T("Folder ini cuma folder penghubung. Pilih lokasi game yang asli."));
            if (!IsInside(Clean(game.ExePath), source)) return Reject(T("File .exe game tidak ada di dalam folder yang mau dipindah."));

            var destination = Path.Combine(ResolveLinks(Clean(destinationParent)), Path.GetFileName(source));
            var same = _sameVolume(source, destination);
            plan = plan with { Destination = destination, SameVolume = same };
            var realSource = ResolveLinks(source);
            if (Junction.SamePath(realSource, destination)) return Reject(T("Game sudah ada di lokasi itu."));
            if (IsInside(destination, realSource)) return Reject(T("Tujuan tidak boleh di dalam folder game itu sendiri."));
            if (!DestinationIsFree(source, destination)) return Reject(T("Sudah ada isi di {0}.", destination));
            if (!same && Path.Exists(source + BackupSuffix)) return Reject(T("Masih ada cadangan lama di {0}.", source + BackupSuffix));

            var facts = _driveFacts(destination);
            if (facts.Format.Equals("FAT32", StringComparison.OrdinalIgnoreCase)) return Reject(T("Drive tujuan berformat FAT32, yang tidak bisa menyimpan file besar."));
            plan = plan with { Linked = IsNtfs(_driveFacts(source)) }; // junction dibuat di drive asal

            var bytes = Scan(source).Files.Sum(f => f.Length);
            plan = plan with { Bytes = bytes, FreeBytes = facts.FreeBytes };
            if (!same && facts.FreeBytes - SpareBytes < bytes) return Reject(T("Ruang di drive tujuan tidak cukup."));
            return plan;
        }
        catch (Exception e) when (IsExpected(e))
        {
            return Reject(T("Folder tidak bisa diperiksa: {0}", e.Message));
        }
    }

    public Task<MoveRecord> MoveAsync(GameEntry game, MovePlan plan, IProgress<MoveProgress>? progress, CancellationToken ct, Func<bool>? isBusy = null)
    {
        if (plan.Error is not null) throw new InvalidOperationException(plan.Error);
        return Task.Run(() =>
        {
            if (journal.Load() is not null) throw new InvalidOperationException(T("Masih ada pemindahan game yang belum selesai."));
            if (!DestinationIsFree(plan.Source, plan.Destination)) throw new IOException(T("Sudah ada isi di {0}.", plan.Destination));

            var record = new MoveRecord(game.Id, plan.Source, plan.Destination,
                plan.SameVolume ? null : plan.Source + BackupSuffix, plan.SameVolume, MoveStage.Copying,
                ReplacedLink: Junction.IsJunction(plan.Destination), Linked: plan.Linked,
                Exe: Path.GetRelativePath(plan.Source, Clean(game.ExePath)), Bytes: plan.Bytes);
            journal.Save(record);
            return Run(record, progress, ct, isBusy);
        });
    }

    public Task<MoveRecord> ResumeAsync(MoveRecord record, IProgress<MoveProgress>? progress, CancellationToken ct, Func<bool>? isBusy = null)
    {
        if (record.Stage != MoveStage.Copying) throw new InvalidOperationException(T("Pemindahan ini tidak bisa dilanjutkan."));
        return Task.Run(() => Run(record, progress, ct, isBusy));
    }

    /// <summary>
    /// Membatalkan tahap Copying: hanya salinan baru yang dibuang. Menolak kalau isi tujuan
    /// mungkin satu-satunya salinan game.
    /// </summary>
    public void Discard(MoveRecord record)
    {
        if (record.Stage != MoveStage.Copying || !IsFilledFolder(record.Source)
            || (record.Backup is not null && Path.Exists(record.Backup))
            || (record.SameVolume && IsFilledFolder(record.Destination)))
            throw new InvalidOperationException(T("Folder asal tidak utuh, jadi tidak ada yang dihapus."));
        if (!Directory.Exists(Path.GetPathRoot(record.Destination)))
            throw new IOException(T("Drive tujuan tidak terhubung. Sambungkan lagi supaya salinan yang belum selesai bisa dibuang."));

        if (Junction.IsJunction(record.Destination)) Junction.Remove(record.Destination);
        else if (Directory.Exists(record.Destination)) DeleteTree(record.Destination);
        RelinkDestination(record);
        journal.Clear();
    }

    /// <summary>Melupakan pemindahan tanpa menghapus atau mengubah folder apa pun.</summary>
    public void Forget() => journal.Clear();

    /// <summary>
    /// Dipanggil saat app mulai. Merapikan pertukaran folder yang terputus. Kalau keadaannya tidak
    /// jelas, catatan dikembalikan apa adanya (tetap Swapping) dan tidak ada folder yang diubah.
    /// </summary>
    public MoveRecord? RecoverSwap()
    {
        var record = journal.Load();
        if (record is { Stage: MoveStage.AwaitingConfirm } && IsRealFolder(record.Source)
            && (record.SameVolume ? !IsRealFolder(record.Destination) : !Path.Exists(record.Backup)))
        {
            journal.Clear(); // Restore sudah selesai sebelum app mati.
            return null;
        }
        if (record is not { Stage: MoveStage.Swapping }) return record;
        if (record.Linked && LinksToDestination(record)) return SaveStage(record, MoveStage.AwaitingConfirm);

        // Folder asal yang kosong bisa dibuat lagi oleh launcher resmi setelah game di-rename.
        var sourceIsVacant = !Path.Exists(record.Source) || (IsRealFolder(record.Source) && !IsFilledFolder(record.Source));
        if (record.Backup is not null && Directory.Exists(record.Backup))
        {
            if (!sourceIsVacant) return record;
            RemoveVacant(record.Source);
            Directory.Move(record.Backup, record.Source);
            return SaveStage(record, MoveStage.Copying);
        }
        if (record.SameVolume && IsFilledFolder(record.Destination))
        {
            if (!sourceIsVacant) return record;
            RemoveVacant(record.Source);
            if (record.Linked) Junction.Create(record.Source, record.Destination);
            return SaveStage(record, MoveStage.AwaitingConfirm);
        }
        return IsRealFolder(record.Source) ? SaveStage(record, MoveStage.Copying) : record;
    }

    /// <summary>Menyelesaikan pemindahan. Cadangan dihapus hanya kalau lokasi baru ada dan terhubung.</summary>
    public void DeleteBackup(MoveRecord record)
    {
        if (record.Stage is not (MoveStage.AwaitingConfirm or MoveStage.DeletingBackup)
            || !IsRealFolder(record.Destination)
            || !(record.Linked ? LinksToDestination(record) : !Path.Exists(record.Source)))
            throw new InvalidOperationException(T("Lokasi baru game tidak ditemukan, jadi salinan lama tidak dihapus."));

        if (record.Backup is not null && Directory.Exists(record.Backup))
        {
            // Batasnya longgar karena ukuran game bisa berubah setelah update.
            if ((record.Exe is not null && !File.Exists(Path.Combine(record.Destination, record.Exe)))
                || Scan(record.Destination).Files.Sum(f => f.Length) < record.Bytes / 2)
                throw new InvalidOperationException(T("Isi lokasi baru tidak lengkap, jadi salinan lama tidak dihapus."));
            SaveStage(record, MoveStage.DeletingBackup);
            DeleteTree(record.Backup);
        }
        journal.Clear();
    }

    /// <summary>Mengembalikan game ke lokasi asal. Beda drive: salinan di lokasi baru dibiarkan.</summary>
    public void Restore(MoveRecord record)
    {
        var origin = record.Backup ?? record.Destination;
        if (record.Stage != MoveStage.AwaitingConfirm || !IsRealFolder(origin))
            throw new InvalidOperationException(T("Salinan lama sudah tidak utuh, jadi tidak bisa dikembalikan."));

        var linked = LinksToDestination(record);
        if (linked) Junction.Remove(record.Source);
        try
        {
            Directory.Move(origin, record.Source);
        }
        catch
        {
            if (linked) Junction.Create(record.Source, record.Destination); // path lama harus tetap berfungsi
            throw;
        }
        if (record.SameVolume) RelinkDestination(record);
        journal.Clear();
    }

    private MoveRecord Run(MoveRecord record, IProgress<MoveProgress>? progress, CancellationToken ct, Func<bool>? isBusy)
    {
        try
        {
            if (Junction.IsJunction(record.Destination)) Junction.Remove(record.Destination);
            if (!record.SameVolume)
            {
                var tree = Scan(record.Source);
                Copy(record, tree, progress, ct);
                Verify(record, tree, progress, ct);
                if (!SameFiles(tree, Scan(record.Source)))
                    throw new IOException(T("File game berubah selama disalin. Tutup launcher resminya, lalu coba lagi."));
            }
            ct.ThrowIfCancellationRequested();
            if (isBusy?.Invoke() == true) throw new IOException(T("Game atau launcher resminya dibuka saat pemindahan. Tutup dulu, lalu coba lagi."));
            return Swap(record);
        }
        catch
        {
            // Kalau tidak aman dibersihkan, journal dibiarkan supaya user bisa melanjutkan atau membatalkan nanti.
            try { Discard(record); }
            catch (Exception e) when (IsExpected(e)) { }
            throw;
        }
    }

    private MoveRecord Swap(MoveRecord record)
    {
        var parked = record.Backup ?? record.Destination;
        SaveStage(record, MoveStage.Swapping);
        if (record.SameVolume && Directory.Exists(record.Destination)) Directory.Delete(record.Destination); // folder kosong
        Directory.Move(record.Source, parked);
        try
        {
            if (record.Linked) Junction.Create(record.Source, record.Destination);
        }
        catch
        {
            if (Junction.IsJunction(record.Source)) Junction.Remove(record.Source);
            Directory.Move(parked, record.Source);
            throw;
        }
        return SaveStage(record, MoveStage.AwaitingConfirm);
    }

    private static void Copy(MoveRecord record, Tree tree, IProgress<MoveProgress>? progress, CancellationToken ct)
    {
        var meter = new Meter(T("Menyalin"), tree.Files.Sum(f => f.Length), progress);
        var buffer = new byte[BufferSize];
        Directory.CreateDirectory(record.Destination);
        foreach (var dir in tree.Folders)
            Directory.CreateDirectory(Path.Combine(record.Destination, Path.GetRelativePath(record.Source, dir)));

        foreach (var file in tree.Files)
        {
            ct.ThrowIfCancellationRequested();
            var target = new FileInfo(Path.Combine(record.Destination, Path.GetRelativePath(record.Source, file.FullName)));
            if (target.Exists)
            {
                if (target.Length == file.Length && (target.LastWriteTimeUtc - file.LastWriteTimeUtc).Duration() < TimeStampTolerance)
                {
                    meter.Add(file.Length);
                    continue;
                }
                target.Attributes = FileAttributes.Normal;
            }

            using (var input = OpenRead(file.FullName))
            using (var output = new FileStream(target.FullName, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            {
                int read;
                while ((read = input.Read(buffer)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                    meter.Add(read);
                }
                output.Flush(flushToDisk: true);
            }
            File.SetLastWriteTimeUtc(target.FullName, file.LastWriteTimeUtc);
            File.SetAttributes(target.FullName, file.Attributes);
        }
    }

    private static void Verify(MoveRecord record, Tree tree, IProgress<MoveProgress>? progress, CancellationToken ct)
    {
        var meter = new Meter(T("Memeriksa"), tree.Files.Sum(f => f.Length), progress);
        if (Scan(record.Destination).Files.Count != tree.Files.Count || Scan(record.Source).Files.Count != tree.Files.Count)
            throw new IOException(T("Jumlah file di salinan berbeda dengan aslinya."));

        byte[] left = new byte[BufferSize], right = new byte[BufferSize];
        foreach (var file in tree.Files)
        {
            var relative = Path.GetRelativePath(record.Source, file.FullName);
            using var a = OpenRead(file.FullName);
            using var b = OpenRead(Path.Combine(record.Destination, relative));
            int read;
            do
            {
                ct.ThrowIfCancellationRequested();
                read = a.ReadAtLeast(left, BufferSize, throwOnEndOfStream: false);
                var other = b.ReadAtLeast(right, BufferSize, throwOnEndOfStream: false);
                if (!left.AsSpan(0, read).SequenceEqual(right.AsSpan(0, other)))
                    throw new IOException(T("Salinan {0} berbeda dengan aslinya.", relative));
                meter.Add(read);
            } while (read == BufferSize);
        }
    }

    private static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);

    private sealed record Tree(List<string> Folders, List<FileInfo> Files);

    /// <summary>Semua isi folder, termasuk yang tersembunyi. Menolak link supaya tidak keluar dari folder game.</summary>
    private static Tree Scan(string root)
    {
        var tree = new Tree([], []);
        var pending = new Stack<DirectoryInfo>([new DirectoryInfo(root)]);
        while (pending.TryPop(out var folder))
        {
            foreach (var item in folder.EnumerateFileSystemInfos())
            {
                if (item.LinkTarget is not null)
                    throw new IOException(T("Ada folder penghubung di dalam folder game: {0}", item.FullName));
                if (item is DirectoryInfo sub)
                {
                    tree.Folders.Add(sub.FullName);
                    pending.Push(sub);
                }
                else tree.Files.Add((FileInfo)item);
            }
        }
        return tree;
    }

    /// <summary>Hapus folder tanpa pernah masuk ke junction, termasuk file read-only.</summary>
    private static void DeleteTree(string path)
    {
        foreach (var item in new DirectoryInfo(path).EnumerateFileSystemInfos().ToList())
        {
            if (item is DirectoryInfo && item.LinkTarget is null)
            {
                DeleteTree(item.FullName);
                continue;
            }
            if (item is FileInfo && item.Attributes.HasFlag(FileAttributes.ReadOnly)) item.Attributes = FileAttributes.Normal;
            item.Delete();
        }
        new DirectoryInfo(path) { Attributes = FileAttributes.Directory }.Delete();
    }

    private MoveRecord SaveStage(MoveRecord record, MoveStage stage)
    {
        record = record with { Stage = stage };
        journal.Save(record);
        return record;
    }

    private static void RelinkDestination(MoveRecord record)
    {
        if (record.ReplacedLink && !Path.Exists(record.Destination)) Junction.Create(record.Destination, record.Source);
    }

    private static bool DestinationIsFree(string source, string destination)
    {
        if (Junction.GetTarget(destination) is { } target)
        {
            // Junction sisa pemindahan lama yang tujuannya sudah tidak ada boleh diganti, asal drive-nya terhubung.
            var isDead = !Directory.Exists(target) && Directory.Exists(Path.GetPathRoot(target));
            return isDead || Junction.SamePath(ResolveLinks(destination), ResolveLinks(source));
        }
        return !Path.Exists(destination)
            || (Directory.Exists(destination) && !Directory.EnumerateFileSystemEntries(destination).Any());
    }

    private static bool LinksToDestination(MoveRecord record) =>
        Junction.SamePath(Junction.GetTarget(record.Source), record.Destination);

    private static bool IsRealFolder(string path) => Directory.Exists(path) && !Junction.IsJunction(path);
    private static bool IsFilledFolder(string path) => IsRealFolder(path) && Directory.EnumerateFileSystemEntries(path).Any();
    private static bool IsNetwork(string path) => path.StartsWith(@"\\") || path.StartsWith("//");

    private static void RemoveVacant(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, recursive: false);
    }

    private static bool SameFiles(Tree before, Tree after)
    {
        static IEnumerable<(string, long, DateTime)> Key(Tree tree) =>
            tree.Files.Select(f => (f.FullName, f.Length, f.LastWriteTimeUtc)).Order();
        return Key(before).SequenceEqual(Key(after));
    }

    /// <summary>Kegagalan disk, izin, atau path yang ditampilkan ke user, bukan bug.</summary>
    public static bool IsExpected(Exception e) => e is IOException or UnauthorizedAccessException or InvalidOperationException
        or ArgumentException or NotSupportedException or Win32Exception;

    private static bool IsNtfs(DriveFacts facts) => string.Equals(facts.Format, "NTFS", StringComparison.OrdinalIgnoreCase);
    private static string Clean(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool IsInside(string path, string folder) =>
        path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Path asli setelah semua junction di sepanjang path diikuti.</summary>
    internal static string ResolveLinks(string path)
    {
        var parent = Path.GetDirectoryName(path);
        if (parent is null) return path;
        var full = Path.Combine(ResolveLinks(parent), Path.GetFileName(path));
        var target = Directory.Exists(full) ? new DirectoryInfo(full).ResolveLinkTarget(returnFinalTarget: true) : null;
        return target is null ? full : Clean(target.FullName);
    }

    private static bool IsProtected(string source)
    {
        if (Path.GetDirectoryName(source) is null) return true;
        var windows = Folder(Environment.SpecialFolder.Windows);
        if (IsInside(source, windows)) return true;

        var profile = Folder(Environment.SpecialFolder.UserProfile);
        string[] shared =
        [
            windows, profile, Path.Combine(profile, "Downloads"), Clean(AppContext.BaseDirectory),
            Folder(Environment.SpecialFolder.ProgramFiles), Folder(Environment.SpecialFolder.ProgramFilesX86),
            Folder(Environment.SpecialFolder.CommonApplicationData), Folder(Environment.SpecialFolder.DesktopDirectory),
            Folder(Environment.SpecialFolder.MyDocuments),
        ];
        return shared.Any(s => Junction.SamePath(s, source) || IsInside(s, source));

        static string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
    }

    /// <summary>Laporan progress dibatasi supaya UI tidak kebanjiran.</summary>
    private sealed class Meter(string phase, long total, IProgress<MoveProgress>? progress)
    {
        private long _done, _lastReport;

        public void Add(long bytes)
        {
            _done += bytes;
            if (_done < total && _lastReport != 0 && Stopwatch.GetElapsedTime(_lastReport).TotalMilliseconds < 100) return;
            _lastReport = Stopwatch.GetTimestamp();
            progress?.Report(new MoveProgress(phase, _done, total));
        }
    }
}
