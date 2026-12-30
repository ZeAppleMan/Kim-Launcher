using System.IO;
using System.Text.Json;
using static GameLauncher.Services.L;

namespace GameLauncher.Services;

/// <summary>DeletingBackup: cadangan mungkin sudah terhapus sebagian, jadi tidak boleh dikembalikan lagi.</summary>
public enum MoveStage { Copying, Swapping, AwaitingConfirm, DeletingBackup }

/// <param name="Backup">null kalau pindah di drive yang sama.</param>
/// <param name="ReplacedLink">Tujuan tadinya junction ke asal; dibuat lagi kalau batal.</param>
/// <param name="Exe">Path exe relatif terhadap folder game, untuk memastikan lokasi baru masih utuh.</param>
/// <param name="Linked">false kalau drive asal bukan NTFS: path lama tidak bisa diberi junction.</param>
public sealed record MoveRecord(string GameId, string Source, string Destination, string? Backup,
    bool SameVolume, MoveStage Stage, bool ReplacedLink = false, bool Linked = true,
    string? Exe = null, long Bytes = 0);

/// <summary>Catatan di disk supaya pemindahan yang terputus bisa dilanjutkan.</summary>
public sealed class MoveJournal(string directory)
{
    private readonly string _path = Path.Combine(directory, "move-journal.json");

    /// <summary>Catatan rusak dicadangkan dan dilaporkan sekali lewat IOException.</summary>
    public MoveRecord? Load()
    {
        if (!File.Exists(_path)) return null;
        try
        {
            return JsonSerializer.Deserialize<MoveRecord>(File.ReadAllText(_path));
        }
        catch (JsonException)
        {
            File.Move(_path, $"{_path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmssfff}");
            throw new IOException(T("Catatan pemindahan game rusak. Kalau tadi ada game yang sedang dipindah, cek folder lamanya dan folder berakhiran .launcher-backup di sebelahnya sebelum menghapus apa pun."));
        }
    }

    public void Save(MoveRecord record)
    {
        Directory.CreateDirectory(directory);
        var temp = _path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create))
        {
            JsonSerializer.Serialize(stream, record);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, _path, overwrite: true);
    }

    public void Clear() => File.Delete(_path);
}
