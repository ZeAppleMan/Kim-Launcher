using System.Windows;
using System.Windows.Threading;
using GameLauncher.Services;
using GameLauncher.ViewModels;
using GameLauncher.Views;
using Microsoft.Win32;

namespace GameLauncher;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };

    public MainWindow(GameStore store, GameDetector detector, GameRunner runner, GameMover mover)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        var viewModel = _viewModel = new MainViewModel(store, detector, runner, ChooseRootDialog.Ask, PickExe, ConfirmRemove, mover);
        DataContext = viewModel;
        viewModel.Refresh(DateTimeOffset.Now);

        _timer.Tick += (_, _) => viewModel.Refresh(DateTimeOffset.Now);
        _timer.Start();
        Closing += (_, e) => e.Cancel = !ConfirmClose();
        Closed += (_, _) =>
        {
            _timer.Stop();
            viewModel.Refresh(DateTimeOffset.Now);
            viewModel.Save();
        };
    }

    private void OpenMove(object sender, RoutedEventArgs e)
    {
        if (_viewModel.BeginMove() is { } move) new MoveGameDialog(move) { Owner = this }.ShowDialog();
    }

    private void OpenSettings(object sender, RoutedEventArgs e)
    {
        var game = _viewModel.SelectedGame!;
        var dialog = new GameSettingsDialog(game.Entry) { Owner = this };
        if (dialog.ShowDialog() == true) _viewModel.ApplySettings(game, dialog.Edited);
    }

    private bool ConfirmClose() => _viewModel.ActiveMove?.State != MoveState.Working || MessageBox.Show(this,
        "Game sedang dipindah. Kalau launcher ditutup, pemindahan berhenti dan bisa dilanjutkan saat launcher dibuka lagi. Tutup sekarang?",
        "Game Launcher", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private string? PickExe()
    {
        var dialog = new OpenFileDialog { Title = "Pilih file .exe game", Filter = "Game (*.exe)|*.exe" };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private bool ConfirmRemove(GameViewModel game) => MessageBox.Show(this,
        $"Hapus {game.Name} dari daftar? File game di disk tidak ikut terhapus.", "Hapus dari daftar",
        MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
}
