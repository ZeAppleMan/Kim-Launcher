using System.Windows;
using GameLauncher.Services;
using static GameLauncher.Services.L;

namespace GameLauncher.Views;

public partial class ChooseRootDialog : Window
{
    public ChooseRootDialog(DetectedGame game)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        Heading.Text = T("{0} ada di {1} lokasi", game.Template.Name, game.Roots.Count);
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
