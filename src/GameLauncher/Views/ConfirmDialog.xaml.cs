using System.Windows;

namespace GameLauncher.Views;

/// <summary>Konfirmasi sebelum tindakan yang tidak bisa dibatalkan. Fokus awal ada di Batal.</summary>
public partial class ConfirmDialog : Window
{
    private ConfirmDialog(string heading, string body, string action)
    {
        InitializeComponent();
        DarkTitleBar.Apply(this);
        (Heading.Text, Body.Text, Confirm.Content) = (heading, body, action);
    }

    public static bool Ask(Window owner, string heading, string body, string action) =>
        new ConfirmDialog(heading, body, action) { Owner = owner }.ShowDialog() == true;

    private void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}
