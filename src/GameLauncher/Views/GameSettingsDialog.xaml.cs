using System.Windows;
using GameLauncher.Models;
using GameLauncher.Services;
using Microsoft.Win32;
using static GameLauncher.Services.L;

namespace GameLauncher.Views;

/// <summary>Mengedit salinan; game aslinya baru berubah setelah Simpan.</summary>
public partial class GameSettingsDialog : Window
{
    private readonly string _hours;

    public GameSettingsDialog(GameEntry game)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        Edited = game.Clone();
        DataContext = Edited;
        (Edited.Mode == LaunchMode.Direct ? Direct : Official).IsChecked = true;
        _hours = Hours.Text = Edited.Playtime.TotalHours.ToString("0.##", Culture);
    }

    public GameEntry Edited { get; }

    /// <summary>Terisi hanya kalau user mengubah angkanya.</summary>
    public TimeSpan? NewPlaytime { get; private set; }

    private void PickExe(object sender, RoutedEventArgs e) => PickFile("Program (*.exe)|*.exe", Edited.UseExe);
    private void PickLauncher(object sender, RoutedEventArgs e) => PickFile("Program (*.exe)|*.exe", path => Edited.LauncherPath = path);
    private void PickBackground(object sender, RoutedEventArgs e) =>
        PickFile(BackgroundView.FileFilter, path => Edited.BackgroundPath = path);

    private void PickIcon(object sender, RoutedEventArgs e) => PickFile(GameIcons.FileFilter, path => Edited.IconPath = path);
    private void ClearIcon(object sender, RoutedEventArgs e) => Change(() => Edited.IconPath = null);

    private void ClearBackground(object sender, RoutedEventArgs e) => Change(() => Edited.BackgroundPath = null);

    private void PickRoot(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Pilih folder utama game") };
        if (dialog.ShowDialog(this) == true) Change(() => Edited.RootPath = dialog.FolderName);
    }

    private void PickFile(string filter, Action<string> use)
    {
        var dialog = new OpenFileDialog { Filter = filter };
        if (dialog.ShowDialog(this) == true) Change(() => use(dialog.FileName));
    }

    private void Change(Action edit)
    {
        edit();
        DataContext = null; // GameEntry data biasa, jadi tampilannya disegarkan manual
        DataContext = Edited;
    }

    private void Accept(object sender, RoutedEventArgs e)
    {
        Edited.Name = Edited.Name.Trim();
        Edited.ProcessName = Edited.ProcessName.Trim();
        if (Edited.ProcessName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) Edited.ProcessName = Edited.ProcessName[..^4];
        Edited.Mode = Official.IsChecked == true ? LaunchMode.OfficialLauncher : LaunchMode.Direct;
        NewPlaytime = Hours.Text == _hours ? null : PlaytimeHistory.ParseHours(Hours.Text);
        Problem.Text = Edited.Name.Length == 0 ? T("Nama tidak boleh kosong.")
            : Edited is { Mode: LaunchMode.OfficialLauncher, LauncherPath: null } ? T("Pilih dulu file launcher resminya.")
            : Hours.Text != _hours && NewPlaytime is null ? T("Isi waktu main dengan angka, misalnya 120,5.")
            : "";
        if (Problem.Text.Length == 0) DialogResult = true;
    }
}
