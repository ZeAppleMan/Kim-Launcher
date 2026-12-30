using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using GameLauncher.Models;
using Condition = System.Windows.Automation.Condition;

namespace GameLauncher.Services;

/// <summary>NotStarted: tombolnya sudah diklik, tapi launcher belum membuka game.</summary>
public enum AutoPlayResult { Started, NoButton, NotStarted }

/// <summary>
/// Mengeklik tombol Play di launcher resmi, sekali saja dan hanya kalau tulisannya memang Play.
/// Launcher resmi jalan sebagai admin, jadi tombolnya hanya terlihat kalau app ini juga admin.
/// </summary>
/// <param name="findPlay">Mengembalikan aksi klik, atau null kalau tombolnya belum terlihat.</param>
public sealed class LauncherAutoPlay(GameRunner runner, Func<GameEntry, Action?> findPlay, TimeSpan poll, TimeSpan timeout)
{
    // shortcut: hanya teks Inggris, tambah kalau launcher dipakai dalam bahasa lain.
    private static readonly string[] Labels = ["Start Game", "Play"];

    public static LauncherAutoPlay ForThisPc(GameRunner runner) =>
        new(runner, FindPlay, TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(60));

    public Task<AutoPlayResult> PlayAsync(GameEntry game) => Task.Run(async () =>
    {
        if (await FindSteadyPlay(game) is not { } click) return runner.IsGameRunning(game) ? AutoPlayResult.Started : AutoPlayResult.NoButton;
        try { click(); }
        catch (Exception e) when (IsLauncherChange(e)) { return AutoPlayResult.NoButton; } // tidak diulang: klik hanya sekali

        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < timeout)
        {
            if (runner.IsGameRunning(game)) return AutoPlayResult.Started;
            await Task.Delay(poll);
        }
        return AutoPlayResult.NotStarted;
    });

    /// <summary>null kalau tombolnya tidak ketemu, atau user sudah membuka game sendiri.</summary>
    private async Task<Action?> FindSteadyPlay(GameEntry game)
    {
        var clock = Stopwatch.StartNew();
        var seen = false;
        while (clock.Elapsed < timeout && !runner.IsGameRunning(game))
        {
            try
            {
                var click = findPlay(game);
                if (click is not null && seen) return click; // harus terlihat dua kali, supaya tampilan launcher sudah tenang
                seen = click is not null;
            }
            catch (Exception e) when (IsLauncherChange(e)) { seen = false; }
            await Task.Delay(poll);
        }
        return null;
    }

    /// <summary>Tampilan launcher berubah atau ditutup saat dibaca.</summary>
    private static bool IsLauncherChange(Exception e) => e is ElementNotAvailableException or ElementNotEnabledException
        or COMException or Win32Exception or InvalidOperationException or TimeoutException;

    private static Action? FindPlay(GameEntry game)
    {
        var label = new AndCondition(
            new PropertyCondition(AutomationElement.IsEnabledProperty, true),
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
            new OrCondition(Labels.Select(l => new PropertyCondition(AutomationElement.NameProperty, l, PropertyConditionFlags.IgnoreCase)).ToArray<Condition>()));

        var found = new List<(nint Window, AutomationElement Button)>();
        foreach (var process in game.LauncherProcesses().SelectMany(Process.GetProcessesByName))
        {
            using (process)
            {
                var windows = AutomationElement.RootElement.FindAll(TreeScope.Children,
                    new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id));
                foreach (AutomationElement window in windows)
                    found.AddRange(window.FindAll(TreeScope.Descendants, label).Cast<AutomationElement>()
                        .Select(button => ((nint)window.Current.NativeWindowHandle, button)));
            }
        }
        // Lebih dari satu berarti tidak jelas mana yang benar, jadi tidak ada yang diklik.
        return found.Count == 1 ? () => Click(found[0].Window, found[0].Button.Current.BoundingRectangle) : null;
    }

    /// <summary>
    /// Klik dikirim ke jendela launcher saja, jadi kursor tidak bergerak dan jendela lain tidak bisa kena.
    /// InvokePattern tidak dipakai: launcher Silver Palace mengaku mendukungnya, tapi tidak bereaksi.
    /// </summary>
    private static void Click(nint window, Rect button)
    {
        var point = new ClientPoint { X = (int)(button.X + button.Width / 2), Y = (int)(button.Y + button.Height / 2) };
        if (!ScreenToClient(window, ref point)) throw new Win32Exception();
        var position = (nint)((point.Y << 16) | (point.X & 0xFFFF));
        foreach (var (message, buttons) in new[] { (MouseMove, 0), (LeftDown, 1), (LeftUp, 0) })
        {
            if (!PostMessage(window, message, buttons, position)) throw new Win32Exception();
            Thread.Sleep(50);
        }
    }

    private const uint MouseMove = 0x200, LeftDown = 0x201, LeftUp = 0x202;

    private struct ClientPoint { public int X, Y; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ScreenToClient(nint window, ref ClientPoint point);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}
