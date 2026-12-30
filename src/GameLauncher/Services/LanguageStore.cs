using System.IO;

namespace GameLauncher.Services;

public sealed class LanguageStore(string directory)
{
    private readonly string _path = Path.Combine(directory, "language.txt");

    public string Load()
    {
        try
        {
            var code = File.Exists(_path) ? File.ReadAllText(_path).Trim() : L.Default;
            return L.IsKnown(code) ? code : L.Default;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return L.Default; // bahasa tidak sepenting membuka launcher
        }
    }

    public void Save(string code)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(_path, code);
    }
}
