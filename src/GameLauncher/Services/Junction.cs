using System.Diagnostics;
using System.IO;
using static GameLauncher.Services.L;

namespace GameLauncher.Services;

/// <summary>Folder penghubung NTFS. Berbeda dari symlink, membuatnya tidak butuh admin.</summary>
public static class Junction
{
    public static void Create(string link, string target)
    {
        if (Path.Exists(link)) throw new IOException(T("Sudah ada folder atau file di {0}", link));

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
            throw new IOException(T("Gagal membuat folder penghubung dari {0} ke {1}", link, target));
    }

    public static bool IsJunction(string path) => GetTarget(path) is not null;

    public static string? GetTarget(string path)
    {
        var info = new DirectoryInfo(path);
        return info.Exists || info.LinkTarget is not null ? info.LinkTarget : null;
    }

    public static void Remove(string link)
    {
        if (!IsJunction(link)) throw new IOException(T("{0} bukan folder penghubung", link));
        Directory.Delete(link, recursive: false);
    }

    public static bool SamePath(string? a, string? b) =>
        !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
