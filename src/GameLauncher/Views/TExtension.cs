using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using GameLauncher.Services;

namespace GameLauncher.Views;

/// <summary>Teks XAML yang ikut berganti bahasa: {v:T 'Atur game'}.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension(string text) : MarkupExtension
{
    private static readonly Translator Words = new();

    public override object ProvideValue(IServiceProvider services) => new Binding(nameof(L.Code))
    {
        Source = L.Current, Mode = BindingMode.OneWay, Converter = Words, ConverterParameter = text,
    }.ProvideValue(services);

    private sealed class Translator : OneWayConverter
    {
        public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => L.T((string)parameter!);
    }
}
