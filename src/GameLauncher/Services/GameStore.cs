using System.IO;
using System.Text.Json;
using GameLauncher.Models;

namespace GameLauncher.Services;

public sealed class GameStore(string directory)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path = Path.Combine(directory, "games.json");

    public List<GameEntry> Load()
    {
        if (!File.Exists(_path)) return [];
        try
        {
            var games = JsonSerializer.Deserialize<List<GameEntry?>>(File.ReadAllText(_path));
            return games?.OfType<GameEntry>().ToList() ?? [];
        }
        catch (JsonException)
        {
            File.Move(_path, $"{_path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmssfff}");
            return [];
        }
    }

    public void Save(IReadOnlyList<GameEntry> games)
    {
        Directory.CreateDirectory(directory);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(games, Options));
        File.Move(temp, _path, overwrite: true);
    }
}
