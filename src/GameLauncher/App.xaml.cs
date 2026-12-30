using System.IO;
using System.Windows;
using GameLauncher.Services;

namespace GameLauncher;

public partial class App : Application
{
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Dua app sekaligus bisa saling menimpa games.json dan catatan pemindahan.
        _single = new Mutex(initiallyOwned: true, @"Local\GameLauncher.SingleInstance", out var first);
        if (!first)
        {
            MessageBox.Show("Kim Launcher sudah terbuka.", "Kim Launcher", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Nama folder lama dipertahankan supaya daftar game dan waktu main tidak hilang.
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameLauncher");
        try
        {
            new MainWindow(new GameStore(data), GameDetector.ForThisPc(), GameRunner.ForThisPc(), new GameMover(new MoveJournal(data))).Show();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Misalnya games.json sedang dikunci program lain: jangan menimpanya dengan daftar baru.
            MessageBox.Show($"Data launcher tidak bisa dibaca.\n\n{error.Message}", "Kim Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }
}
