using System.Windows;
using System.Windows.Threading;
using GameLauncher.Services;
using GameLauncher.ViewModels;
using GameLauncher.Views;
using Microsoft.Win32;

namespace GameLauncher;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };

    public MainWindow(GameStore store, GameDetector detector, GameRunner runner)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        var viewModel = new MainViewModel(store, detector, runner, ChooseRootDialog.Ask, PickExe, ConfirmRemove);
        DataContext = viewModel;
        viewModel.Refresh(DateTimeOffset.Now);

        _timer.Tick += (_, _) => viewModel.Refresh(DateTimeOffset.Now);
        _timer.Start();
        Closed += (_, _) =>
        {
            _timer.Stop();
            viewModel.Refresh(DateTimeOffset.Now);
            viewModel.Save();
        };
    }

    private string? PickExe()
    {
        var dialog = new OpenFileDialog { Title = "Pilih file .exe game", Filter = "Game (*.exe)|*.exe" };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private bool ConfirmRemove(GameViewModel game) => MessageBox.Show(this,
        $"Hapus {game.Name} dari daftar? File game di disk tidak ikut terhapus.", "Hapus dari daftar",
        MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
}
