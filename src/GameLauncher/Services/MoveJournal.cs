using System.IO;
using System.Text.Json;

namespace GameLauncher.Services;

/// <summary>DeletingBackup: cadangan mungkin sudah terhapus sebagian, jadi tidak boleh dikembalikan lagi.</summary>
public enum MoveStage { Copying, Swapping, AwaitingConfirm, DeletingBackup }

/// <param name="Backup">null kalau pindah di drive yang sama.</param>
/// <param name="ReplacedLink">Tujuan tadinya junction ke asal; dibuat lagi kalau batal.</param>
/// <param name="Linked">false kalau drive asal bukan NTFS: path lama tidak bisa diberi junction.</param>
public sealed record MoveRecord(string GameId, string Source, string Destination, string? Backup,
    bool SameVolume, MoveStage Stage, bool ReplacedLink = false, bool Linked = true);

/// <summary>Catatan di disk supaya pemindahan yang terputus bisa dilanjutkan.</summary>
public sealed class MoveJournal(string directory)
{
    private readonly string _path = Path.Combine(directory, "move-journal.json");

    public MoveRecord? Load() =>
        File.Exists(_path) ? JsonSerializer.Deserialize<MoveRecord>(File.ReadAllText(_path)) : null;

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
