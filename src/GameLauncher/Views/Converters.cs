using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace GameLauncher.Views;

public abstract class OneWayConverter : IValueConverter
{
    public abstract object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ExeIconConverter : OneWayConverter
{
    private static readonly ExeIcons Icons = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameLauncher", "icons"));

    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Icons.Load(value as string ?? "");
}

/// <summary>Warna latar bawaan yang tetap untuk tiap game.</summary>
public sealed class HeroBrushConverter : OneWayConverter
{
    private static readonly string[] Tints = ["#2E6E73", "#8A6A2F", "#4C5B94", "#7A4656", "#3F6B4A", "#6B5136"];

    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var id = value as string ?? "";
        var index = id switch { "genshin" => 0, "endfield" => 1, "silver-palace" => 2, _ => id.Sum(c => c) % Tints.Length };
        var brush = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.75, 0.2), Center = new Point(0.75, 0.2), RadiusX = 0.95, RadiusY = 1.1,
            GradientStops =
            {
                new GradientStop((Color)ColorConverter.ConvertFromString(Tints[index]), 0),
                new GradientStop((Color)ColorConverter.ConvertFromString("#101319"), 1),
            },
        };
        brush.Freeze();
        return brush;
    }
}

/// <summary>Terlihat kalau ada isinya; parameter "kosong" membaliknya.</summary>
public sealed class PresenceConverter : OneWayConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value is null or "" or false) == (parameter as string == "kosong") ? Visibility.Visible : Visibility.Collapsed;
}

public sealed class InitialConverter : OneWayConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 } name ? name[..1].ToUpper(culture) : "?";
}

/// <summary>Terlihat kalau nilai enum ada di parameter, misalnya "Working|Stuck".</summary>
public sealed class StateConverter : OneWayConverter
{
    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (parameter as string ?? "").Split('|').Contains(value?.ToString()) ? Visibility.Visible : Visibility.Collapsed;
}
