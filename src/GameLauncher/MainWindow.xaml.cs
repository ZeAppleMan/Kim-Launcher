using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using GameLauncher.Services;
using GameLauncher.ViewModels;
using GameLauncher.Views;
using Microsoft.Win32;
using static GameLauncher.Services.L;

namespace GameLauncher;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly LanguageStore _language;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };

    public MainWindow(GameStore store, GameDetector detector, GameRunner runner, GameMover mover, LanguageStore language)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        _language = language;
        var autoPlay = LauncherAutoPlay.ForThisPc(runner);
        var viewModel = _viewModel = new MainViewModel(store, detector, runner, ChooseRootDialog.Ask, PickExe, ConfirmRemove, mover,
            // Launcher resmi jalan sebagai admin, dan Windows tidak mengizinkan app biasa mengekliknya.
            game => Environment.IsPrivilegedProcess ? autoPlay.PlayAsync(game) : Task.FromResult(AutoPlayResult.NoButton),
            GameArt.ForThisPc().Find, () => PlaytimeHistory.ForThisPc().Find);
        Hero.Failed += path => viewModel.Message =
            T("{0} tidak bisa ditampilkan Windows. Untuk video, coba MP4 (H.264).", Path.GetFileName(path));
        DataContext = viewModel;
        viewModel.Refresh(DateTimeOffset.Now);
        ShowLanguages();

        _timer.Tick += (_, _) =>
        {
            viewModel.Refresh(DateTimeOffset.Now);
            PauseBackgroundIfUnseen();
        };
        StateChanged += (_, _) => FitToState();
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

    private void FitToState()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        // Jendela yang dimaksimalkan melewati tepi layar selebar bingkainya; tanpa jarak ini isinya terpotong.
        var frame = SystemParameters.WindowResizeBorderThickness;
        Root.Margin = maximized ? new Thickness(frame.Left + 4, frame.Top + 4, frame.Right + 4, frame.Bottom + 4) : default;
    }

    private void MinimizeWindow(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void CloseWindow(object sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void OpenMenu(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var menu = button.ContextMenu!;
        (menu.DataContext, menu.PlacementTarget) = (DataContext, button);
        menu.Placement = button == LanguageButton ? PlacementMode.Bottom : PlacementMode.Top;
        menu.IsOpen = true;
    }

    private void ShowLanguages()
    {
        LanguageCode.Text = Current.Code.ToUpperInvariant();
        LanguageMenu.Items.Clear();
        foreach (var (code, name) in Languages)
        {
            var item = new MenuItem { Header = name, IsChecked = code == Current.Code };
            item.Click += (_, _) => ChangeLanguage(code);
            LanguageMenu.Items.Add(item);
        }
    }

    private void ChangeLanguage(string code)
    {
        Use(code);
        _viewModel.LanguageChanged();
        ShowLanguages();
        try { _language.Save(code); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _viewModel.Message = T("Pengaturan gagal disimpan: {0}", e.Message);
        }
    }

    private void ChangeBackground(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = T("Pilih foto, GIF, atau video"), Filter = BackgroundView.FileFilter };
        if (dialog.ShowDialog(this) == true) _viewModel.SetBackground(dialog.FileName);
    }

    private void ChangeIcon(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = T("Pilih logo game"), Filter = GameIcons.FileFilter };
        if (dialog.ShowDialog(this) != true) return;
        if (GameIcons.ForThisPc.Load(dialog.FileName) is null)
            _viewModel.Message = T("{0} tidak bisa dipakai sebagai logo.", Path.GetFileName(dialog.FileName));
        else _viewModel.SetIcon(dialog.FileName);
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

    private bool ConfirmClose() => _viewModel.ActiveMove?.State != MoveState.Working || ConfirmDialog.Ask(this, T("Tutup launcher"),
        T("Game sedang dipindah. Kalau launcher ditutup, pemindahan berhenti dan bisa dilanjutkan saat launcher dibuka lagi. Tutup sekarang?"),
        T("Tutup launcher"));

    private string? PickExe()
    {
        var dialog = new OpenFileDialog { Title = T("Pilih file .exe game"), Filter = "Game (*.exe)|*.exe" };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private bool ConfirmRemove(GameViewModel game) => ConfirmDialog.Ask(this, T("Hapus dari daftar"),
        T("Hapus {0} dari daftar? File game di disk tidak ikut terhapus.", game.Name), T("Hapus dari daftar"));
}
