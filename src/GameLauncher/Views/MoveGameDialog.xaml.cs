using System.Windows;
using GameLauncher.ViewModels;
using Microsoft.Win32;
using static GameLauncher.Services.L;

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
        var dialog = new OpenFolderDialog { Title = T("Pilih folder tujuan. Folder game akan dibuat di dalamnya.") };
        if (dialog.ShowDialog(this) == true) await _move.ChooseDestinationAsync(dialog.FolderName);
    }

    private async void ForgetMove(object sender, RoutedEventArgs e)
    {
        if (ConfirmDialog.Ask(this, T("Lupakan pemindahan"), T("Launcher akan melupakan pemindahan ini. Tidak ada folder yang dihapus, dan kamu perlu merapikannya sendiri."), T("Lupakan")))
            await _move.ForgetAsync();
    }

    private async void FinishMove(object sender, RoutedEventArgs e)
    {
        if (_move.Backup is { } backup && !ConfirmDialog.Ask(this, T("Hapus salinan lama"), T("Hapus permanen salinan lama ini?\n\n{0}\n\nPastikan game sudah bisa dimainkan dari lokasi baru.", backup), T("Hapus salinan lama")))
            return;
        await _move.DeleteBackupAsync();
    }
}
