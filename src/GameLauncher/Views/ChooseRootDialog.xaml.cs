using System.Windows;
using GameLauncher.Services;

namespace GameLauncher.Views;

public partial class ChooseRootDialog : Window
{
    public ChooseRootDialog(DetectedGame game)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        Heading.Text = $"{game.Template.Name} ada di {game.Roots.Count} lokasi";
        Roots.ItemsSource = game.Roots;
        Roots.SelectedIndex = 0;
    }

    public static string? Ask(DetectedGame game)
    {
        var dialog = new ChooseRootDialog(game);
        return dialog.ShowDialog() == true ? (string)dialog.Roots.SelectedItem : null;
    }

    private void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}
