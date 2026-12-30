using System.IO;
using System.Windows;
using GameLauncher.Models;
using Microsoft.Win32;
using static GameLauncher.Services.L;

namespace GameLauncher.Views;

/// <summary>Mengedit salinan; game aslinya baru berubah setelah Simpan.</summary>
public partial class GameSettingsDialog : Window
{
    public GameSettingsDialog(GameEntry game)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        Edited = game.Clone();
        DataContext = Edited;
        ShowBanner();
        (Edited.Mode == LaunchMode.Direct ? Direct : Official).IsChecked = true;
    }

    public GameEntry Edited { get; }

    private void PickExe(object sender, RoutedEventArgs e) => PickFile("Program (*.exe)|*.exe", Edited.UseExe);
    private void PickLauncher(object sender, RoutedEventArgs e) => PickFile("Program (*.exe)|*.exe", path => Edited.LauncherPath = path);
    private void AddPhotos(object sender, RoutedEventArgs e) => PickFile(BackgroundView.PhotoFilter,
        path => EditBanner((photos, video) => Banner.Join([.. photos, .. path.Split('|')], video)), many: true);

    private void RemovePhoto(object sender, RoutedEventArgs e) =>
        Change(() => EditBanner((photos, video) => Banner.Join(photos.Where(p => p != PathOf(sender)), video)));

    private void MovePhoto(object sender, RoutedEventArgs e) => Change(() => EditBanner((photos, video) =>
    {
        var i = photos.IndexOf(PathOf(sender));
        (photos[i - 1], photos[i]) = (photos[i], photos[i - 1]);
        return Banner.Join(photos, video);
    }));

    private void PickVideo(object sender, RoutedEventArgs e) =>
        PickFile(BackgroundView.MovingFilter, path => EditBanner((photos, _) => Banner.Join(photos, path)));

    private void ClearVideo(object sender, RoutedEventArgs e) => Change(() => EditBanner((photos, _) => Banner.Join(photos, null)));

    private static string PathOf(object button) => (string)((FrameworkElement)button).Tag;

    private void EditBanner(Func<List<string>, string?, string?> edit)
    {
        var (photos, video) = Banner.Split(Edited.BackgroundPath);
        (photos, video) = Banner.Split(edit(photos, video)); // batasnya berlaku juga untuk hasilnya
        Edited.BackgroundPath = Banner.Join(photos, video);
    }

    private void ShowBanner()
    {
        var (photos, video) = Banner.Split(Edited.BackgroundPath);
        Photos.ItemsSource = photos.Select((p, i) => new { Path = p, Name = Path.GetFileName(p), Thumbnail = BackgroundView.Thumbnail(p), CanMove = i > 0 }).ToList();
        PhotoLabel.Text = T("Foto ({0} dari {1})", photos.Count, Banner.MaxPhotos);
        AddPhotoButton.IsEnabled = photos.Count < Banner.MaxPhotos;
        Video.Text = video ?? "";
    }

    private void PickIcon(object sender, RoutedEventArgs e) => PickFile(GameIcons.FileFilter, path => Edited.IconPath = path);
    private void ClearIcon(object sender, RoutedEventArgs e) => Change(() => Edited.IconPath = null);

    private void PickRoot(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Pilih folder utama game") };
        if (dialog.ShowDialog(this) == true) Change(() => Edited.RootPath = dialog.FolderName);
    }

    private void PickFile(string filter, Action<string> use, bool many = false)
    {
        var dialog = new OpenFileDialog { Filter = filter, Multiselect = many };
        if (dialog.ShowDialog(this) == true) Change(() => use(string.Join('|', dialog.FileNames)));
    }

    private void Change(Action edit)
    {
        edit();
        DataContext = null; // GameEntry data biasa, jadi tampilannya disegarkan manual
        DataContext = Edited;
        ShowBanner();
    }

    private void Accept(object sender, RoutedEventArgs e)
    {
        Edited.Name = Edited.Name.Trim();
        Edited.ProcessName = Edited.ProcessName.Trim();
        if (Edited.ProcessName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) Edited.ProcessName = Edited.ProcessName[..^4];
        Edited.Mode = Official.IsChecked == true ? LaunchMode.OfficialLauncher : LaunchMode.Direct;
        Problem.Text = Edited.Name.Length == 0 ? T("Nama tidak boleh kosong.")
            : Edited is { Mode: LaunchMode.OfficialLauncher, LauncherPath: null } ? T("Pilih dulu file launcher resminya.")
            : "";
        if (Problem.Text.Length == 0) DialogResult = true;
    }
}
