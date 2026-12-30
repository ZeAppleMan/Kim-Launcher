using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GameLauncher.Services;

/// <summary>Daftar proses Windows. Dibaca sekali lalu dipakai semua game, karena membacanya lambat.</summary>
public sealed class ProcessList
{
    private const int LimitedInformation = 0x1000;
    private static readonly TimeSpan MaxAge = TimeSpan.FromMilliseconds(250);
    private readonly object _lock = new(); // klik Play otomatis membacanya dari thread lain
    private readonly Stopwatch _age = new();
    private ILookup<string, int> _ids = Array.Empty<int>().ToLookup(_ => "");

    public bool IsRunning(string name) => Ids(name).Any();

    public bool HasWindow(string name) => Ids(name).Any(id =>
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return process.MainWindowHandle != 0;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { return false; } // baru saja ditutup
    });

    /// <summary>Lokasi exe tiap proses; null kalau Windows tidak memberitahunya.</summary>
    public IEnumerable<string?> Paths(string name) => Ids(name).Select(PathOf);

    private IEnumerable<int> Ids(string name)
    {
        lock (_lock)
        {
            if (!_age.IsRunning || _age.Elapsed > MaxAge)
            {
                var all = Process.GetProcesses();
                _ids = all.ToLookup(p => p.ProcessName, p => p.Id, StringComparer.OrdinalIgnoreCase);
                foreach (var process in all) process.Dispose();
                _age.Restart();
            }
            return _ids[name];
        }
    }

    // Process.MainModule ditolak untuk game yang jalan sebagai admin; cara ini tidak.
    private static string? PathOf(int id)
    {
        var handle = OpenProcess(LimitedInformation, false, id);
        if (handle == 0) return null;
        try
        {
            var path = new StringBuilder(32768);
            var length = path.Capacity;
            return QueryFullProcessImageName(handle, 0, path, ref length) ? path.ToString() : null;
        }
        finally { CloseHandle(handle); }
    }

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(int access, bool inherit, int id);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(nint process, int flags, StringBuilder path, ref int length);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);
}
