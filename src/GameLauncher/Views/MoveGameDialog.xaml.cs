using System.Windows;
using GameLauncher.ViewModels;
using Microsoft.Win32;

namespace GameLauncher.Views;

public partial class MoveGameDialog : Window
{
    private readonly MoveGameViewModel _move;

    public MoveGameDialog(MoveGameViewModel move)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        DataContext = _move = move;
    }

    private async void PickDestination(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Pilih folder tujuan. Folder game akan dibuat di dalamnya." };
        if (dialog.ShowDialog(this) == true) await _move.ChooseDestinationAsync(dialog.FolderName);
    }

    private async void ForgetMove(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Launcher akan melupakan pemindahan ini. Tidak ada folder yang dihapus, dan kamu perlu merapikannya sendiri.",
                "Lupakan pemindahan", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK)
            await _move.ForgetAsync();
    }

    private async void FinishMove(object sender, RoutedEventArgs e)
    {
        if (_move.Backup is { } backup && MessageBox.Show(this,
                $"Hapus permanen salinan lama ini?\n\n{backup}\n\nPastikan game sudah bisa dimainkan dari lokasi baru.",
                "Hapus salinan lama", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK)
            return;
        await _move.DeleteBackupAsync();
    }
}
