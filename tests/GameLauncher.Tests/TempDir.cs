using System.IO;

namespace GameLauncher.Tests;

/// <summary>Folder sementara; dibersihkan tanpa pernah mengikuti junction.</summary>
public sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("gltest-").FullName;

    public string File(string relative, string content = "x")
    {
        var full = System.IO.Path.Combine(Path, relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        System.IO.File.WriteAllText(full, content);
        return full;
    }

    public string Dir(string relative) =>
        Directory.CreateDirectory(System.IO.Path.Combine(Path, relative)).FullName;

    public string At(string relative) => System.IO.Path.Combine(Path, relative);

    public void Dispose() => Delete(Path);

    // Directory.Delete(recursive) .NET gagal kalau ada junction di dalamnya, jadi link dilepas dulu.
    private static void Delete(string dir)
    {
        foreach (var sub in Directory.GetDirectories(dir))
        {
            if (System.IO.File.GetAttributes(sub).HasFlag(FileAttributes.ReparsePoint)) Directory.Delete(sub);
            else Delete(sub);
        }
        Directory.Delete(dir, recursive: true);
    }
}
