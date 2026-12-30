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
            MessageBox.Show("Game Launcher sudah terbuka.", "Game Launcher", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameLauncher");
        new MainWindow(new GameStore(data), GameDetector.ForThisPc(), GameRunner.ForThisPc(), new GameMover(new MoveJournal(data))).Show();
    }
}
