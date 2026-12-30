using System.IO;
using System.Text.Json;
using GameLauncher.Models;

namespace GameLauncher.Services;

public sealed class GameStore(string directory)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path = Path.Combine(directory, "games.json");

    /// <summary>Tempat file rusak disimpan, kalau <see cref="Load"/> terakhir menemukannya.</summary>
    public string? CorruptBackup { get; private set; }

    /// <summary>null kalau belum ada daftar yang bisa dibaca; kosong kalau user menghapus semua game.</summary>
    public List<GameEntry>? Load()
    {
        if (!File.Exists(_path)) return null;
        try
        {
            var games = JsonSerializer.Deserialize<List<GameEntry?>>(File.ReadAllText(_path));
            return games?.OfType<GameEntry>().ToList();
        }
        catch (JsonException)
        {
            CorruptBackup = $"{_path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmssfff}";
            File.Move(_path, CorruptBackup);
            return null;
        }
    }

    public void Save(IReadOnlyList<GameEntry> games) => JsonFile.Save(_path, games, Options);
}
