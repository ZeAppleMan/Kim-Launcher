using System.IO;
using System.Windows;
using GameLauncher.Services;
using GameLauncher.Views;
using static GameLauncher.Services.L;

namespace GameLauncher;

public partial class App : Application
{
    private Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Nama folder lama dipertahankan supaya daftar game dan waktu main tidak hilang.
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameLauncher");
        var language = new ChoiceStore(data, "language", [.. Languages.Select(l => l.Code)]);
        Use(language.Load());
        var skin = new ChoiceStore(data, "skin", Skin.Codes);
        Skin.Use(skin.Load());

        // Dua app sekaligus bisa saling menimpa games.json dan catatan pemindahan.
        bool first;
        try { _single = new Mutex(initiallyOwned: true, @"Local\GameLauncher.SingleInstance", out first); }
        catch (UnauthorizedAccessException) { first = false; } // yang sudah terbuka jalan sebagai admin
        if (!first)
        {
            MessageBox.Show(T("Kim Launcher sudah terbuka."), "Kim Launcher", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        try
        {
            new MainWindow(new GameStore(data), GameDetector.ForThisPc(), GameRunner.ForThisPc(), new GameMover(new MoveJournal(data)), language, skin,
                new ChoiceStore(data, "background", BackgroundView.Preferences)).Show();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Misalnya games.json sedang dikunci program lain: jangan menimpanya dengan daftar baru.
            MessageBox.Show(T("Data launcher tidak bisa dibaca.\n\n{0}", error.Message), "Kim Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }
}
