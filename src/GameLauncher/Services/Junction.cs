using System.Diagnostics;
using System.IO;

namespace GameLauncher.Services;

/// <summary>Folder penghubung NTFS. Berbeda dari symlink, membuatnya tidak butuh admin.</summary>
public static class Junction
{
    public static void Create(string link, string target)
    {
        if (Path.Exists(link)) throw new IOException($"Sudah ada folder atau file di {link}");

        var info = new ProcessStartInfo("cmd.exe")
        {
            // Path lewat environment variable, supaya &, % dan spasi tidak ditafsirkan cmd.
            Arguments = "/d /v:off /c mklink /J \"%GL_LINK%\" \"%GL_TARGET%\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        info.Environment["GL_LINK"] = link;
        info.Environment["GL_TARGET"] = target;
        using (var process = Process.Start(info)!)
        {
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
        }

        if (!SamePath(GetTarget(link), target))
            throw new IOException($"Gagal membuat folder penghubung dari {link} ke {target}");
    }

    public static bool IsJunction(string path) => GetTarget(path) is not null;

    public static string? GetTarget(string path)
    {
        var info = new DirectoryInfo(path);
        return info.Exists || info.LinkTarget is not null ? info.LinkTarget : null;
    }

    public static void Remove(string link)
    {
        if (!IsJunction(link)) throw new IOException($"{link} bukan folder penghubung");
        Directory.Delete(link, recursive: false);
    }

    public static bool SamePath(string? a, string? b) =>
        a is not null && b is not null &&
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
