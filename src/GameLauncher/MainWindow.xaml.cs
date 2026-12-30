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
        Hero.Failed += path => viewModel.Message =
            $"{System.IO.Path.GetFileName(path)} tidak bisa ditampilkan Windows. Untuk video, coba MP4 (H.264).";
        DataContext = viewModel;
        viewModel.Refresh(DateTimeOffset.Now);

        _timer.Tick += (_, _) =>
        {
            viewModel.Refresh(DateTimeOffset.Now);
            PauseBackgroundIfUnseen();
        };
        StateChanged += (_, _) => PauseBackgroundIfUnseen();
        Activated += (_, _) => PauseBackgroundIfUnseen();
        Deactivated += (_, _) => PauseBackgroundIfUnseen();
        _timer.Start();
        Closing += (_, e) => e.Cancel = !ConfirmClose();
        Closed += (_, _) =>
        {
            _timer.Stop();
            viewModel.Refresh(DateTimeOffset.Now);
            viewModel.Save();
        };
    }

    // GPU dan CPU untuk game, bukan untuk background launcher.
    private void PauseBackgroundIfUnseen() =>
        Hero.Paused = BackgroundView.ShouldPause(WindowState == WindowState.Minimized, IsActive, _viewModel.AnyGameRunning);

    private void ChangeBackground(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Pilih foto, GIF, atau video", Filter = BackgroundView.FileFilter };
        if (dialog.ShowDialog(this) == true) _viewModel.SetBackground(dialog.FileName);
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
        "Kim Launcher", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private string? PickExe()
    {
        var dialog = new OpenFileDialog { Title = "Pilih file .exe game", Filter = "Game (*.exe)|*.exe" };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private bool ConfirmRemove(GameViewModel game) => MessageBox.Show(this,
        $"Hapus {game.Name} dari daftar? File game di disk tidak ikut terhapus.", "Hapus dari daftar",
        MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
}
