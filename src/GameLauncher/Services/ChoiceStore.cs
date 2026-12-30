using System.IO;

namespace GameLauncher.Services;

/// <summary>Satu pilihan user, misalnya bahasa atau skin. Pilihan pertama adalah bawaannya.</summary>
public sealed class ChoiceStore(string directory, string name, params string[] choices)
{
    private readonly string _path = Path.Combine(directory, name + ".txt");

    public string Load()
    {
        try
        {
            var code = File.Exists(_path) ? File.ReadAllText(_path).Trim() : choices[0];
            return choices.Contains(code) ? code : choices[0];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return choices[0]; // tidak sepenting membuka launcher
        }
    }

    public void Save(string code)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(_path, code);
    }
}
