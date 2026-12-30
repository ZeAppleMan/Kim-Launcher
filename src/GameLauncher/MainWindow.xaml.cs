using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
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
    private readonly ChoiceStore _language, _skin, _background;
    private int _ticks;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };

    public MainWindow(GameStore store, GameDetector detector, GameRunner runner, GameMover mover, ChoiceStore language, ChoiceStore skin, ChoiceStore background)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        (_language, _skin, _background) = (language, skin, background);
        Hero.Preference = background.Load();
        var viewModel = _viewModel = new MainViewModel(store, detector, runner, ChooseRootDialog.Ask, PickExe, ConfirmRemove, mover,
            // Launcher resmi jalan sebagai admin, dan Windows tidak mengizinkan app biasa mengekliknya.
            Environment.IsPrivilegedProcess ? LauncherAutoPlay.ForThisPc(runner).PlayAsync : null,
            GameArt.ForThisPc().Find, () => PlaytimeHistory.ForThisPc().Find);
        Hero.Failed += path => viewModel.Message =
            T("{0} tidak bisa ditampilkan Windows. Untuk video, coba MP4 (H.264).", Path.GetFileName(path));
        // Didaftarkan sebelum DataContext, supaya gambar lama sempat difoto sebelum tampilan berganti.
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.SelectedGame))
            {
                _ticks = 0;
                AnimateGameChange();
                LoadNews();
            }
        };
        DataContext = viewModel;
        viewModel.Refresh(DateTimeOffset.Now);
        _ = StayCurrentAsync();
        PlaceDetails();
        ShowChoices();

        _timer.Tick += (_, _) =>
        {
            viewModel.Refresh(DateTimeOffset.Now);
            PauseBackgroundIfUnseen();
            if (++_ticks % 2 == 0 && Hero.CanTurn) // tiap 10 detik
            {
                FadeBackdrop();
                Hero.Turn();
            }
            if (!Hero.Paused && !NewsCard.IsMouseOver && !NewsCard.IsKeyboardFocusWithin) TurnNews(1);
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

    private void AnimateGameChange()
    {
        FadeBackdrop();
        GameDetails.BeginAnimation(OpacityProperty, Animate(0, 1, 400));
        // Animasi dimatikan di Windows: cukup melebur, tanpa gerakan.
        if (SystemParameters.ClientAreaAnimation) GameSlide.BeginAnimation(TranslateTransform.YProperty, Animate(24, 0, 400));
    }

    /// <summary>Memotret gambar yang sekarang, lalu meleburkannya ke gambar berikutnya.</summary>
    private void FadeBackdrop()
    {
        if (Backdrop.ActualWidth < 1 || Backdrop.ActualHeight < 1) return;
        var dpi = VisualTreeHelper.GetDpi(Backdrop);
        var previous = new RenderTargetBitmap((int)Math.Ceiling(Backdrop.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(Backdrop.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        previous.Render(Backdrop);
        PreviousBackdrop.Source = previous;

        var fade = Animate(1, 0, 500);
        fade.Completed += (_, _) =>
        {
            if (PreviousBackdrop.Source == previous) PreviousBackdrop.Source = null;
        };
        PreviousBackdrop.BeginAnimation(OpacityProperty, fade);
    }

    private static DoubleAnimation Animate(double from, double to, int milliseconds) => new(from, to, TimeSpan.FromMilliseconds(milliseconds))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };

    /// <summary>Tiap jam, atau tiap menit selama servernya belum pernah menjawab, misalnya karena Wi-Fi belum tersambung.</summary>
    private async Task StayCurrentAsync()
    {
        while (true)
        {
            LoadNews();
            await _viewModel.CheckUpdatesAsync(GameUpdates.LatestAsync);
            await Task.Delay(_viewModel.Games.All(g => g.LatestVersion is null) ? TimeSpan.FromMinutes(1) : TimeSpan.FromHours(1));
        }
    }

    private void LoadNews() => _ = _viewModel.LoadNewsAsync(GameNews.LoadAsync, LoadBannerAsync);

    private static async Task<(ImageSource?, string)> LoadBannerAsync(NewsBanner banner)
    {
        var title = GameNews.TitleAsync(banner);
        return (await WebImage.LoadAsync(banner.Image), await title);
    }

    private void TurnNews(int step) => _ = _viewModel.SelectedGame?.News?.TurnAsync(step);
    private void PreviousNews(object sender, RoutedEventArgs e) => TurnNews(-1);
    private void NextNews(object sender, RoutedEventArgs e) => TurnNews(1);

    // Lewat Explorer, supaya browser tidak ikut jadi admin kalau Kim Launcher dibuka sebagai admin.
    private void OpenNews(object sender, RoutedEventArgs e)
    {
        try { Process.Start("explorer.exe", $"\"{new Uri((string)((Button)sender).Tag).AbsoluteUri}\"").Dispose(); }
        catch (Win32Exception) { _viewModel.Message = T("Browser gagal dibuka."); }
    }

    private void RoundBanner(object sender, SizeChangedEventArgs e) => ((Image)sender).Clip = new RectangleGeometry(new Rect(e.NewSize), 8, 8);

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
        menu.Placement = menu == GameMenu ? PlacementMode.Top : PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void ShowChoices()
    {
        LanguageCode.Text = Current.Code.ToUpperInvariant();
        Fill(LanguageMenu, Languages, Current.Code, ChangeLanguage);
        Fill(SkinMenu, [(Skin.Classic, T("Klasik")), (Skin.Genshin, "Genshin")], Skin.Current, ChangeSkin);
        Fill(BackgroundMenu, [(BackgroundView.Everything, T("Foto dan video")), (BackgroundView.Photos, T("Foto saja")), (BackgroundView.Moving, T("Video saja"))],
            Hero.Preference, ChangePreference);
    }

    private static void Fill(ContextMenu menu, IEnumerable<(string Code, string Name)> choices, string current, Action<string> choose)
    {
        menu.Items.Clear();
        foreach (var (code, name) in choices)
        {
            var item = new MenuItem { Header = name, IsChecked = code == current };
            item.Click += (_, _) => choose(code);
            menu.Items.Add(item);
        }
    }

    private void ChangeLanguage(string code)
    {
        Use(code);
        _viewModel.LanguageChanged();
        LoadNews();
        ShowChoices();
        Remember(_language, code);
    }

    private void ChangeSkin(string code)
    {
        Skin.Use(code);
        PlaceDetails();
        ShowChoices();
        Remember(_skin, code);
    }

    private void ChangePreference(string code)
    {
        FadeBackdrop();
        Hero.Preference = code;
        ShowChoices();
        Remember(_background, code);
    }

    /// <summary>Klasik: berita di atas tombol Play. Genshin: berita di bawah nama game, waktu main di atas tombol Play.</summary>
    private void PlaceDetails()
    {
        LeftSlot.Child = RightSlot.Child = null;
        (LeftSlot.Child, RightSlot.Child) = Skin.Current == Skin.Genshin ? (NewsCard, Stats) : ((UIElement)Stats, (UIElement)NewsCard);
    }

    private void Remember(ChoiceStore store, string code)
    {
        try { store.Save(code); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _viewModel.Message = T("Pengaturan gagal disimpan: {0}", e.Message);
        }
    }

    private void ChangeBackground(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = T("Pilih satu atau beberapa foto, GIF, atau video"), Filter = BackgroundView.FileFilter, Multiselect = true };
        if (dialog.ShowDialog(this) != true) return;
        var (photos, video) = Banner.Split(string.Join('|', dialog.FileNames));
        _viewModel.SetBackground(Banner.Join(photos, video));
        if (photos.Count + (video is null ? 0 : 1) < dialog.FileNames.Length)
            _viewModel.Message = T("Maksimal {0} foto dan 1 video. Sisanya tidak dipakai.", Banner.MaxPhotos);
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
        if (dialog.ShowDialog() != true) return;
        _viewModel.ApplySettings(game, dialog.Edited);
        LoadNews();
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
